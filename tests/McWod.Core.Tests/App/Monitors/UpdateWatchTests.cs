using System.Text;
using McWod.App.Monitors;
using McWod.App.Uninstall;
using McWod.Core;
using McWod.Core.Events;
using McWod.Core.Tests.Host.Install;
using McWod.Core.Tests.Host.Update;
using McWod.Host.Update;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.App.Monitors;

[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class UpdateWatchTests : IDisposable
{
    private const string Api = "http://api.test";
    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-watch").FullName;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 12, 16, 12, 0, 0, TimeSpan.Zero));
    private readonly Dictionary<string, byte[]> _files = [];
    private readonly List<WebhookEvent> _events = [];
    private bool _auto = true;
    private bool _idle = true;
    private bool _helper = true;

    private string Request => Path.Combine(_dir, ".helper-request");

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public async Task YoungReleaseWaitsThenInstallsAfterTwoDays()
    {
        var w = Make("1.2.0", Release("v1.3.0", 1));
        await w.PollAsync(default);
        Assert.False(File.Exists(Request));
        Assert.Equal("update_available", Assert.Single(_events).Name);

        _time.Advance(TimeSpan.FromDays(1));
        await w.PollAsync(default);
        Assert.Equal("update 1.3.0", File.ReadAllText(Request));
        Assert.Single(_events);
    }

    [Fact]
    public async Task BusyOffOrMajorNeverStartsByItself()
    {
        _idle = false;
        var busy = Make("1.2.0", Release("v1.3.0", 9));
        await busy.PollAsync(default);
        Assert.False(File.Exists(Request));
        _idle = true;
        _auto = false;
        await busy.PollAsync(default);
        Assert.False(File.Exists(Request));

        _auto = true;
        var major = Make("1.2.0", Release("v2.0.0", 9));
        await major.PollAsync(default);
        Assert.False(File.Exists(Request));
        Assert.True(major.Major);
        Assert.Equal("2.0.0", major.Request());
        Assert.Equal("update 2.0.0", File.ReadAllText(Request));
    }

    [Fact]
    public async Task RolledBackVersionIsNotTriedAgainButButtonWorks()
    {
        File.WriteAllText(Path.Combine(_dir, UpdateResult.FileName), """{"version":"1.3.0","from":"1.2.0","result":"rolled_back","reason":"did not start"}""");
        var w = Make("1.2.0", Release("v1.3.0", 9));
        await w.PollAsync(default);
        Assert.False(File.Exists(Request));
        Assert.Equal(["update_available", "update_rolled_back"], _events.Select(e => e.Name).Order());
        Assert.Equal("did not start", _events.Single(e => e.Name == "update_rolled_back").Reason);

        await w.PollAsync(default);
        Assert.Equal(2, _events.Count);
        Assert.Equal("1.3.0", w.Request());
    }

    [Fact]
    public async Task SilentHelperIsReportedAfterAWhile()
    {
        var w = Make("1.2.0", Release("v1.3.0", 9));
        await w.PollAsync(default);
        Assert.Equal("update 1.3.0", File.ReadAllText(Request));
        _time.Advance(TimeSpan.FromMinutes(10));
        await w.PollAsync(default);
        Assert.DoesNotContain(_events, e => e.Name == "update_failed");

        _time.Advance(TimeSpan.FromHours(1));
        await w.PollAsync(default);
        Assert.Equal("the helper on the device did not answer", Assert.Single(_events, e => e.Name == "update_failed").Reason);
        Assert.Equal("refused", w.Result?.Result);
        _time.Advance(TimeSpan.FromHours(1));
        await w.PollAsync(default);
        Assert.Single(_events, e => e.Name == "update_failed");
    }

    [Fact]
    public async Task FailedRollbackIsReportedAsFailed()
    {
        File.WriteAllText(Path.Combine(_dir, UpdateResult.FileName), """{"version":"1.3.0","from":"1.2.0","result":"rollback_failed","reason":"did not start"}""");
        var w = Make("1.3.0", Release("v1.3.0", 9));
        await w.PollAsync(default);
        Assert.Equal("rollback_failed", w.Result?.Result);
        Assert.Equal("did not start, the old version could not be put back yet", Assert.Single(_events, e => e.Name == "update_failed").Reason);
    }

    [Fact]
    public async Task NoHelperTriesNothingAndSaysWhat()
    {
        _helper = false;
        var w = Make("1.2.0", Release("v1.3.0", 9));
        await w.PollAsync(default);
        Assert.False(File.Exists(Request));
        Assert.Contains("download", w.Manual, StringComparison.Ordinal);
        Assert.Throws<BackendException>(w.Request);
        Assert.False(File.Exists(Request));
    }

    [Fact]
    public async Task NothingNewIsQuiet()
    {
        var w = Make("1.3.0", Release("v1.3.0", 9));
        await w.PollAsync(default);
        Assert.Null(w.Latest);
        Assert.Empty(_events);
        Assert.Throws<BackendException>(w.Request);
    }

    private byte[] Release(string tag, int daysOld) =>
        Encoding.UTF8.GetBytes($$"""{"tag_name":"{{tag}}","published_at":"{{_time.GetUtcNow().AddDays(-daysOld):O}}"}""");

    private UpdateWatch Make(string current, byte[] release)
    {
        _files[$"{Api}/repos/o/n/releases/latest"] = release;
        var env = new Dictionary<string, string> { ["MCWOD_API_BASE"] = Api };
        var updater = new Updater(new HttpClient(new UpdaterStub([], _files)), new FakeSystem(), "o/n", current, k => env.GetValueOrDefault(k));
        var device = new DeviceCleanup(_dir, k => k == "MCWOD_HELPER" && _helper ? "1" : null, p => p == "/.dockerenv" && _helper);
        return new UpdateWatch(updater, device, _dir, current, () => _auto, () => _idle, _events.Add, _time, NullLogger<UpdateWatch>.Instance);
    }
}
