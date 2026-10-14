using System.IO;
using ArbeitszeitBericht.Services;
using Microsoft.Win32;

namespace ArbeitszeitBericht.Tests;

/// <summary>
/// Every test works on a scratch key under HKCU\Software\ArbeitszeitBericht.Tests\{guid} (the key paths
/// are injected) - the user's real Run key is never touched, and nothing here may ever use
/// <see cref="StartupRegistrationService.Default"/>.
/// </summary>
public sealed class StartupRegistrationTests : IDisposable
{
    private readonly string _root = @"Software\ArbeitszeitBericht.Tests\" + Guid.NewGuid().ToString("N");
    private readonly string _folder;
    private readonly string _exe;

    private string RunKey => _root + @"\Run";
    private string ApprovedKey => _root + @"\StartupApproved";

    public StartupRegistrationTests()
    {
        _folder = Path.Combine(Path.GetTempPath(), "ArbeitszeitBerichtTests", "Startup" + Guid.NewGuid().ToString("N"), "with space");
        Directory.CreateDirectory(_folder);
        _exe = Path.Combine(_folder, "ArbeitszeitBericht.exe");
        File.WriteAllText(_exe, "not a real program");
    }

    private StartupRegistrationService Service(string? executable = null) =>
        new(RunKey, ApprovedKey, () => executable ?? _exe);

