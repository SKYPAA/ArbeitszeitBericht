using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using ArbeitszeitBericht.Services;

namespace ArbeitszeitBericht.Tests;

/// <summary>The update check and the install preparation. No test touches the network (fake HTTP handler) or the real app folder.</summary>
public sealed class UpdateServiceTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "ArbeitszeitBerichtTests", "Update" + Guid.NewGuid().ToString("N"));

    public UpdateServiceTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        // The service keeps static state (the newest release); do not leak it into other tests.
        try { if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true); } catch { }
    }

    private sealed class FakeHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _respond;
        public List<Uri> Requests { get; } = new();
        public FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => _respond = respond;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(_respond(request));
        }
    }

    private static UpdateService Service(FakeHandler handler) => new(new HttpClient(handler), "https://api.example.test/releases/latest");

    private static HttpResponseMessage Json(string body, HttpStatusCode code = HttpStatusCode.OK) =>
        new(code) { Content = new StringContent(body) };

    private static string ReleaseJson(string tag, string assetsJson = "[]", string extra = "") =>
        $"{{\"tag_name\":\"{tag}\",\"draft\":false,\"prerelease\":false{extra},\"assets\":{assetsJson}}}";

    private static string Asset(string name, string url, long size = 100, string? digest = null) =>
        "{\"name\":\"" + name + "\",\"browser_download_url\":\"" + url + "\",\"size\":" + size
        + (digest == null ? "" : ",\"digest\":\"" + digest + "\"") + "}";

    // ---- versions ----

    [Theory]
    [InlineData("v1.19.0.0", "1.19.0.0")]
    [InlineData("1.19.0.0", "1.19.0.0")]
    [InlineData("V1.19", "1.19.0.0")]
    [InlineData("v1.19.2", "1.19.2.0")]
    [InlineData("v1.19.0.0-beta.1", "1.19.0.0")]
    public void ParseTag_ReadsVersions(string tag, string expected) =>
        Assert.Equal(Version.Parse(expected), UpdateService.ParseTag(tag));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("nightly")]
    [InlineData("v1")]
    public void ParseTag_RejectsNonVersions(string? tag) => Assert.Null(UpdateService.ParseTag(tag));

    [Fact]
    public void IsNewer_ComparesAllFourParts_AndTreatsMissingPartsAsZero()
    {
        Assert.True(UpdateService.IsNewer(new Version(1, 19, 0, 0), new Version(1, 18, 6, 1)));
        Assert.True(UpdateService.IsNewer(new Version(1, 18, 6, 2), new Version(1, 18, 6, 1)));
        Assert.False(UpdateService.IsNewer(new Version(1, 18, 6, 1), new Version(1, 18, 6, 1)));
        Assert.False(UpdateService.IsNewer(new Version(1, 18, 0, 0), new Version(1, 18, 6, 1)));
        // "1.19" (Build/Revision -1) is the same as 1.19.0.0, not older.
        Assert.False(UpdateService.IsNewer(new Version(1, 19), new Version(1, 19, 0, 0)));
        // 1.10 is newer than 1.9 (a text comparison would say the opposite).
        Assert.True(UpdateService.IsNewer(new Version(1, 10, 0, 0), new Version(1, 9, 9, 9)));
    }

    [Fact]
    public void CurrentVersion_IsTheFileVersionOfTheApp()
    {
        var v = UpdateService.CurrentVersion;
        Assert.True(v.Major >= 1, "the file version of the app assembly must be set");
    }

    // ---- reading a release ----

    [Fact]
    public void ParseRelease_TakesTheZipAndItsDigest_AndBuildsThePageUrlItself()
    {
        string json = ReleaseJson("v1.19.0.0",
            "[" + Asset("notes.txt", "https://github.com/x/y/releases/download/v1.19.0.0/notes.txt") + ","
            + Asset("ArbeitszeitBericht-1.19.0.0-win-x64.zip", "https://github.com/SKYPAA/ArbeitszeitBericht/releases/download/v1.19.0.0/a.zip", 4242, "sha256:ABCDEF") + "]",
            ",\"html_url\":\"https://evil.example/phish\"");

        var info = UpdateService.ParseRelease(json)!;

        Assert.Equal(new Version(1, 19, 0, 0), info.Version);
        Assert.Equal("ArbeitszeitBericht-1.19.0.0-win-x64.zip", info.AssetName);
        Assert.Equal("https://github.com/SKYPAA/ArbeitszeitBericht/releases/download/v1.19.0.0/a.zip", info.AssetUrl);
        Assert.Equal(4242, info.AssetSize);
        Assert.Equal("abcdef", info.Sha256);
        Assert.StartsWith("https://github.com/SKYPAA/ArbeitszeitBericht/releases/tag/", info.PageUrl);
        Assert.Equal("v1.19.0.0", info.DisplayVersion);
    }

    [Fact]
    public void ParseRelease_IgnoresZipsFromOtherHostsAndPlainHttp()
    {
        string json = ReleaseJson("v1.19.0.0",
            "[" + Asset("a.zip", "https://evil.example/a.zip") + "," + Asset("b.zip", "http://github.com/x/b.zip") + "]");

        var info = UpdateService.ParseRelease(json)!;

        Assert.Null(info.AssetUrl);
    }

    [Fact]
    public void ParseRelease_SkipsDraftsPreReleasesAndForeignTags()
    {
        Assert.Null(UpdateService.ParseRelease("{\"tag_name\":\"v2.0.0.0\",\"draft\":true,\"assets\":[]}"));
        Assert.Null(UpdateService.ParseRelease("{\"tag_name\":\"v2.0.0.0\",\"prerelease\":true,\"assets\":[]}"));
        Assert.Null(UpdateService.ParseRelease("{\"tag_name\":\"nightly\",\"assets\":[]}"));
        Assert.Null(UpdateService.ParseRelease("[]"));
    }

    // ---- installable releases ("Andere Version installieren": newer and older ones) ----

    private static string Zip(string tag) =>
        Asset("app.zip", "https://github.com/SKYPAA/ArbeitszeitBericht/releases/download/" + tag + "/app.zip");

    [Fact]
    public void InstallableReleases_AreAllOtherVersionsWithAZip_NewestFirst_AndNoDuplicates()
    {
        string json = "[" + string.Join(",",
            ReleaseJson("v3.0.0.0", "[" + Zip("v3.0.0.0") + "]", ",\"body\":\"## Neu\\n- Punkt\""),  // newer than the running 2.0: offered too
            ReleaseJson("v2.0.0.0", "[" + Zip("v2.0.0.0") + "]"),                           // the running version itself
            ReleaseJson("v1.5.0.0", "[" + Zip("v1.5.0.0") + "]", ",\"published_at\":\"2026-03-01T10:00:00Z\""),
            ReleaseJson("v1.9.0.0", "[" + Zip("v1.9.0.0") + "]"),
            ReleaseJson("v1.8.0.0"),                                                         // no zip: cannot be installed
            ReleaseJson("v1.9.0.0", "[" + Zip("v1.9.0.0") + "]"),                           // listed twice
            "{\"tag_name\":\"v1.7.0.0\",\"draft\":true,\"assets\":[" + Zip("v1.7.0.0") + "]}") + "]";

        var list = UpdateService.ParseInstallableReleases(json, new Version(2, 0, 0, 0));

        Assert.Equal(new[] { new Version(3, 0, 0, 0), new Version(1, 9, 0, 0), new Version(1, 5, 0, 0) }, list.Select(r => r.Version));
        Assert.Equal(new DateTime(2026, 3, 1, 10, 0, 0, DateTimeKind.Utc), list[2].PublishedAt);
        Assert.Equal("## Neu\n- Punkt", list[0].Notes);   // the notes of each release come along for the picker
        Assert.All(list, r => Assert.NotNull(r.AssetUrl));
    }

    [Fact]
    public void InstallableReleases_AreCapped_AndAnEmptyOrWrongResponseGivesNone()
    {
        string many = "[" + string.Join(",", Enumerable.Range(1, 40).Select(i => ReleaseJson($"v1.{i}.0.0", "[" + Zip($"v1.{i}.0.0") + "]"))) + "]";

        Assert.Equal(UpdateService.MaxListedReleases, UpdateService.ParseInstallableReleases(many, new Version(9, 0, 0, 0)).Count);
        Assert.Empty(UpdateService.ParseInstallableReleases("[]", new Version(9, 0, 0, 0)));
        Assert.Empty(UpdateService.ParseInstallableReleases("{}", new Version(9, 0, 0, 0)));
    }

    [Fact]
    public async Task GetInstallableReleases_ReadsTheListUrl_AndReportsErrors()
    {
        var current = UpdateService.CurrentVersion;
        string older = ReleaseJson("v0.0.1", "[" + Zip("v0.0.1") + "]");
        var ok = new FakeHandler(_ => Json("[" + older + "]"));
        var service = new UpdateService(new HttpClient(ok), "https://api.example.test/latest", "https://api.example.test/list");

        var (releases, error) = await service.GetInstallableReleasesAsync();

        Assert.Null(error);
        Assert.Single(releases);
        Assert.Equal("https://api.example.test/list", ok.Requests.Single().ToString());

        var (none, rateLimited) = await new UpdateService(new HttpClient(new FakeHandler(_ => Json("{}", HttpStatusCode.Forbidden))), "https://x.test/l", "https://x.test/list").GetInstallableReleasesAsync();
        Assert.Empty(none);
        Assert.NotNull(rateLimited);

        var (_, offline) = await new UpdateService(new HttpClient(new FakeHandler(_ => throw new HttpRequestException("offline"))), "https://x.test/l", "https://x.test/list").GetInstallableReleasesAsync();
        Assert.NotNull(offline);
        Assert.True(current > new Version(0, 0, 1, 0));
    }

    // ---- check ----

    [Fact]
    public async Task Check_FindsANewerRelease_AndPublishesItAsLatest()
    {
        var handler = new FakeHandler(_ => Json(ReleaseJson("v99.0.0.0",
            "[" + Asset("a.zip", "https://github.com/SKYPAA/ArbeitszeitBericht/releases/download/v99.0.0.0/a.zip") + "]")));
        int raised = 0;
        void OnChanged() => raised++;
        UpdateService.LatestChanged += OnChanged;
        try
        {
            var result = await Service(handler).CheckAsync();

            Assert.Equal(UpdateCheckStatus.UpdateAvailable, result.Status);
            Assert.Equal(new Version(99, 0, 0, 0), result.Update!.Version);
            Assert.Same(result.Update, UpdateService.Latest);
            Assert.Equal(1, raised);

            // The same release again changes nothing.
            await Service(handler).CheckAsync();
            Assert.Equal(1, raised);
        }
        finally
        {
            UpdateService.LatestChanged -= OnChanged;
            await Service(new FakeHandler(_ => Json("{}", HttpStatusCode.NotFound))).CheckAsync();   // resets Latest
        }
        Assert.Null(UpdateService.Latest);
    }

    [Fact]
    public async Task Check_SameOrOlderRelease_IsUpToDate()
    {
        var current = UpdateService.CurrentVersion;
        var same = await Service(new FakeHandler(_ => Json(ReleaseJson("v" + current)))).CheckAsync();
        var older = await Service(new FakeHandler(_ => Json(ReleaseJson("v0.0.1")))).CheckAsync();

        Assert.Equal(UpdateCheckStatus.UpToDate, same.Status);
        Assert.Equal(UpdateCheckStatus.UpToDate, older.Status);
        Assert.Null(UpdateService.Latest);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, UpdateCheckStatus.NoRelease)]
    [InlineData(HttpStatusCode.Forbidden, UpdateCheckStatus.Failed)]
    [InlineData(HttpStatusCode.TooManyRequests, UpdateCheckStatus.Failed)]
    [InlineData(HttpStatusCode.InternalServerError, UpdateCheckStatus.Failed)]
    public async Task Check_MapsHttpErrors(HttpStatusCode code, UpdateCheckStatus expected)
    {
        var result = await Service(new FakeHandler(_ => Json("{}", code))).CheckAsync();

        Assert.Equal(expected, result.Status);
        Assert.False(string.IsNullOrEmpty(result.Message));
    }

    [Fact]
    public async Task Check_NoNetworkOrGarbage_FailsWithoutThrowing()
    {
        var offline = await Service(new FakeHandler(_ => throw new HttpRequestException("offline"))).CheckAsync();
        var garbage = await Service(new FakeHandler(_ => Json("<html>proxy login</html>"))).CheckAsync();

        Assert.Equal(UpdateCheckStatus.Failed, offline.Status);
        Assert.Equal(UpdateCheckStatus.Failed, garbage.Status);
    }

    // ---- download and staging ----

    private byte[] MakeZip(Action<ZipArchive> fill)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true)) fill(zip);
        return stream.ToArray();
    }

    private static void AddFile(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name);
        using var writer = new StreamWriter(entry.Open());
        writer.Write(content);
    }

    private static UpdateInfo Release(string? sha = null) =>
        new(new Version(9, 9, 0, 0), "v9.9.0.0", "https://github.com/x/y/releases/tag/v9.9.0.0", "a.zip",
            "https://github.com/x/y/releases/download/v9.9.0.0/a.zip", 0, sha);

    [Fact]
    public async Task Stage_UnpacksTheZip_AndReportsProgress()
    {
        byte[] zip = MakeZip(z => { AddFile(z, "ArbeitszeitBericht.exe", "exe"); AddFile(z, "lib/x.dll", "dll"); });
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zip) });
        var reports = new List<double>();

        var staged = await Service(handler).DownloadAndStageAsync(Release(Convert.ToHexString(SHA256.HashData(zip)).ToLowerInvariant()),
            "ArbeitszeitBericht.exe", new SyncProgress(reports), CancellationToken.None, _folder);

        Assert.True(File.Exists(Path.Combine(staged.PackageRoot, "ArbeitszeitBericht.exe")));
        Assert.True(File.Exists(Path.Combine(staged.PackageRoot, "lib", "x.dll")));
        Assert.False(File.Exists(Path.Combine(staged.Directory, "package.zip")));
        Assert.NotEmpty(reports);
        Assert.Equal(1.0, reports[^1]);
    }

    private sealed class SyncProgress : IProgress<double>
    {
        private readonly List<double> _into;
        public SyncProgress(List<double> into) => _into = into;
        public void Report(double value) => _into.Add(value);
    }

    [Fact]
    public async Task Stage_ZipWithOneWrappingFolder_IsFound()
    {
        byte[] zip = MakeZip(z => AddFile(z, "ArbeitszeitBericht-9.9/ArbeitszeitBericht.exe", "exe"));
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zip) });

        var staged = await Service(handler).DownloadAndStageAsync(Release(), "ArbeitszeitBericht.exe", null, CancellationToken.None, _folder);

        Assert.EndsWith("ArbeitszeitBericht-9.9", staged.PackageRoot);
    }

    [Fact]
    public async Task Stage_WrongChecksum_Throws_AndLeavesNothingBehind()
    {
        byte[] zip = MakeZip(z => AddFile(z, "ArbeitszeitBericht.exe", "exe"));
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zip) });

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            Service(handler).DownloadAndStageAsync(Release(new string('0', 64)), "ArbeitszeitBericht.exe", null, CancellationToken.None, _folder));

        Assert.False(Directory.Exists(Path.Combine(_folder, "9.9.0.0")));
    }

    [Fact]
    public async Task Stage_ZipWithoutTheExe_Throws()
    {
        byte[] zip = MakeZip(z => AddFile(z, "readme.txt", "hi"));
        var handler = new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(zip) });

        await Assert.ThrowsAsync<InvalidDataException>(() =>
            Service(handler).DownloadAndStageAsync(Release(), "ArbeitszeitBericht.exe", null, CancellationToken.None, _folder));
    }

    [Fact]
    public async Task Stage_RefusesAnUntrustedUrl_WithoutAnyRequest()
    {
        var handler = new FakeHandler(_ => throw new InvalidOperationException("must not be called"));
        var evil = Release() with { AssetUrl = "https://evil.example/a.zip" };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            Service(handler).DownloadAndStageAsync(evil, "ArbeitszeitBericht.exe", null, CancellationToken.None, _folder));
        Assert.Empty(handler.Requests);
    }

    // ---- install script ----

    [Fact]
    public void InstallScript_WaitsForTheProcess_CopiesWithoutDeleting_AndRestarts()
    {
        string script = UpdateService.BuildInstallScript(4242, @"C:\Temp\u\1.0\files", @"C:\Apps\AZB\", @"C:\Apps\AZB\ArbeitszeitBericht.exe", @"C:\Temp\u\1.0", @"C:\Temp\u\failed.txt");

        Assert.Contains("set \"PID=4242\"", script);
        Assert.Contains("set \"SRC=C:\\Temp\\u\\1.0\\files\"", script);
        Assert.Contains("set \"DST=C:\\Apps\\AZB\"", script);            // no trailing backslash (it would escape the quote)
        Assert.Contains("robocopy \"%SRC%\" \"%DST%\" /E ", script);
        Assert.DoesNotContain("/MIR", script);                          // never delete files of the app folder (logs, user files)
        Assert.DoesNotContain("/PURGE", script);
        Assert.Contains("start \"\" \"%EXE%\"", script);
        Assert.True(script.IndexOf(":wait", StringComparison.Ordinal) < script.IndexOf("robocopy", StringComparison.Ordinal));
        Assert.DoesNotContain("\n", script.Replace("\r\n", ""));        // CRLF only
    }

    [Fact]
    public void InstallScript_EscapesPercentSigns()
    {
        string script = UpdateService.BuildInstallScript(1, @"C:\a%PATH%\f", @"C:\b", @"C:\b\x.exe", @"C:\a", @"C:\f.txt");

        Assert.Contains("set \"SRC=C:\\a%%PATH%%\\f\"", script);
    }

    [Fact]
    public void PrepareInstaller_WritesTheScript_AndClearsAnOldFailureMarker()
    {
        string marker = Path.Combine(_folder, "failed.txt");
        File.WriteAllText(marker, "old");
        var staged = new StagedUpdate(Path.Combine(_folder, "1.0"), Path.Combine(_folder, "1.0", "files"));

        var psi = UpdateService.PrepareInstaller(staged, _folder, Path.Combine(_folder, "x.exe"), _folder);

        Assert.True(File.Exists(Path.Combine(_folder, "install.cmd")));
        Assert.False(File.Exists(marker));
        Assert.Equal("cmd.exe", psi.FileName);
        Assert.True(psi.CreateNoWindow);
    }

    // ---- where an update may be installed ----

    [Theory]
    [InlineData(@"C:\src\ArbeitszeitBericht\bin\Debug\net10.0-windows")]
    [InlineData(@"C:\src\ArbeitszeitBericht\bin\Release\net10.0-windows\")]
    public void CanSelfUpdate_IsFalseForBuildOutput(string dir)
    {
        Assert.False(UpdateService.CanSelfUpdate(dir, out string reason));
        Assert.False(string.IsNullOrEmpty(reason));
    }

    [Fact]
    public void CanSelfUpdate_IsTrueForAWritableFolder_AndLeavesNoProbeFile()
    {
        Assert.True(UpdateService.CanSelfUpdate(_folder, out _));
        Assert.Empty(Directory.GetFiles(_folder));
    }

    [Fact]
    public void CanSelfUpdate_IsFalseForAFolderThatDoesNotExist() =>
        Assert.False(UpdateService.CanSelfUpdate(Path.Combine(_folder, "missing"), out _));
}
