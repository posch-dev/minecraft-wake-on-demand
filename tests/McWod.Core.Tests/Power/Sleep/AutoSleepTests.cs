using McWod.Core;
using McWod.Core.Config;
using McWod.Core.Tests;
using McWod.Core.Tests.Power.Server;
using McWod.Minecraft.Server;
using McWod.Power.Server;
using McWod.Power.Sleep;
using McWod.Remote.Backend;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Power.Sleep;

public sealed class AutoSleepTests
{
    private readonly FakeNet _net = new() { Status = new ServerVersion("1.21.4", 769) };
    private readonly FakeBackend _backend = new();
    private readonly FakeTimeProvider _time = new();
    private readonly ServerConfig _cfg = new();
    private readonly ServerInstance _server;
    private readonly PlayerTracker _tracker;
    private readonly AutoSleep _sleep;
    private string _reply = "There are 0 of a max of 10 players online:";

    public AutoSleepTests()
    {
        _server = new ServerInstance(_cfg, _backend, _net, _time, new ListLogger<ServerInstance>());
        _backend.OnRcon = () => _reply;
        _backend.OnStop = () => _net.Status = null;
        _tracker = new PlayerTracker(_server, _backend, _time, new ListLogger<PlayerTracker>());
        _sleep = new AutoSleep(_server, _backend, _tracker, _time, new ListLogger<AutoSleep>());
    }

    [Fact]
    public async Task RepeatedLoginsOnlyGetOneGrace()
    {
        await _server.RefreshAsync();
        await _tracker.PollAsync(default);
        _time.Advance(TimeSpan.FromMinutes(9));
        _tracker.NoteLogin();
        _time.Advance(TimeSpan.FromMinutes(1));
        await _sleep.CheckAsync(default);
        Assert.Equal(0, _backend.Stops);

        _tracker.NoteLogin();
        _time.Advance(TimeSpan.FromMinutes(1));
        await _sleep.CheckAsync(default);
        Assert.Equal(1, _backend.Stops);
    }

    [Fact]
    public async Task StopsAfterIdleTime()
    {
        await _server.RefreshAsync();
        await _tracker.PollAsync(default);
        _time.Advance(TimeSpan.FromMinutes(9));
        await _sleep.CheckAsync(default);
        Assert.Equal(0, _backend.Stops);

        _time.Advance(TimeSpan.FromMinutes(1));
        await _sleep.CheckAsync(default);
        Assert.Equal(1, _backend.Stops);
        Assert.Equal(0, _backend.Suspends);
        Assert.Equal(ServerState.Asleep, _server.State);
    }

    [Fact]
    public async Task BackupRunsAfterStopAndFailureDoesNotBlock()
    {
        var order = new List<string>();
        _backend.OnStop = () =>
        {
            order.Add("stop");
            _net.Status = null;
        };
        _sleep.AfterStop = _ =>
        {
            order.Add("backup");
            throw new BackendException("boom");
        };
        _cfg.Sleep.Mode = "suspend";
        await await StartIdleAsync();
        Assert.Equal(["stop", "backup"], order);
        Assert.Equal(1, _backend.Suspends);
    }

    [Fact]
    public async Task SuspendWaitsForBackup()
    {
        var done = new TaskCompletionSource();
        _sleep.AfterStop = _ => done.Task;
        _cfg.Sleep.Mode = "suspend";
        var sleeping = await StartIdleAsync();
        Assert.Equal(1, _backend.Stops);
        Assert.Equal(0, _backend.Suspends);

        done.SetResult();
        await sleeping;
        Assert.Equal(1, _backend.Suspends);
    }

    [Fact]
    public async Task NoWaitSuspendsAtOnceAndSkipsBackup()
    {
        var ran = false;
        _sleep.AfterStop = _ =>
        {
            ran = true;
            return Task.CompletedTask;
        };
        _cfg.Sleep.Mode = "suspend";
        _cfg.Sleep.WaitForBackup = false;
        await await StartIdleAsync();
        Assert.Equal(1, _backend.Suspends);
        Assert.False(ran);
    }

    [Fact]
    public async Task StopModeDoesNotWaitForBackup()
    {
        var done = new TaskCompletionSource();
        _sleep.AfterStop = _ => done.Task;
        await await StartIdleAsync();
        Assert.Equal(1, _backend.Stops);
        Assert.Equal(0, _backend.Suspends);
        done.SetResult();
    }

