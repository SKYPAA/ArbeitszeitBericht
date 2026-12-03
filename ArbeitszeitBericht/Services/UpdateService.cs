using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Serilog;

namespace ArbeitszeitBericht.Services
{
    /// <summary>A published GitHub release that is newer than the running app (or the newest one, see <see cref="UpdateService.ParseRelease"/>).</summary>
    /// <param name="Version">The release's version (from its tag, e.g. <c>v1.19.0.0</c>), always four parts.</param>
    /// <param name="Tag">The release's git tag.</param>
    /// <param name="PageUrl">The release page on github.com (built from the tag, never taken from the response).</param>
    /// <param name="AssetUrl">Download URL of the zip with the built app; null when the release has no usable zip.</param>
    /// <param name="Sha256">Hex SHA-256 GitHub reports for the asset (null for older releases).</param>
    /// <param name="Notes">The release's notes (the markdown body of the GitHub release, cut at <see cref="UpdateService.MaxNotesLength"/>); null/empty when it has none.</param>
    public sealed record UpdateInfo(Version Version, string Tag, string PageUrl, string? AssetName, string? AssetUrl, long AssetSize, string? Sha256, DateTime? PublishedAt = null, string? Notes = null)
    {
        public string DisplayVersion => "v" + Version;
    }

    /// <summary>An unpacked update: <paramref name="Directory"/> is its work folder (removed after the install), <paramref name="PackageRoot"/> the folder with the new app files.</summary>
    public sealed record StagedUpdate(string Directory, string PackageRoot);

    public enum UpdateCheckStatus
    {
        UpToDate,
        UpdateAvailable,
        /// <summary>The repository has no published release yet.</summary>
        NoRelease,
        Failed
    }

    public sealed record UpdateCheckResult(UpdateCheckStatus Status, UpdateInfo? Update, string? Message);

    /// <summary>
    /// Looks for a newer version among the GitHub Releases of the project and installs it.
    /// <para>
    /// A release is a git tag <c>vX.Y.Z.W</c> whose assets contain a zip of the published app (built by
    /// <c>.github/workflows/release.yml</c>). The check compares the tag with the running file version. The update
    /// downloads that zip to the temp folder, checks its SHA-256 (when GitHub reports one) and unpacks it; then a
    /// small batch file waits for this process to end, copies the files over the app folder and starts the app
    /// again. The app's folder is never changed while it runs.
    /// </para>
    /// </summary>
    public sealed class UpdateService
    {
        public const string Owner = "SKYPAA";
        public const string Repository = "ArbeitszeitBericht";
        public static string LatestReleaseApiUrl => $"https://api.github.com/repos/{Owner}/{Repository}/releases/latest";
        public static string ReleaseListApiUrl => $"https://api.github.com/repos/{Owner}/{Repository}/releases?per_page=30";
        /// <summary>How many versions the "Andere Version installieren" list offers at most (the newest ones).</summary>
        public const int MaxListedReleases = 30;
        /// <summary>A release body longer than this is cut (it is shown in the settings; GitHub allows 125 000 characters).</summary>
        public const int MaxNotesLength = 20000;
        public static string ReleasePageUrl(string tag) => $"https://github.com/{Owner}/{Repository}/releases/tag/{Uri.EscapeDataString(tag)}";

        private static readonly Lazy<UpdateService> DefaultInstance = new(() => new UpdateService(CreateDefaultClient(), LatestReleaseApiUrl));

        /// <summary>The instance the app uses (real network). Tests build their own with a fake handler.</summary>
        public static UpdateService Default => DefaultInstance.Value;

        private readonly HttpClient _http;
        private readonly string _releaseUrl;
        private readonly string _releaseListUrl;

        public UpdateService(HttpClient http, string releaseUrl, string? releaseListUrl = null)
        {
            _http = http;
            _releaseUrl = releaseUrl;
            _releaseListUrl = releaseListUrl ?? ReleaseListApiUrl;
        }

        private static HttpClient CreateDefaultClient()
        {
            // The system proxy with the user's Windows credentials: behind a company proxy a bare HttpClient fails.
            var handler = new HttpClientHandler
            {
                UseProxy = true,
                DefaultProxyCredentials = CredentialCache.DefaultCredentials
            };
            var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ArbeitszeitBericht-UpdateCheck/" + CurrentVersion);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            client.DefaultRequestHeaders.Add("X-GitHub-Api-Version", "2022-11-28");
            return client;
        }

        #region State shared with the UI

        private static volatile UpdateInfo? _latest;

