using System.IO;
using Microsoft.Win32;

namespace ArbeitszeitBericht.Services
{
    /// <summary>
    /// "Beim Windows-Start automatisch starten": the per-user Run key
    /// (<c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c>), value <c>ArbeitszeitBericht</c>, data
    /// the quoted path of the executable. **The registry is the source of truth** (no setting in
    /// user.config), so the checkbox shows what Task-Manager / Windows Settings > Apps > Autostart
    /// changed too: an entry that is switched off there is flagged in
    /// <c>...\Explorer\StartupApproved\Run</c> (binary, first byte 0x02/0x06 = enabled, 0x03/0x07 =
    /// disabled - any odd first byte means disabled).
    /// Off by default: nothing is ever registered unless the user ticks the checkbox, and the key paths
    /// are injectable so tests work against a scratch key and never touch the user's real autostart.
    /// </summary>
    public sealed class StartupRegistrationService
    {
        public const string ValueName = "ArbeitszeitBericht";
        public const string DefaultRunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string DefaultApprovedKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

        /// <summary>The service for the real autostart of the current user.</summary>
        public static StartupRegistrationService Default { get; } = new();

        private readonly string _runKeyPath;
        private readonly string _approvedKeyPath;
        private readonly Func<string?> _executablePath;

        public StartupRegistrationService(string runKeyPath = DefaultRunKeyPath, string approvedKeyPath = DefaultApprovedKeyPath, Func<string?>? executablePath = null)
        {
            _runKeyPath = runKeyPath;
            _approvedKeyPath = approvedKeyPath;
            _executablePath = executablePath ?? GetCurrentExecutablePath;
        }

        /// <summary>
        /// The executable to register: this process's file. When the app runs through the dotnet host
        /// (<c>dotnet ArbeitszeitBericht.dll</c>) the process is dotnet.exe, which is useless without its
        /// arguments, so the apphost next to the entry assembly is used instead (null if there is none).
        /// </summary>
        public static string? GetCurrentExecutablePath()
        {
            string? path = Environment.ProcessPath;
            if (string.IsNullOrEmpty(path)) return null;

            if (string.Equals(Path.GetFileNameWithoutExtension(path), "dotnet", StringComparison.OrdinalIgnoreCase))
            {
                string? location = System.Reflection.Assembly.GetEntryAssembly()?.Location;
                if (string.IsNullOrEmpty(location)) return null;

                string apphost = Path.ChangeExtension(location, ".exe");
                return File.Exists(apphost) ? apphost : null;
            }
            return path;
        }

        /// <summary>The registry data for a path: quoted, so a path with spaces is one token.</summary>
        public static string Quote(string path) => "\"" + path + "\"";

        /// <summary>The executable of a Run value ("path" with or without arguments, quoted or not).</summary>
        public static string ExecutableOf(string runValue)
        {
            string value = runValue.Trim();
            if (value.StartsWith('"'))
            {
                int end = value.IndexOf('"', 1);
                return end > 0 ? value[1..end] : value[1..];
            }

            // Unquoted: the path may contain spaces - take up to ".exe" when there is one.
            int exe = value.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            return exe >= 0 ? value[..(exe + 4)] : value;
        }

        /// <summary>
        /// Whether the StartupApproved data says "enabled": no data counts as enabled (an entry nobody has
        /// switched off), an even first byte is enabled, an odd one (0x03: switched off in Task-Manager) is not.
        /// </summary>
        public static bool IsApprovedValueEnabled(byte[]? data) => data == null || data.Length == 0 || (data[0] & 1) == 0;

        /// <summary>The Run value as it is in the registry, or null when the app is not registered.</summary>
        public string? GetRegisteredValue()
        {
            using var run = Registry.CurrentUser.OpenSubKey(_runKeyPath);
            return run?.GetValue(ValueName) as string;
        }

        /// <summary>Registered in the Run key and not switched off in Task-Manager / Windows Settings.</summary>
        public bool IsEnabled()
        {
            string? value = GetRegisteredValue();
            if (string.IsNullOrWhiteSpace(value)) return false;

            using var approved = Registry.CurrentUser.OpenSubKey(_approvedKeyPath);
            return IsApprovedValueEnabled(approved?.GetValue(ValueName) as byte[]);
        }

        /// <summary>
        /// true: writes the Run value and removes this app's StartupApproved value, so an earlier
        /// Task-Manager "disable" does not keep it off silently. false: removes both values.
        /// </summary>
        public void SetEnabled(bool enabled)
        {
            if (enabled)
            {
                string? path = _executablePath();
                if (string.IsNullOrEmpty(path))
                {
                    throw new InvalidOperationException("Der Pfad der Anwendung konnte nicht ermittelt werden.");
                }

                using (var run = Registry.CurrentUser.CreateSubKey(_runKeyPath, writable: true))
                {
                    run.SetValue(ValueName, Quote(path), RegistryValueKind.String);
                }
                DeleteValue(_approvedKeyPath);
            }
            else
            {
                DeleteValue(_runKeyPath);
                DeleteValue(_approvedKeyPath);
            }
        }

        /// <summary>
        /// Start-up housekeeping: if the app is registered but the registered executable no longer exists
        /// (the user moved the app), the entry is pointed at this process's file. **Never creates the entry**,
        /// and never repoints one whose target still exists - otherwise starting a Debug build from Visual
        /// Studio would hijack the autostart of the installed copy. Returns whether it changed the value.
        /// </summary>
        public bool UpdatePathIfRegistered()
        {
            string? registered = GetRegisteredValue();
            if (string.IsNullOrWhiteSpace(registered)) return false;

            string? current = _executablePath();
            if (string.IsNullOrEmpty(current)) return false;

            string registeredExecutable = ExecutableOf(registered);
            if (string.Equals(Path.GetFullPath(registeredExecutable), Path.GetFullPath(current), StringComparison.OrdinalIgnoreCase)) return false;
            if (File.Exists(registeredExecutable)) return false;

            using var run = Registry.CurrentUser.CreateSubKey(_runKeyPath, writable: true);
            run.SetValue(ValueName, Quote(current), RegistryValueKind.String);
            return true;
        }

        private static void DeleteValue(string keyPath)
        {
            using var key = Registry.CurrentUser.OpenSubKey(keyPath, writable: true);
            key?.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