    private string? RunValue()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(StartupRegistrationService.ValueName) as string;
    }

    private void WriteApproved(byte firstByte)
    {
        using var key = Registry.CurrentUser.CreateSubKey(ApprovedKey, writable: true);
        var data = new byte[12];
        data[0] = firstByte;
        key.SetValue(StartupRegistrationService.ValueName, data, RegistryValueKind.Binary);
    }

    private bool HasApproved()
    {
        using var key = Registry.CurrentUser.OpenSubKey(ApprovedKey);
        return key?.GetValue(StartupRegistrationService.ValueName) != null;
    }

    private void WriteRun(string value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
        key.SetValue(StartupRegistrationService.ValueName, value, RegistryValueKind.String);
    }

    public void Dispose()
    {
        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(_root, throwOnMissingSubKey: false);
            using var tests = Registry.CurrentUser.OpenSubKey(@"Software\ArbeitszeitBericht.Tests", writable: true);
            if (tests != null && tests.SubKeyCount == 0 && tests.ValueCount == 0)
            {
                Registry.CurrentUser.DeleteSubKey(@"Software\ArbeitszeitBericht.Tests", throwOnMissingSubKey: false);
            }
        }
        catch (Exception)
        {
            // a leftover scratch key is harmless
        }

        try
        {
            Directory.Delete(Path.GetDirectoryName(_folder)!, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    [Fact]
    public void ByDefault_NothingIsRegistered()
    {
        var service = Service();

        Assert.False(service.IsEnabled());
        Assert.Null(service.GetRegisteredValue());
        Assert.Null(RunValue());
    }

    [Fact]
    public void Enabling_WritesTheQuotedPath()
    {
        var service = Service();

        service.SetEnabled(true);

        Assert.Equal("\"" + _exe + "\"", RunValue());   // the folder has a space: the path must be quoted
        Assert.True(service.IsEnabled());
    }

    [Fact]
    public void Disabling_RemovesBothValues()
    {
        var service = Service();
        service.SetEnabled(true);
        WriteApproved(0x02);

        service.SetEnabled(false);

        Assert.Null(RunValue());
        Assert.False(HasApproved());
        Assert.False(service.IsEnabled());
    }

    [Fact]
    public void Disabling_WhenNothingIsRegistered_IsHarmless()
    {
        var service = Service();

        service.SetEnabled(false);

        Assert.False(service.IsEnabled());
    }

    [Theory]
    [InlineData((byte)0x02, true)]
    [InlineData((byte)0x06, true)]
    [InlineData((byte)0x00, true)]
    [InlineData((byte)0x01, false)]
    [InlineData((byte)0x03, false)]   // switched off in Task-Manager
    [InlineData((byte)0x07, false)]
    public void IsEnabled_FollowsTheStartupApprovedFlag(byte firstByte, bool expectedEnabled)
    {
        var service = Service();
        WriteRun("\"" + _exe + "\"");
        WriteApproved(firstByte);

        Assert.Equal(expectedEnabled, service.IsEnabled());
    }

    [Fact]
    public void AnApprovedValueWithoutARunEntry_IsNotEnabled()
    {
        var service = Service();
        WriteApproved(0x02);

        Assert.False(service.IsEnabled());
    }

    [Fact]
    public void Enabling_ClearsAnEarlierTaskManagerDisable()
    {
        var service = Service();
        service.SetEnabled(true);
        WriteApproved(0x03);
        Assert.False(service.IsEnabled());

        service.SetEnabled(true);

        Assert.False(HasApproved());
        Assert.True(service.IsEnabled());
    }

    [Theory]
    [InlineData(null, true)]
    [InlineData(new byte[0], true)]
    [InlineData(new byte[] { 2, 0, 0 }, true)]
    [InlineData(new byte[] { 6 }, true)]
    [InlineData(new byte[] { 3 }, false)]
    [InlineData(new byte[] { 7, 1, 2 }, false)]
    public void IsApprovedValueEnabled(byte[]? data, bool expected) =>
        Assert.Equal(expected, StartupRegistrationService.IsApprovedValueEnabled(data));

    [Fact]
    public void Update_RepointsAnEntryWhoseFileIsGone()
    {
        WriteRun("\"C:\\NoSuchFolder\\ArbeitszeitBericht.exe\"");
        var service = Service();

        Assert.True(service.UpdatePathIfRegistered());

        Assert.Equal("\"" + _exe + "\"", RunValue());
    }

    [Fact]
    public void Update_LeavesAnEntryWhoseFileStillExists()
    {
        // e.g. the installed copy, while a Debug build from Visual Studio is what runs now
        string installed = Path.Combine(_folder, "Installed.exe");
        File.WriteAllText(installed, "x");
        WriteRun("\"" + installed + "\"");
        var service = Service();

        Assert.False(service.UpdatePathIfRegistered());

        Assert.Equal("\"" + installed + "\"", RunValue());
    }

    [Fact]
    public void Update_NeverCreatesTheEntry()
    {
        var service = Service();

        Assert.False(service.UpdatePathIfRegistered());

        Assert.Null(RunValue());
    }

    [Fact]
    public void Update_DoesNothingWhenThePathIsAlreadyRight()
    {
        WriteRun("\"" + _exe.ToUpperInvariant() + "\"");   // same file, different case
        var service = Service();

        Assert.False(service.UpdatePathIfRegistered());
    }

    [Fact]
    public void Update_DoesNotTouchTheStartupApprovedFlag()
    {
        WriteRun("\"C:\\NoSuchFolder\\ArbeitszeitBericht.exe\"");
        WriteApproved(0x03);
        var service = Service();

        service.UpdatePathIfRegistered();

        Assert.True(HasApproved());
        Assert.False(service.IsEnabled());   // still switched off by the user
    }

    [Theory]
    [InlineData("\"C:\\Program Files\\App\\app.exe\"", "C:\\Program Files\\App\\app.exe")]
    [InlineData("\"C:\\Program Files\\App\\app.exe\" --minimized", "C:\\Program Files\\App\\app.exe")]
    [InlineData("C:\\Tools\\app.exe", "C:\\Tools\\app.exe")]
    [InlineData("C:\\Program Files\\App\\app.exe /x", "C:\\Program Files\\App\\app.exe")]
    [InlineData("  \"C:\\a b\\c.exe\"  ", "C:\\a b\\c.exe")]
    public void ExecutableOf(string runValue, string expected) =>
        Assert.Equal(expected, StartupRegistrationService.ExecutableOf(runValue));

    [Fact]
    public void Quote_WrapsThePath() =>
        Assert.Equal("\"C:\\Program Files\\x.exe\"", StartupRegistrationService.Quote("C:\\Program Files\\x.exe"));

    [Fact]
    public void Enabling_WithoutAKnownExecutable_Throws()
    {
        var service = new StartupRegistrationService(RunKey, ApprovedKey, () => null);

        Assert.Throws<InvalidOperationException>(() => service.SetEnabled(true));
        Assert.Null(RunValue());
    }

    [Fact]
    public void TheDefaultKeysAreTheRealPerUserOnes()
    {
        Assert.Equal(@"Software\Microsoft\Windows\CurrentVersion\Run", StartupRegistrationService.DefaultRunKeyPath);
        Assert.Equal(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", StartupRegistrationService.DefaultApprovedKeyPath);
        Assert.Equal("ArbeitszeitBericht", StartupRegistrationService.ValueName);
    }
}
