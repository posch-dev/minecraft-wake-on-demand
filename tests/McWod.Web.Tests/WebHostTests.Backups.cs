using System.Net;
using McWod.App.Settings;
using McWod.Core;
using McWod.Core.Config;

namespace McWod.Web.Tests;

public sealed partial class WebHostTests
{
    private const string AutoFile = "server-20260101-120000.tar.gz";

    [Fact]
    public async Task BackupsFormShowsTheWrapperSettings()
    {
        await LoginAsync();

        var text = await http.GetStringAsync(new Uri("/api/backups", UriKind.Relative));

        Assert.Contains("\"ready\":true", text, StringComparison.Ordinal);
        Assert.Contains("\"id\":\"interval-hours\",\"group\":\"auto\",\"kind\":\"number\",\"label\":\"Every (hours)\",\"value\":\"6\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BackupsSaveSendsZerosLastAndWritesWaitToTheConfig()
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/backups/save", new { values = new Dictionary<string, string> { ["keep-days"] = "0", ["keep-count"] = "3", ["sleep-backup"] = "false" } }, csrf);

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Equal(["backup-set keep-count 3", "backup-set keep-days 0"], sent.Where(s => s.StartsWith("backup-set", StringComparison.Ordinal)));
        Assert.False(ConfigLoader.Load(ConfigPath, _ => null).Servers[0].Sleep.WaitForBackup);
    }

    [Fact]
    public async Task BackupsSaveThatStopsHalfWayKeepsWhatWentThroughInTheHistory()
    {
        var csrf = await LoginAsync();
        failing = "backup-set keep-days 0";

        using var res = await PostAsync("/api/backups/save", new { values = new Dictionary<string, string> { ["keep-days"] = "0", ["keep-count"] = "3", ["sleep-backup"] = "false" } }, csrf);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Contains("\"saved\":[\"keep-count\"]", await res.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal("keep-count", Assert.Single(SettingsHistory.Read(ConfigPath)).Id);
        Assert.True(ConfigLoader.Load(ConfigPath, _ => null).Servers[0].Sleep.WaitForBackup);
    }

    [Fact]
    public async Task BackupsListHasBothKindsNewestFirstAndLocksRestoreWhileRunning()
    {
        await LoginAsync();
        state = "online";

        var text = await http.GetStringAsync(new Uri("/api/backups/list", UriKind.Relative));

        Assert.True(text.IndexOf("Notchland-20260102", StringComparison.Ordinal) < text.IndexOf(AutoFile, StringComparison.Ordinal));
        Assert.Contains("\"restore\":\"stop the server first\"", text, StringComparison.Ordinal);
        Assert.Contains("Last backup:", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StoppedServerOnARunningPcCanRestoreInSuspendMode()
    {
        await LoginAsync();
        live.Servers[0].Sleep.Mode = "suspend";

        var text = await http.GetStringAsync(new Uri("/api/backups/list", UriKind.Relative));

        Assert.Contains(AutoFile, text, StringComparison.Ordinal);
        Assert.Contains("\"locks\":{}", text, StringComparison.Ordinal);
        Assert.Contains("\"pc_asleep\":false", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SuspendedPcTakesNoRestore()
    {
        var csrf = await LoginAsync();
        pcAsleep = true;

        using var res = await PostAsync("/api/backups/restore", new { file = AutoFile, auto = true, world = "Dner" }, csrf);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Contains("The server PC is asleep.", await res.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SuspendedPcIsNotAskedOverSsh()
    {
        await LoginAsync();
        pcAsleep = true;

        var text = await http.GetStringAsync(new Uri("/api/backups/list", UriKind.Relative));

        Assert.Contains("\"pc_asleep\":true", text, StringComparison.Ordinal);
        Assert.DoesNotContain("backups", asked);
    }

    [Fact]
    public async Task RestoreRunsOnAndEndsOnTheLiveStream()
    {
        var csrf = await LoginAsync();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var events = await http.GetAsync(new Uri("/api/events", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, cts.Token);
        using var reader = new StreamReader(await events.Content.ReadAsStreamAsync(cts.Token));
        await NextAsync(reader, "dashboard", cts.Token);

        using var res = await PostAsync("/api/backups/restore", new { file = AutoFile, auto = true, world = "Dner" }, csrf);

        Assert.Equal(HttpStatusCode.Accepted, res.StatusCode);
        Assert.Contains("Dner is restored from " + AutoFile, await NextAsync(reader, "restore_done", cts.Token), StringComparison.Ordinal);
        Assert.Contains("world-restore-auto Dner " + AutoFile, sent);
    }

    [Fact]
    public async Task RunningRestoreLocksWakeAndTheNextRestore()
    {
        var csrf = await LoginAsync();
        restoring = true;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var events = await http.GetAsync(new Uri("/api/events", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, cts.Token);
        using var reader = new StreamReader(await events.Content.ReadAsStreamAsync(cts.Token));

        Assert.Contains("\"wake\":\"wait for the restore\"", await NextAsync(reader, "dashboard", cts.Token), StringComparison.Ordinal);
        Assert.Contains("\"restore\":\"wait for the restore\"", await http.GetStringAsync(new Uri("/api/backups/list", UriKind.Relative), cts.Token), StringComparison.Ordinal);
        using var wake = await PostAsync("/api/actions/wake", null, csrf);
        Assert.Equal(HttpStatusCode.Conflict, wake.StatusCode);
    }

    [Fact]
    public async Task RestoreRefusedByCoreIsAConflict()
    {
        var csrf = await LoginAsync();
        failing = "world-restore-auto";

        using var res = await PostAsync("/api/backups/restore", new { file = AutoFile, auto = true, world = "Dner" }, csrf);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Contains("Disk full.", await res.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task DownloadStreamsTheArchiveAsAnAttachment()
    {
        await LoginAsync();

        using var res = await http.GetAsync(new Uri("/api/backups/download?kind=auto&file=" + AutoFile, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(AutoFile, res.Content.Headers.ContentDisposition?.FileNameStar);
        Assert.Equal("auto:" + AutoFile, await res.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("auto", "server-20260102-120000.tar.gz", false, HttpStatusCode.Conflict, "no backup")]
    [InlineData("auto", AutoFile, true, HttpStatusCode.Conflict, "The server PC is asleep.")]
    [InlineData("other", AutoFile, false, HttpStatusCode.BadRequest, "Bad request.")]
    public async Task DownloadRefusesBeforeAnyByte(string kind, string file, bool asleep, HttpStatusCode code, string text)
    {
        await LoginAsync();
        pcAsleep = asleep;

        using var res = await http.GetAsync(new Uri($"/api/backups/download?kind={kind}&file={file}", UriKind.Relative));

        Assert.Equal(code, res.StatusCode);
        Assert.Null(res.Content.Headers.ContentDisposition);
        Assert.Contains(text, await res.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(AutoFile, true, "Gronkh")]
    [InlineData("Dner-20260102-120000.tar.gz", false, null)]
    public async Task RestoreTakesOnlyListedBackupsAndWorlds(string file, bool auto, string? world)
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/backups/restore", new { file, auto, world }, csrf);

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.DoesNotContain(sent, s => s.StartsWith("world-restore", StringComparison.Ordinal));
    }

    // stands in for ServerAdmin.Backups.DownloadAsync: only AutoFile is there
    private static async Task DownloadAsync(bool auto, string file, Stream output, CancellationToken ct)
    {
        if (file != AutoFile)
        {
            throw new BackendException("no backup " + file);
        }

        await output.WriteAsync(System.Text.Encoding.UTF8.GetBytes((auto ? "auto:" : "world:") + file), ct);
    }
}