        /// <summary>The newer release found by the last check, or null (none found / not checked yet).</summary>
        public static UpdateInfo? Latest => _latest;

        /// <summary>Raised (on any thread) after <see cref="Latest"/> changed.</summary>
        public static event Action? LatestChanged;

        private static void SetLatest(UpdateInfo? value)
        {
            var old = _latest;
            _latest = value;
            if (!Equals(old, value))
            {
                LatestChanged?.Invoke();
            }
        }

        #endregion

        #region Versions

        /// <summary>The running app's version (the file version: the assembly version is pinned to Major.Minor.0.0).</summary>
        public static Version CurrentVersion
        {
            get
            {
                var attribute = typeof(UpdateService).Assembly
                    .GetCustomAttributes(typeof(System.Reflection.AssemblyFileVersionAttribute), false)
                    .OfType<System.Reflection.AssemblyFileVersionAttribute>()
                    .FirstOrDefault();
                return Version.TryParse(attribute?.Version, out var v) ? Normalize(v) : new Version(0, 0, 0, 0);
            }
        }

        /// <summary>A version with all four parts set (an unset part of <see cref="Version"/> is -1 and compares as older than 0).</summary>
        public static Version Normalize(Version v) =>
            new(Math.Max(v.Major, 0), Math.Max(v.Minor, 0), Math.Max(v.Build, 0), Math.Max(v.Revision, 0));

        /// <summary>"v1.19.0.0", "1.19" or "V1.19.0-beta" -> a four-part version; null when the tag is no version.</summary>
        public static Version? ParseTag(string? tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return null;
            string s = tag.Trim();
            if (s.StartsWith('v') || s.StartsWith('V')) s = s[1..];
            int suffix = s.IndexOfAny(new[] { '-', '+' });
            if (suffix >= 0) s = s[..suffix];
            return Version.TryParse(s, out var v) ? Normalize(v) : null;
        }

        public static bool IsNewer(Version candidate, Version current) => Normalize(candidate) > Normalize(current);

        #endregion

        #region Reading the release

        /// <summary>
        /// Reads the response of <c>/releases/latest</c>. Returns null for a draft or pre-release (the endpoint does
        /// not return those, but the check does not rely on it) and for a tag that is no version. The zip asset is
        /// only taken from github.com / githubusercontent.com over https.
        /// </summary>
        public static UpdateInfo? ParseRelease(string json)
        {
            using var doc = JsonDocument.Parse(json);
            return ParseRelease(doc.RootElement);
        }

        private static UpdateInfo? ParseRelease(JsonElement root)
        {
            if (root.ValueKind != JsonValueKind.Object) return null;

            if (root.TryGetProperty("draft", out var draft) && draft.ValueKind == JsonValueKind.True) return null;
            if (root.TryGetProperty("prerelease", out var pre) && pre.ValueKind == JsonValueKind.True) return null;

            string? tag = root.TryGetProperty("tag_name", out var tagElement) ? tagElement.GetString() : null;
            var version = ParseTag(tag);
            if (tag == null || version == null) return null;

            string? assetName = null, assetUrl = null, sha = null;
            long size = 0;
            if (root.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assets.EnumerateArray())
                {
                    string? name = asset.TryGetProperty("name", out var n) ? n.GetString() : null;
                    string? url = asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
                    if (name == null || url == null) continue;
                    if (!name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!IsTrustedDownloadUrl(url)) continue;

                    // The first zip wins, a "win-x64" one beats a zip of another kind.
                    bool better = assetUrl == null
                        || (name.Contains("win-x64", StringComparison.OrdinalIgnoreCase)
                            && !(assetName ?? "").Contains("win-x64", StringComparison.OrdinalIgnoreCase));
                    if (!better) continue;

                    assetName = name;
                    assetUrl = url;
                    size = asset.TryGetProperty("size", out var s) && s.TryGetInt64(out var sz) ? sz : 0;
                    string? digest = asset.TryGetProperty("digest", out var d) ? d.GetString() : null;
                    sha = digest != null && digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)
                        ? digest["sha256:".Length..].Trim().ToLowerInvariant()
                        : null;
                }
            }

            DateTime? published = root.TryGetProperty("published_at", out var pub) && pub.ValueKind == JsonValueKind.String
                && DateTime.TryParse(pub.GetString(), System.Globalization.CultureInfo.InvariantCulture,
                    System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var when)
                ? when : null;

