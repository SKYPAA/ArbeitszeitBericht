using System.Runtime.InteropServices;
using System.Windows.Threading;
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
  /// Threading: WH_KEYBOARD_LL delivers its callback on the thread that installed the hook -
  /// here, the UI thread, since Start() is only ever called from App.OnStartup or a Settings
  /// checkbox handler. The flush timer is therefore deliberately a DispatcherTimer (UI thread)
  /// rather than a plain background Timer: every other part of this app only ever touches the
  /// SQLite database from the UI thread, so a background-thread flush racing a UI-thread save/
  /// load of the same file is exactly what SQLite's file locking rejects ("database is
  /// locked"). Keeping everything on one thread avoids that class of failure entirely instead
  /// of working around it with retries/PRAGMA busy_timeout.
  /// </summary>
  public static class KeystrokeActivityService
  {
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x0100;
    private const int WM_SYSKEYDOWN = 0x0104;

    // Flush cadence for persisting buffered counts to SQLite. Kept well under a minute so a
    // crash/forced-close loses at most a few seconds of counts, not much more than that.
    private static readonly TimeSpan FlushInterval = TimeSpan.FromSeconds(20);

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    // Kept as a static field, not a local: the delegate passed to SetWindowsHookEx must stay
    // alive (rooted) for as long as the hook is installed, or the GC can collect it out from
    // under the unmanaged callback pointer Windows holds.
    private static readonly LowLevelKeyboardProc _hookProc = HookCallback;

    private static IntPtr _hookHandle = IntPtr.Zero;
    private static readonly object _bufferLock = new();
    private static readonly Dictionary<(DateTime Date, int MinuteOfDay), long> _pendingCounts = new();

    private static DispatcherTimer? _flushTimer;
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
        using var currentProcess = System.Diagnostics.Process.GetCurrentProcess();
        using var currentModule = currentProcess.MainModule;
        IntPtr moduleHandle = GetModuleHandle(currentModule?.ModuleName);
        _hookHandle = SetWindowsHookEx(WH_KEYBOARD_LL, _hookProc, moduleHandle, 0);

        if (_hookHandle == IntPtr.Zero)
        {
          Log.Warning("Aktivitäts-Zeitleiste: Tastatur-Hook konnte nicht installiert werden (Fehlercode {Error}).", Marshal.GetLastWin32Error());
          _enabled = false;
          return;
        }

        // A DispatcherTimer, not a background Timer - see the threading note on this
        // class's doc comment above. Start() always runs on the UI thread, so this timer's
        // Tick fires there too, same as every other timer in this app (_previewTimer,
        // _statusTimer, _activityRefreshTimer in TextEditorControl).
        _flushTimer = new DispatcherTimer { Interval = FlushInterval };
        _flushTimer.Tick += (s, e) => Flush();
        _flushTimer.Start();

        // Best-effort, once per Start(): keeps the KeystrokeActivity table from growing
        // forever. Failure here (e.g. no folder bound yet) is harmless and logged inside
        // PruneOldKeystrokeActivity itself.
        string startupFolder = ArbeitszeitBericht.Properties.Settings.Default.FolderPath;
        if (!string.IsNullOrEmpty(startupFolder))
        {
          DatabaseService.PruneOldKeystrokeActivity(startupFolder);
        }

        Log.Information("Aktivitäts-Zeitleiste: Tastatur-Aktivitätszählung gestartet.");
      }
      catch (Exception ex)
      {
        Log.Warning(ex, "Aktivitäts-Zeitleiste: Tastatur-Hook konnte nicht installiert werden.");
        _enabled = false;
      }
    }

    private static void Stop()
    {
      _flushTimer?.Stop();
      _flushTimer = null;

      if (_hookHandle != IntPtr.Zero)
      {
        UnhookWindowsHookEx(_hookHandle);
        _hookHandle = IntPtr.Zero;
      }

      // Persist whatever was still buffered rather than discarding the last few seconds of
      // counts just because the feature was switched off (or the app is shutting down).
      Flush();
      Log.Information("Aktivitäts-Zeitleiste: Tastatur-Aktivitätszählung gestoppt.");
    }

    /// <summary>
    /// Flushes any buffered counts to disk immediately. Called on the periodic timer, when
    /// disabling the feature, when switching the target directory and on app exit.
    /// </summary>
    public static void Flush()
    {
      lock (_bufferLock)
      {
        FlushLocked();
      }
    }

    // Must be called with _bufferLock already held.
    private static void FlushLocked()
    {
      string directoryPath = ArbeitszeitBericht.Properties.Settings.Default.FolderPath;
      if (_pendingCounts.Count == 0 || string.IsNullOrEmpty(directoryPath))
      {
        return;
      }

      var batch = new List<(DateTime Date, int MinuteOfDay, long Count)>(_pendingCounts.Count);
      foreach (var kvp in _pendingCounts)
      {
        batch.Add((kvp.Key.Date, kvp.Key.MinuteOfDay, kvp.Value));
      }
      _pendingCounts.Clear();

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

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DllImport("user32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    private static extern IntPtr GetModuleHandle(string? lpModuleName);
  }
}