    [Fact]
    public async Task JoinDuringBackupWaitCancelsSuspend()
    {
        _net.HostUp = true;
        _backend.OnStart = () => _net.Status = new ServerVersion("1.21.4", 769);
        _sleep.AfterStop = ct => Task.Delay(Timeout.Infinite, ct);
        _cfg.Sleep.Mode = "suspend";
        var sleeping = await StartIdleAsync();
        Assert.Equal(1, _backend.Stops);

        await _server.WakeAsync();
        await sleeping;
        Assert.Equal(0, _backend.Suspends);
    }

    [Fact]
    public async Task JoinResetsTimer()
    {
        await _server.RefreshAsync();
        await _tracker.PollAsync(default);
        _time.Advance(TimeSpan.FromMinutes(9));
        _reply = "There are 1 of a max of 10 players online: GommeHD";
        await _tracker.PollAsync(default);
        _time.Advance(TimeSpan.FromMinutes(5));
        await _sleep.CheckAsync(default);
        Assert.Equal(0, _backend.Stops);

        // leaves, full idle time again
        _reply = "There are 0 of a max of 10 players online:";
        await _tracker.PollAsync(default);
        _time.Advance(TimeSpan.FromMinutes(9));
        await _sleep.CheckAsync(default);
        Assert.Equal(0, _backend.Stops);
        _time.Advance(TimeSpan.FromMinutes(1));
        await _sleep.CheckAsync(default);
        Assert.Equal(1, _backend.Stops);
    }

    [Fact]
    public async Task DisabledNeverStops()
    {
        _cfg.Sleep.Enabled = false;
        await _server.RefreshAsync();
        await _tracker.PollAsync(default);
        _time.Advance(TimeSpan.FromHours(5));
        await _sleep.CheckAsync(default);
        Assert.Equal(0, _backend.Stops);
    }

    [Fact]
    public async Task SuspendModeSuspendsAfterStop()
    {
        _cfg.Sleep.Mode = "suspend";
        await _server.RefreshAsync();
        await _tracker.PollAsync(default);
        _time.Advance(TimeSpan.FromMinutes(10));
        await _sleep.CheckAsync(default);
        Assert.Equal(1, _backend.Stops);
        Assert.Equal(1, _backend.Suspends);
    }

    [Theory]
    [InlineData("suspend", true, false, 1)]
    [InlineData("stop", true, false, 0)]
    [InlineData("suspend", false, false, 0)]
    [InlineData("suspend", true, true, 0)]
    public async Task StopWhileThePcBootsSuspendsItOnceItIsUp(string mode, bool enabled, bool wokenAgain, int suspends)
    {
        _cfg.Sleep.Mode = mode;
        _cfg.Sleep.Enabled = enabled;
        _net.Status = null;
        _backend.OnStart = () => _net.Status = new ServerVersion("1.21.4", 769);
        var wake = _server.WakeAsync();
        await PassAsync(() => _net.Wols == 1);
        var stop = _server.StopAsync();
        await PassAsync(() => stop.IsCompleted && wake.IsCompleted);
        Assert.True(await stop);
        Assert.Equal(0, _backend.Suspends);

        if (wokenAgain)
        {
            wake = _server.WakeAsync();
            await PassAsync(() => _net.Wols == 2);
        }

        _net.HostUp = true;
        await PassAsync(() => _backend.Suspends > 0, 50);
        Assert.Equal(suspends, _backend.Suspends);
        Assert.Equal(wokenAgain, await wake);
        Assert.Equal(wokenAgain ? 1 : 0, _backend.Starts);
    }

    [Theory]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    public async Task StopBeforeTheContainerStartsLeavesAPcThatWasOnAlone(bool wasOn, int suspends)
    {
        _cfg.Sleep.Mode = "suspend";
        _net.Status = null;
        _net.HostUp = wasOn;
        _net.OnWake = () => _net.HostUp = true;
        _backend.Status = ServerStatus.Stopped;
        var prepare = new TaskCompletionSource();
        _server.BeforeStart = () => prepare.Task;
        var wake = _server.WakeAsync();
        await PassAsync(() => _server.State == ServerState.Starting);
        var stop = _server.StopAsync();
        prepare.SetResult();
        await PassAsync(() => stop.IsCompleted && wake.IsCompleted);
        Assert.True(await stop);
        await PassAsync(() => _backend.Suspends > 0, 50);
        Assert.Equal(suspends, _backend.Suspends);
        Assert.Equal(0, _backend.Starts);
    }

