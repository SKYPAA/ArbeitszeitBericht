using System.Runtime.InteropServices;
using Serilog;

namespace ArbeitszeitBericht.Services
{
  /// <summary>
  /// Backs the optional "Aktivitäts-Zeitleiste" (see TextEditorControl / TimeEntryItem):
  /// counts keystrokes system-wide, while enabled, so the day editor can show - next to the
  /// existing per-entry timeline - how intensely the user was actually typing during each
  /// tracked interval.
  ///
  /// Privacy: this installs a low-level, system-wide keyboard hook (WH_KEYBOARD_LL), but the
  /// hook callback below only ever does "if key-down, increment a counter" - it never reads,
  /// stores or logs which key was pressed, any modifier state, or any resulting text. What
  /// ends up on disk (see DatabaseService.SaveKeystrokeCounts) is a bare per-minute integer
  /// count, nothing else - the same shape of data as the DurationTicks numbers already stored
  /// next to it. The hook only runs at all while the user has explicitly opted in via
  /// Settings (App.ActivityTimelineEnabled / EnableActivityTimeline), default off.
  ///
  /// The hook callback must return quickly and must call CallNextHookEx - a slow or
  /// non-returning low-level keyboard hook measurably delays every keystroke system-wide
  /// (Windows uninstalls a hook that takes too long), so the callback below does the absolute
  /// minimum: bump an in-memory counter under a lock and return. Persisting to SQLite happens
  /// separately, on a timer, well off the hook's call path.
  ///
  /// Threading: WH_KEYBOARD_LL delivers its callback on the thread that installed the hook,
  /// through that thread's message loop. The hook therefore lives on its own background
  /// thread with its own message loop (it used to be installed on the UI thread, so every
  /// moment the UI thread was busy - loading data, laying out a view - delayed every keystroke
  /// in every application, and a long enough stall made Windows silently remove the hook).
  /// The buffered counts are written by a thread-pool timer; the buffer is swapped under the
  /// lock and written outside it, so the hook callback never waits for the database. A
  /// background write is safe: the rest of the app reads the database from background
  /// threads too (dashboard, project list), and Microsoft.Data.Sqlite waits for a busy
  /// database instead of failing.
  /// </summary>
  public static class KeystrokeActivityService
  {
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;
    private const int WM_QUIT = 0x0012;
    private const int WM_USER = 0x0400;
    private const uint PM_NOREMOVE = 0x0000;

    // Flush cadence for persisting buffered counts to SQLite. Kept well under a minute so a
    // crash/forced-close loses at most a few seconds of counts, not much more than that.
    private static readonly TimeSpan FlushInterval = TimeSpan.FromSeconds(20);

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    // Kept as a static field, not a local: the delegate passed to SetWindowsHookEx must stay
    // alive (rooted) for as long as the hook is installed, or the GC can collect it out from
    // under the unmanaged callback pointer Windows holds.
    private static readonly LowLevelKeyboardProc _hookProc = HookCallback;

    private static IntPtr _hookHandle = IntPtr.Zero;
    private static Thread? _hookThread;
    private static uint _hookThreadId;
    private static readonly object _bufferLock = new();
    private static Dictionary<(DateTime Date, int MinuteOfDay), long> _pendingCounts = new();

    private static System.Threading.Timer? _flushTimer;
    private static bool _enabled;

    /// <summary>
    /// Starts or stops global keystroke counting. Safe to call repeatedly with the same
    /// value (e.g. on every OnStartup) - it only actually installs/removes the hook on a
    /// state change. Buffered counts are always flushed to whatever
    /// Properties.Settings.Default.FolderPath currently points at (read fresh at flush
    /// time, same as how TextEditorControl's own default constructor resolves its working
    /// folder) - so switching the app's working folder while counting is enabled simply
    /// means the NEXT flush lands in the new folder's database, with no separate wiring
    /// needed at each of the app's "FolderPath =" call sites.
    /// </summary>
    public static void SetEnabled(bool enabled)
    {
      if (enabled == _enabled)
      {
        return;
      }

      _enabled = enabled;

      if (enabled)
      {
        Start();
      }
      else
      {
        Stop();
      }
    }

    private static void Start()
    {
      try
      {
        if (!StartHookThread(out int error))
        {
          Log.Warning("Aktivitäts-Zeitleiste: Tastatur-Hook konnte nicht installiert werden (Fehlercode {Error}).", error);
          _enabled = false;
          return;
        }

        _flushTimer = new System.Threading.Timer(_ => Flush(), null, FlushInterval, FlushInterval);

        // Best-effort, once per Start(): keeps the KeystrokeActivity table from growing
        // forever. In the background - at app start this is the first database access.
        // Failure here (e.g. no folder bound yet) is harmless and logged inside
        // PruneOldKeystrokeActivity itself.
        string startupFolder = ArbeitszeitBericht.Properties.Settings.Default.FolderPath;
        if (!string.IsNullOrEmpty(startupFolder))
        {
          Task.Run(() => DatabaseService.PruneOldKeystrokeActivity(startupFolder));
        }

        Log.Information("Aktivitäts-Zeitleiste: Tastatur-Aktivitätszählung gestartet.");
      }
      catch (Exception ex)
      {
        Log.Warning(ex, "Aktivitäts-Zeitleiste: Tastatur-Hook konnte nicht installiert werden.");
        _enabled = false;
      }
    }