            string? notes = root.TryGetProperty("body", out var bodyElement) && bodyElement.ValueKind == JsonValueKind.String
                ? bodyElement.GetString()
                : null;
            if (string.IsNullOrWhiteSpace(notes)) notes = null;
            else if (notes.Length > MaxNotesLength) notes = notes[..MaxNotesLength];

            return new UpdateInfo(version, tag, ReleasePageUrl(tag), assetName, assetUrl, size, sha, published, notes);
        }

        /// <summary>
        /// The releases of a <c>/releases</c> list that can be installed in place of the running version: every version
        /// except <paramref name="current"/> itself - newer and older ones - that has a zip asset; newest first, at most
        /// <see cref="MaxListedReleases"/>. Each carries its release notes (the body).
        /// </summary>
        public static IReadOnlyList<UpdateInfo> ParseInstallableReleases(string json, Version current)
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return Array.Empty<UpdateInfo>();

            return doc.RootElement.EnumerateArray()
                .Select(ParseRelease)
                .Where(r => r is { AssetUrl: not null } && Normalize(r.Version) != Normalize(current))
                .Select(r => r!)
                .GroupBy(r => r.Version)
                .Select(g => g.First())
                .OrderByDescending(r => r.Version)
                .Take(MaxListedReleases)
                .ToList();
        }

        public static bool IsTrustedDownloadUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return false;
            if (uri.Scheme != Uri.UriSchemeHttps) return false;
            string host = uri.Host.ToLowerInvariant();
            return host == "github.com" || host.EndsWith(".github.com") || host.EndsWith(".githubusercontent.com");
        }

        #endregion

        #region Check

        /// <summary>Asks GitHub for the newest release. Never throws (except for the caller's own cancellation).</summary>
        public async Task<UpdateCheckResult> CheckAsync(CancellationToken cancellationToken = default)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            try
            {
                using var response = await _http.GetAsync(_releaseUrl, timeout.Token).ConfigureAwait(false);

                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    SetLatest(null);
                    return new UpdateCheckResult(UpdateCheckStatus.NoRelease, null, "Es wurde noch keine Version veröffentlicht.");
                }
                if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                {
                    return new UpdateCheckResult(UpdateCheckStatus.Failed, null, "GitHub hat die Anfrage abgelehnt (Anfragelimit erreicht?). Bitte später erneut versuchen.");
                }
                if (!response.IsSuccessStatusCode)
                {
                    return new UpdateCheckResult(UpdateCheckStatus.Failed, null, $"GitHub antwortete mit Fehler {(int)response.StatusCode}.");
                }

                string json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
                var release = ParseRelease(json);
                if (release == null)
                {
                    return new UpdateCheckResult(UpdateCheckStatus.Failed, null, "Die neueste Version konnte nicht gelesen werden.");
                }

                if (IsNewer(release.Version, CurrentVersion))
                {
                    SetLatest(release);
                    return new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, release, null);
                }

                SetLatest(null);
                return new UpdateCheckResult(UpdateCheckStatus.UpToDate, null, null);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return new UpdateCheckResult(UpdateCheckStatus.Failed, null, "GitHub antwortet nicht (Zeitüberschreitung).");
            }
            catch (HttpRequestException ex)
            {
                Log.Warning(ex, "Update-Prüfung: keine Verbindung zu GitHub");
                return new UpdateCheckResult(UpdateCheckStatus.Failed, null, "Keine Verbindung zu GitHub.");
            }
            catch (JsonException ex)
            {
                Log.Warning(ex, "Update-Prüfung: ungültige Antwort von GitHub");
                return new UpdateCheckResult(UpdateCheckStatus.Failed, null, "Die Antwort von GitHub war ungültig.");
            }
        }

        /// <summary>
        /// The releases that can be installed instead of the running version, newer and older ones (the list of
        /// "Andere Version installieren"). Never throws (except for the caller's own cancellation); on failure
        /// <c>Error</c> says why.
        /// </summary>
        public async Task<(IReadOnlyList<UpdateInfo> Releases, string? Error)> GetInstallableReleasesAsync(CancellationToken cancellationToken = default)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            try
            {
                using var response = await _http.GetAsync(_releaseListUrl, timeout.Token).ConfigureAwait(false);
                if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests)
                {
                    return (Array.Empty<UpdateInfo>(), "GitHub hat die Anfrage abgelehnt (Anfragelimit erreicht?). Bitte später erneut versuchen.");
                }
                if (!response.IsSuccessStatusCode)
                {
                    return (Array.Empty<UpdateInfo>(), $"GitHub antwortete mit Fehler {(int)response.StatusCode}.");
                }

                string json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
                return (ParseInstallableReleases(json, CurrentVersion), null);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return (Array.Empty<UpdateInfo>(), "GitHub antwortet nicht (Zeitüberschreitung).");
            }
            catch (HttpRequestException ex)
            {
                Log.Warning(ex, "Versionsliste: keine Verbindung zu GitHub");
                return (Array.Empty<UpdateInfo>(), "Keine Verbindung zu GitHub.");
            }
            catch (JsonException ex)
            {
                Log.Warning(ex, "Versionsliste: ungültige Antwort von GitHub");
                return (Array.Empty<UpdateInfo>(), "Die Antwort von GitHub war ungültig.");
            }
        }

        #endregion

        #region Download and staging

        /// <summary>Where downloads and the install script live: one folder under the user's temp folder.</summary>
        public static string WorkRoot => Path.Combine(Path.GetTempPath(), "ArbeitszeitBericht-Update");

        /// <summary>
        /// Downloads the release zip, verifies it and unpacks it. The result names the folder that holds the new app
        /// files (the one that contains <paramref name="exeName"/>). On failure the partial files are removed and the
        /// exception is thrown.
        /// </summary>
        public async Task<StagedUpdate> DownloadAndStageAsync(UpdateInfo update, string exeName, IProgress<double>? progress, CancellationToken cancellationToken, string? workRoot = null)
        {
            if (update.AssetUrl == null || !IsTrustedDownloadUrl(update.AssetUrl))
            {
                throw new InvalidOperationException("Die Version enthält kein Installationspaket.");
            }

            string dir = Path.Combine(workRoot ?? WorkRoot, update.Version.ToString());
            try
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
                Directory.CreateDirectory(dir);
                string zipPath = Path.Combine(dir, "package.zip");

                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeout.CancelAfter(TimeSpan.FromMinutes(15));

                using (var response = await _http.GetAsync(update.AssetUrl, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    long total = response.Content.Headers.ContentLength ?? update.AssetSize;
                    await using var source = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
                    await using var target = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
                    var buffer = new byte[81920];
                    long done = 0;
                    int read;
                    while ((read = await source.ReadAsync(buffer, timeout.Token).ConfigureAwait(false)) > 0)
                    {
                        await target.WriteAsync(buffer.AsMemory(0, read), timeout.Token).ConfigureAwait(false);
                        done += read;
                        if (total > 0) progress?.Report(Math.Min(1.0, (double)done / total));
                    }
                }

                if (update.Sha256 != null)
                {
                    await using var check = File.OpenRead(zipPath);
                    string actual = Convert.ToHexString(await SHA256.HashDataAsync(check, cancellationToken).ConfigureAwait(false)).ToLowerInvariant();
                    if (actual != update.Sha256)
                    {
                        throw new InvalidDataException("Die Prüfsumme des heruntergeladenen Pakets stimmt nicht.");
                    }
                }

                string files = Path.Combine(dir, "files");
                ZipFile.ExtractToDirectory(zipPath, files);
                File.Delete(zipPath);

                string packageRoot = FindPackageRoot(files, exeName)
                    ?? throw new InvalidDataException($"Das Paket enthält keine {exeName}.");
                return new StagedUpdate(dir, packageRoot);
            }
            catch
            {
                DiscardStaged(dir);
                throw;
            }
        }

        /// <summary>The folder inside the unpacked zip that holds the app: the zip root, or a single folder inside it.</summary>
        public static string? FindPackageRoot(string extracted, string exeName)
        {
            if (File.Exists(Path.Combine(extracted, exeName))) return extracted;
            var subs = Directory.GetDirectories(extracted);
            if (subs.Length == 1 && File.Exists(Path.Combine(subs[0], exeName))) return subs[0];
            return null;
        }

        /// <summary>Removes a staged update's work folder; best effort.</summary>
        public static void DiscardStaged(string directory)
        {
            try
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Update-Dateien konnten nicht gelöscht werden");
            }
        }

        #endregion

        #region Installing

        /// <summary>
        /// False for a build started from Visual Studio (<c>bin\Debug</c>, <c>bin\Release</c>) and for an app folder
        /// the user cannot write to: replacing the files would not work or would overwrite a build output.
        /// </summary>
        public static bool CanSelfUpdate(string appDirectory, out string reason)
        {
            string normalized = appDirectory.Replace('/', '\\').TrimEnd('\\') + "\\";
            if (normalized.Contains("\\bin\\debug\\", StringComparison.OrdinalIgnoreCase)
                || normalized.Contains("\\bin\\release\\", StringComparison.OrdinalIgnoreCase))
            {
                reason = "Die App läuft aus einem Build-Ordner (Visual Studio).";
                return false;
            }

            try
            {
                string probe = Path.Combine(appDirectory, ".update-write-test-" + Guid.NewGuid().ToString("N"));
                File.WriteAllText(probe, "");
                File.Delete(probe);
            }
            catch (Exception)
            {
                reason = "Im Ordner der App darf nicht geschrieben werden.";
                return false;
            }

            reason = string.Empty;
            return true;
        }

        /// <summary>
        /// The batch file that waits for process <paramref name="processId"/> to end, copies <paramref name="sourceDir"/>
        /// over <paramref name="targetDir"/>, removes the staging folder and starts the app again. When something fails
        /// it writes <paramref name="failureMarker"/> and starts the (old) app anyway.
        /// </summary>
        public static string BuildInstallScript(int processId, string sourceDir, string targetDir, string exePath, string stagingDir, string failureMarker)
        {
            static string Set(string name, string value) =>
                // %% so cmd does not read a % in a path as a variable; no trailing backslash (it would escape robocopy's closing quote).
                $"set \"{name}={value.TrimEnd('\\').Replace("%", "%%")}\"";

            var sb = new StringBuilder();
            sb.AppendLine("@echo off");
            sb.AppendLine("chcp 65001 >nul");
            sb.AppendLine($"set \"PID={processId}\"");
            sb.AppendLine(Set("SRC", sourceDir));
            sb.AppendLine(Set("DST", targetDir));
            sb.AppendLine(Set("EXE", exePath));
            sb.AppendLine(Set("WORK", stagingDir));
            sb.AppendLine(Set("FAIL", failureMarker));
            sb.AppendLine("set /a TRIES=0");
            sb.AppendLine(":wait");
            sb.AppendLine("tasklist /FI \"PID eq %PID%\" /NH 2>nul | find \"%PID%\" >nul");
            sb.AppendLine("if errorlevel 1 goto copy");
            sb.AppendLine("set /a TRIES+=1");
            sb.AppendLine("if %TRIES% GEQ 90 goto failed");
            sb.AppendLine("ping -n 2 127.0.0.1 >nul");
            sb.AppendLine("goto wait");
            sb.AppendLine(":copy");
            sb.AppendLine("robocopy \"%SRC%\" \"%DST%\" /E /R:20 /W:1 /NFL /NDL /NJH /NJS /NP >nul");
            sb.AppendLine("if errorlevel 8 goto failed");
            sb.AppendLine("rd /s /q \"%WORK%\" >nul 2>&1");
            sb.AppendLine("start \"\" \"%EXE%\"");
            sb.AppendLine("exit /b 0");
            sb.AppendLine(":failed");
            sb.AppendLine("echo failed> \"%FAIL%\"");
            sb.AppendLine("start \"\" \"%EXE%\"");
            sb.AppendLine("exit /b 1");
            return sb.ToString().Replace("\r\n", "\n").Replace("\n", "\r\n");
        }

        public static string FailureMarkerPath => Path.Combine(WorkRoot, "failed.txt");

        /// <summary>
        /// Writes the install script and returns the process to start once the main window has closed. Separate from
        /// <see cref="Process.Start(ProcessStartInfo)"/> so everything that can fail is done before the app closes.
        /// </summary>
        public static ProcessStartInfo PrepareInstaller(StagedUpdate staged, string targetDir, string exePath, string? workRoot = null)
        {
            string root = workRoot ?? WorkRoot;
            Directory.CreateDirectory(root);
            string marker = Path.Combine(root, "failed.txt");
            if (File.Exists(marker)) File.Delete(marker);

            string script = Path.Combine(root, "install.cmd");
            File.WriteAllText(script, BuildInstallScript(Environment.ProcessId, staged.PackageRoot, targetDir, exePath, staged.Directory, marker), new UTF8Encoding(false));

            return new ProcessStartInfo("cmd.exe", $"/d /c \"\"{script}\"\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
        }

        /// <summary>Text of a failed earlier installation (and clears it), or null. Called once at startup.</summary>
        public static string? TakeInstallFailure()
        {
            try
            {
                string marker = FailureMarkerPath;
                if (!File.Exists(marker)) return null;
                File.Delete(marker);
                return "Das letzte Update konnte nicht installiert werden. Die bisherige Version läuft weiter.";
            }
            catch
            {
                return null;
            }
        }

        #endregion
    }
}