    [Fact]
    public async Task FailedStopRetriesAfterAnotherIdlePeriod()
    {
        _backend.OnStop = null; // container still up after the failure
        _backend.StopError = new BackendException("boom");
        await _server.RefreshAsync();
        await _tracker.PollAsync(default);
        _time.Advance(TimeSpan.FromMinutes(10));
        await _sleep.CheckAsync(default);
        await _sleep.CheckAsync(default);
        Assert.Equal(1, _backend.Stops);
        Assert.Equal(0, _backend.Suspends);

        _time.Advance(TimeSpan.FromMinutes(10));
        await _sleep.CheckAsync(default);
        Assert.Equal(2, _backend.Stops);
    }

    [Fact]
    public async Task LateStopNeverSuspendsWhileTheContainerRuns()
    {
        _cfg.Sleep.Mode = "suspend";
        _net.HostUp = true;
        _backend.StopError = new BackendException("timed out"); // no ping anymore, container still saves
        await await StartIdleAsync();
        await _server.RefreshAsync();
        _time.Advance(TimeSpan.FromMinutes(10));
        await _sleep.CheckAsync(default);
        Assert.Equal(2, _backend.Stops);
        Assert.Equal(0, _backend.Suspends);

        _backend.StopError = null;
        _time.Advance(TimeSpan.FromMinutes(10));
        await _sleep.CheckAsync(default);
        Assert.Equal(1, _backend.Suspends);
    }

