using System.Text.Json;
using McWod.App.Control;
using McWod.Core.Config;
using McWod.Minecraft.Server;

namespace McWod.Core.Tests.App.Control;

/// <summary>status, wake, suspend, stop, restart and sleep.</summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class PowerCommandsTests : ControlServerTestBase
{
    [Fact]
    public async Task StatusAsleep()
    {
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"status"}""");
        var j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
        Assert.True(j.GetProperty("ok").GetBoolean());
        Assert.Equal("asleep", j.GetProperty("state").GetString());
        Assert.Equal("mc", j.GetProperty("server").GetString());
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task StatusTellsAStoppedServerFromASleepingPc(bool hostUp, bool asleep)
    {
        Instance.Config.Sleep.Mode = "suspend";
        Net.HostUp = hostUp;

        var asked = (StatusReply)await Control.HandleAsync("status", ["pc"], default);
        var plain = (StatusReply)await Control.HandleAsync("status", [], default);

        Assert.Equal("asleep", asked.State);
        Assert.Equal(asleep, asked.PcAsleep == true);
        Assert.Null(plain.PcAsleep);
    }

    [Fact]
    public async Task WakeGoesOnline()
    {
        Net.HostUp = true;
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"wake"}""");
        var j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
        Assert.True(j.GetProperty("ok").GetBoolean());
        Assert.Equal("online", j.GetProperty("state").GetString());
    }

    [Fact]
    public async Task WakeRefusedWhenForcedOff()
    {
        Net.HostUp = true;

        // 00:00-00:00 = whole day
        Instance.Config.Schedules.Add(new ScheduleConfig { Mode = "off", From = "00:00", To = "00:00" });
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"wake"}""");
        var j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
        Assert.False(j.GetProperty("ok").GetBoolean());
        Assert.Equal("forced off until 00:00", j.GetProperty("error").GetString());
        Assert.Equal(0, Net.Wols);

        Instance.Config.Schedules.Clear();
        await w.WriteLineAsync("""{"cmd":"wake"}""");
        Assert.Contains("\"ok\":true", await r.ReadLineAsync());
    }

    [Fact]
    public async Task WakeForceStartsInForcedOffWindow()
    {
        Instance.Config.Schedules.Add(new ScheduleConfig { Mode = "off", From = "00:00", To = "00:00" });
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"status"}""");
        Assert.Equal("00:00", JsonDocument.Parse((await r.ReadLineAsync())!).RootElement.GetProperty("forced_off_until").GetString());

        await w.WriteLineAsync("""{"cmd":"wake","args":["force"]}""");
        var j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
        Assert.True(j.GetProperty("ok").GetBoolean());
        Assert.Equal("online", j.GetProperty("state").GetString());
        Assert.True(Instance.ForcedStartRunning());
    }

    [Fact]
    public async Task RestartAfterForcedStartStaysUpInWindow()
    {
        Net.HostUp = true;
        Backend.OnStop = () => Net.Status = null;
        Backend.OnStart = () => Net.Status = new ServerVersion("1.21.4", 769);
        Instance.Config.Schedules.Add(new ScheduleConfig { Mode = "off", From = "00:00", To = "00:00" });
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"wake","args":["force"]}""");
        Assert.Contains("\"ok\":true", await r.ReadLineAsync());

        var j = await RestartAsync();
        Assert.True(j.GetProperty("ok").GetBoolean());
        Assert.Equal("online", j.GetProperty("state").GetString());
        Assert.Equal((1, 1), (Backend.Stops, Backend.Starts));
    }

    [Fact]
    public async Task WakeSuspendShowsInStatusAndAdminWakeStillWorks()
    {
        Net.HostUp = true;
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"wake-suspend","args":["15"]}""");
        var j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
        Assert.True(j.GetProperty("ok").GetBoolean());
        Assert.True(j.GetProperty("wake_suspended_until").GetDateTimeOffset() > DateTimeOffset.UtcNow.AddMinutes(14));

        // admin wake (socket) is not a join
        await w.WriteLineAsync("""{"cmd":"wake"}""");
        Assert.Contains("\"ok\":true", await r.ReadLineAsync());

        await w.WriteLineAsync("""{"cmd":"wake-resume"}""");
        var back = await r.ReadLineAsync();
        Assert.Contains("\"ok\":true", back);
        Assert.DoesNotContain("wake_suspended_until", back, StringComparison.Ordinal);
        await w.WriteLineAsync("""{"cmd":"wake-resume"}""");
        Assert.Contains("\"ok\":false", await r.ReadLineAsync());
    }

    [Theory]
    [InlineData("""{"cmd":"wake-suspend"}""")]
    [InlineData("""{"cmd":"wake-suspend","args":["0"]}""")]
    [InlineData("""{"cmd":"wake-suspend","args":["1441"]}""")]
    [InlineData("""{"cmd":"wake-suspend","args":["abc"]}""")]
    public async Task WakeSuspendRejectsBadMinutes(string request)
    {
        var (_, r, w) = await Connect();
        await w.WriteLineAsync(request);
        Assert.Contains("\"ok\":false", await r.ReadLineAsync());
        Assert.Null(Instance.WakeSuspension.Until);
    }

    [Fact]
    public async Task StopWorks()
    {
        await Instance.RefreshAsync();
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"stop"}""");
        var j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
        Assert.True(j.GetProperty("ok").GetBoolean());
        Assert.Equal(1, Backend.Stops);
    }

    [Fact]
    public async Task RestartStopsAndWakes()
    {
        Net.HostUp = true;
        await Instance.RefreshAsync();
        Backend.OnStop = () => Net.Status = null;
        Backend.OnStart = () => Net.Status = new ServerVersion("1.21.4", 769);
        var j = await RestartAsync();
        Assert.True(j.GetProperty("ok").GetBoolean());
        Assert.Equal("online", j.GetProperty("state").GetString());
        Assert.Equal((1, 1), (Backend.Stops, Backend.Starts));
    }

    [Fact]
    public async Task RestartStaysOffInForcedOffWindow()
    {
        await Instance.RefreshAsync();
        Backend.OnStop = () => Net.Status = null;
        Instance.Config.Schedules.Add(new ScheduleConfig { Mode = "off", From = "00:00", To = "00:00" });
        var j = await RestartAsync();
        Assert.True(j.GetProperty("ok").GetBoolean());
        Assert.Equal("asleep", j.GetProperty("state").GetString());
        Assert.Equal((1, 0), (Backend.Stops, Backend.Starts));
    }

    [Fact]
    public async Task RestartNeedsOnlineServer()
    {
        Assert.False((await RestartAsync()).GetProperty("ok").GetBoolean());
        Assert.Equal(0, Backend.Stops);
    }

    [Fact]
    public async Task SleepSuspends()
    {
        await Instance.RefreshAsync();
        Instance.Config.Sleep.Mode = "suspend";
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"sleep"}""");
        var j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
        Assert.True(j.GetProperty("ok").GetBoolean());
        Assert.Equal(1, Backend.Suspends);
    }

    [Theory]
    [InlineData("sleep")]
    [InlineData("stop")]
    public async Task FailedStopSaysWhy(string cmd)
    {
        await Instance.RefreshAsync();
        Backend.StopError = new BackendException("no route to host");
        var (_, r, w) = await Connect();
        await w.WriteLineAsync($$"""{"cmd":"{{cmd}}"}""");
        var j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
        Assert.False(j.GetProperty("ok").GetBoolean());
        Assert.Equal(cmd + " failed: no route to host", j.GetProperty("error").GetString());
    }

    [Fact]
    public async Task FailedRestartSaysWhy()
    {
        await Instance.RefreshAsync();
        Backend.StopError = new BackendException("no route to host");
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"restart"}""");
        var j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
        Assert.False(j.GetProperty("ok").GetBoolean());
        Assert.Equal("stop failed: no route to host", j.GetProperty("error").GetString());
    }

    private async Task<JsonElement> RestartAsync()
    {
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"restart"}""");
        return JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
    }
}