    // Installs the hook on a dedicated thread and runs that thread's message loop until Stop()
    // posts WM_QUIT to it. Returns once the hook is installed (or failed to install).
    private static bool StartHookThread(out int error)
    {
      bool installed = false;
      int installError = 0;
      using var ready = new ManualResetEventSlim(false);

      var thread = new Thread(() =>
      {
        _hookThreadId = GetCurrentThreadId();
        // Make sure the thread has a message queue before anyone posts WM_QUIT to it.
        PeekMessage(out _, IntPtr.Zero, WM_USER, WM_USER, PM_NOREMOVE);

        using (var currentProcess = System.Diagnostics.Process.GetCurrentProcess())
        using (var currentModule = currentProcess.MainModule)
        {
          IntPtr moduleHandle = GetModuleHandle(currentModule?.ModuleName);
          _hookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, _hookProc, moduleHandle, 0);
        }
        installed = _hookHandle != IntPtr.Zero;
        installError = installed ? 0 : Marshal.GetLastWin32Error();
        ready.Set();
        if (!installed) return;

        // The hook callback is delivered from inside GetMessage; nothing else is ever posted to
        // this thread except WM_QUIT (GetMessage then returns 0).
        while (GetMessage(out _, IntPtr.Zero, 0, 0) > 0)
        {
        }

        UnhookWindowsHookEx(_hookHandle);
        _hookHandle = IntPtr.Zero;
      })
      {
        IsBackground = true,
        Name = "Keystroke activity hook"
      };

      thread.Start();
      ready.Wait();
      error = installError;

      if (!installed)
      {
        thread.Join();
        _hookThreadId = 0;
        return false;
      }

      _hookThread = thread;
      return true;
    }

    private static void Stop()
    {
      _flushTimer?.Dispose();
      _flushTimer = null;

      if (_hookThread != null)
      {
        PostThreadMessage(_hookThreadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
        _hookThread.Join(TimeSpan.FromSeconds(2));
        _hookThread = null;
        _hookThreadId = 0;
      }

      // Persist whatever was still buffered rather than discarding the last few seconds of
      // counts just because the feature was switched off (or the app is shutting down).
      Flush();
      Log.Information("Aktivitäts-Zeitleiste: Tastatur-Aktivitätszählung gestoppt.");
    }

    /// <summary>
    /// Flushes any buffered counts to disk immediately. Called on the periodic timer (thread
    /// pool), when disabling the feature and on app exit. The buffer is swapped under the lock
    /// and written outside it, so keystrokes are never held up by the database write; two
    /// overlapping flushes are harmless (counts are added, see SaveKeystrokeCounts).
    /// </summary>
    public static void Flush()
    {
      string directoryPath = ArbeitszeitBericht.Properties.Settings.Default.FolderPath;
      if (string.IsNullOrEmpty(directoryPath))
      {
        return;
      }

      Dictionary<(DateTime Date, int MinuteOfDay), long> counts;
      lock (_bufferLock)
      {
        if (_pendingCounts.Count == 0)
        {
          return;
        }
        counts = _pendingCounts;
        _pendingCounts = new Dictionary<(DateTime Date, int MinuteOfDay), long>();
      }

      var batch = new List<(DateTime Date, int MinuteOfDay, long Count)>(counts.Count);
      foreach (var kvp in counts)
      {
        batch.Add((kvp.Key.Date, kvp.Key.MinuteOfDay, kvp.Value));
      }

      try
      {
        DatabaseService.SaveKeystrokeCounts(directoryPath, batch);
      }
      catch (Exception ex)
      {
        Log.Warning(ex, "Aktivitäts-Zeitleiste: Gepufferte Tastatur-Aktivität konnte nicht gespeichert werden.");
      }
    }

    private static IntPtr HookCallback(int nCode, IntPtr wParam, IntPtr lParam)
    {
      if (nCode >= 0 && (wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN))
      {
        // Deliberately not reading lParam here at all - doing so would give access to the
        // virtual key code / scan code, which this feature has no use for and no business
        // reading. Only a plain increment, nothing about WHICH key.
        var now = DateTime.Now;
        var key = (now.Date, MinuteOfDay: (now.Hour * 60) + now.Minute);

        lock (_bufferLock)
        {
          _pendingCounts.TryGetValue(key, out long count);
          _pendingCounts[key] = count + 1;
        }
      }

      return CallNextHookEx(_hookHandle, nCode, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
      public IntPtr hwnd;
      public uint message;
      public IntPtr wParam;
      public IntPtr lParam;
      public uint time;
      public int ptX;
      public int ptY;
    }

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PostThreadMessage(uint idThread, uint msg, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
  }
}