    [Fact]
    public async Task ForcedOffWarnsOnceThenCountsDownAndStops()
    {
        _cfg.Schedules.Add(new ScheduleConfig { Mode = "off", From = "23:00", To = "06:00" });
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 22, 50, 0, TimeSpan.Zero));
        _reply = "There are 1 of a max of 10 players online: GommeHD";
        await _server.RefreshAsync();
        await _tracker.PollAsync(default);
        await _sleep.CheckAsync(default);
        Assert.Empty(Says());

        _time.Advance(TimeSpan.FromMinutes(7));
        await _sleep.CheckAsync(default);
        await _sleep.CheckAsync(default);
        Assert.Equal(["say McWOD: server goes to sleep in 3 min (schedule)"], Says());
        Assert.Equal(0, _backend.Stops);

        _time.Advance(TimeSpan.FromMinutes(3));
        await RunCountdown();
        Assert.Equal(1, _backend.Stops);
        Assert.Equal("say McWOD: server goes to sleep in 10 s", Says()[1]);
        Assert.Equal(11, Says().Count);
    }

    [Fact]
    public async Task ForcedOffFailedStopWaitsIdlePeriodBeforeNextCountdown()
    {
        _cfg.Schedules.Add(new ScheduleConfig { Mode = "off", From = "23:00", To = "06:00" });
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 23, 30, 0, TimeSpan.Zero));
        _backend.OnStop = null;
        _backend.StopError = new BackendException("boom");
        await _server.RefreshAsync();
        await RunCountdown();
        Assert.Equal(1, _backend.Stops);
        Assert.Equal(10, Says().Count);

        _time.Advance(TimeSpan.FromMinutes(5));
        await _sleep.CheckAsync(default); // still waiting
        Assert.Equal(10, Says().Count);

        _time.Advance(TimeSpan.FromMinutes(5));
        await RunCountdown();
        Assert.Equal(2, _backend.Stops);
    }

    [Fact]
    public async Task WarningAlreadyPastOnStart()
    {
        _cfg.Schedules.Add(new ScheduleConfig { Mode = "off", From = "23:00", To = "06:00" });
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 22, 58, 30, TimeSpan.Zero));
        await _server.RefreshAsync();
        await _sleep.CheckAsync(default);
        Assert.Equal(["say McWOD: server goes to sleep in 2 min (schedule)"], Says());

        // started mid-window: no warning, straight to the countdown
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 20, 3, 0, 0, TimeSpan.Zero));
        _backend.RconCommands.Clear();
        await RunCountdown();
        Assert.Equal(1, _backend.Stops);
        Assert.DoesNotContain("min", Says()[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task ForcedOnBlocksIdleSleep()
    {
        _cfg.Schedules.Add(new ScheduleConfig { Mode = "on", From = "18:00", To = "20:00" });
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 19, 0, 0, TimeSpan.Zero));
        await _server.RefreshAsync();
        await _tracker.PollAsync(default);
        _time.Advance(TimeSpan.FromMinutes(30));
        await _sleep.CheckAsync(default);
        Assert.Equal(0, _backend.Stops);

        // window over, empty since long ago
        _time.Advance(TimeSpan.FromMinutes(31));
        await _sleep.CheckAsync(default);
        Assert.Equal(1, _backend.Stops);
    }

    [Fact]
    public async Task OnBeatsOff()
    {
        _cfg.Schedules.Add(new ScheduleConfig { Mode = "on", From = "00:00", To = "23:59" });
        _cfg.Schedules.Add(new ScheduleConfig { Mode = "off", From = "12:00", To = "13:00" });
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 12, 30, 0, TimeSpan.Zero));
        await _server.RefreshAsync();
        await RunCountdown();
        Assert.Equal(0, _backend.Stops);
    }

    [Fact]
    public async Task ForcedOnWakesAtWindowStartAndStopsAfter()
    {
        OnWindow("18:00", "20:00");
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 17, 59, 0, TimeSpan.Zero));
        await _sleep.CheckAsync(default);
        Assert.Equal(0, _backend.Starts);

        _time.Advance(TimeSpan.FromMinutes(1));
        await _sleep.CheckAsync(default);
        Assert.Equal(1, _backend.Starts);
        Assert.Equal(ServerState.Online, _server.State);

        // window over: nothing wakes it again
        _time.Advance(TimeSpan.FromMinutes(120));
        await _sleep.CheckAsync(default);
        await _sleep.CheckAsync(default);
        Assert.Equal(1, _backend.Starts);
        Assert.Equal(ServerState.Online, _server.State);
    }

    [Fact]
    public async Task ForcedOnWakesWhenStartedInsideWindow()
    {
        OnWindow("18:00", "20:00");
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 19, 0, 0, TimeSpan.Zero));
        await _sleep.CheckAsync(default);
        Assert.Equal(1, _backend.Starts);
    }

    [Fact]
    public async Task ForcedOnWaitsForARestoreWithoutUsingUpItsTries()
    {
        OnWindow("18:00", "20:00");
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 19, 0, 0, TimeSpan.Zero));
        _net.Status = null;
        _net.HostUp = true;
        _backend.OnStart = () => _net.Status = new ServerVersion("1.21.4", 769);
        var end = new TaskCompletionSource<string>();
        var restore = _server.RestoreAsync(() => end.Task);
        for (var i = 0; i < 5; i++)
        {
            await _sleep.CheckAsync(default);
        }

        Assert.Equal(0, _backend.Starts);
        end.SetResult("restored");
        await restore;
        await _sleep.CheckAsync(default);
        Assert.Equal(1, _backend.Starts);
    }

    [Fact]
    public async Task ForcedOnSkipsWithoutAWorldAndWakesOnceThereIsOne()
    {
        OnWindow("18:00", "20:00");
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 19, 0, 0, TimeSpan.Zero));
        _net.Status = null;
        _net.HostUp = true;
        _backend.OnStart = () => _net.Status = new ServerVersion("1.21.4", 769);
        var world = false;
        _server.HasWorld = () => world;
        for (var i = 0; i < 5; i++)
        {
            await _sleep.CheckAsync(default);
        }

        Assert.Equal(0, _backend.Starts);
        world = true;
        await _sleep.CheckAsync(default);
        Assert.Equal(1, _backend.Starts);
    }

    [Fact]
    public async Task ForcedOnRestartsAfterOutage()
    {
        OnWindow("18:00", "20:00");
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 19, 0, 0, TimeSpan.Zero));
        await _sleep.CheckAsync(default);
        _net.Status = null; // crashed
        _backend.Status = ServerStatus.Stopped;
        await _server.RefreshAsync();
        Assert.Equal(ServerState.Asleep, _server.State);

        _time.Advance(TimeSpan.FromMinutes(1));
        await _sleep.CheckAsync(default);
        Assert.Equal(2, _backend.Starts);
        Assert.Equal(ServerState.Online, _server.State);
    }

    [Fact]
    public async Task ForcedOnGivesUpAfterThreeFailuresAndResetsWhenOnline()
    {
        OnWindow("18:00", "20:00");
        _backend.OnStart = null;
        _backend.StartError = new BackendException("boom");
        _net.HostUp = true;
        _net.Status = null;
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 18, 0, 0, TimeSpan.Zero));
        var log = new ListLogger<AutoSleep>();
        var sleep = new AutoSleep(_server, _backend, _tracker, _time, log);
        for (var i = 0; i < 6; i++)
        {
            await sleep.CheckAsync(default);
            _time.Advance(TimeSpan.FromMinutes(5)); // past the backoff
        }

        Assert.Equal(3, _backend.Starts);
        Assert.Contains(log.Entries, e => e.Level == Microsoft.Extensions.Logging.LogLevel.Error);

        // server comes up by itself: counter back to 0
        _net.Status = new ServerVersion("1.21.4", 769);
        await _server.RefreshAsync();
        await sleep.CheckAsync(default);
        _net.Status = null;
        _backend.Status = ServerStatus.Stopped;
        await _server.RefreshAsync();
        _time.Advance(TimeSpan.FromMinutes(5));
        await sleep.CheckAsync(default);
        Assert.Equal(4, _backend.Starts);
    }

    [Fact]
    public async Task ForcedOnBeatsForcedOffForWaking()
    {
        OnWindow("00:00", "23:59");
        _cfg.Schedules.Add(new ScheduleConfig { Mode = "off", From = "12:00", To = "13:00" });
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 12, 30, 0, TimeSpan.Zero));
        await _sleep.CheckAsync(default);
        Assert.Equal(1, _backend.Starts);
    }

    [Fact]
    public async Task ForcedStartInOffWindowGetsNoWarningAndNoCountdown()
    {
        _cfg.Schedules.Add(new ScheduleConfig { Mode = "off", From = "12:00", To = "13:00" });
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 12, 30, 0, TimeSpan.Zero));
        _server.ForceStart();
        await _server.WakeAsync();
        _reply = "There is 1 of a max of 10 players online: Notch";
        await _tracker.PollAsync(default);

        // 2 min before the window's end: no warning, no stop
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 12, 58, 0, TimeSpan.Zero));
        await _sleep.CheckAsync(default).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Empty(Says());
        Assert.Equal(0, _backend.Stops);

        // next day's window: the forced start is over, countdown and stop as usual
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 20, 12, 30, 0, TimeSpan.Zero));
        await RunCountdown();
        Assert.Equal(1, _backend.Stops);
        Assert.Equal(10, Says().Count);
    }

    [Fact]
    public async Task ForcedStartInOffWindowSleepsWhenEmptyLikeAnyStart()
    {
        _cfg.Schedules.Add(new ScheduleConfig { Mode = "off", From = "12:00", To = "13:00" });
        _time.SetUtcNow(new DateTimeOffset(2026, 11, 19, 12, 30, 0, TimeSpan.Zero));
        _server.ForceStart();
        await _server.WakeAsync();
        await _tracker.PollAsync(default);

        _time.Advance(TimeSpan.FromMinutes(9));
        await _sleep.CheckAsync(default).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(0, _backend.Stops);

        // idle sleep, no countdown
        _time.Advance(TimeSpan.FromMinutes(1));
        await _sleep.CheckAsync(default).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1, _backend.Stops);
        Assert.Empty(Says());
    }

    [Fact]
    public async Task CountdownSaysTenSecondsWithTheGivenAction()
    {
        var run = _sleep.CountdownAsync("restarts", default);
        while (!run.IsCompleted)
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(1);
        }

        Assert.Equal(10, Says().Count);
        Assert.Equal("say McWOD: server restarts in 10 s", Says()[0]);
        Assert.Equal("say McWOD: server restarts in 1 s", Says()[^1]);
    }

    // empty long enough, returns the running check
    private async Task<Task> StartIdleAsync()
    {
        await _server.RefreshAsync();
        await _tracker.PollAsync(default);
        _time.Advance(TimeSpan.FromMinutes(10));
        var check = _sleep.CheckAsync(default);
        await Task.WhenAny(check, Task.Delay(50));
        return check;
    }

    // the fake clock only moves when told, 1 s per step
    private async Task PassAsync(Func<bool> done, int steps = 5000)
    {
        for (var i = 0; !done() && i < steps; i++)
        {
            await Task.Delay(1);
            _time.Advance(TimeSpan.FromSeconds(1));
        }
    }

    private void OnWindow(string from, string to)
    {
        _cfg.Schedules.Add(new ScheduleConfig { Mode = "on", From = from, To = to });
        _net.HostUp = true;
        _backend.OnStart = () => _net.Status = new ServerVersion("1.21.4", 769);
        _net.HostUp = true;
        _net.Status = null;
    }

    private List<string> Says() => _backend.RconCommands.Where(c => c.StartsWith("say", StringComparison.Ordinal)).ToList();

    // check blocks on 1 s delays, feed the fake clock
    private async Task RunCountdown()
    {
        var run = _sleep.CheckAsync(default);
        while (!run.IsCompleted)
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(1);
        }

        await run;
    }
}
