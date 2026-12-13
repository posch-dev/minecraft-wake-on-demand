using System.Text.Json;
using McWod.Core.Events;
using McWod.Remote.Ssh;

namespace McWod.Core.Tests.App.Control;

/// <summary>stats, backups, history and wrapper changes.</summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class AdminCommandsTests : ControlServerTestBase
{
    [Fact]
    public async Task StatsWorldsAndNames()
    {
        Ssh.Answers["stats"] = new SshResult(0, "disk 10 20");
        Ssh.Answers["worlds"] = new SshResult(0, "world a 1 1700000000 *");
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"stats"}""");
        Assert.Equal(10240, JsonDocument.Parse((await r.ReadLineAsync())!).RootElement.GetProperty("stats").GetProperty("disk_used_bytes").GetInt64());
        await w.WriteLineAsync("""{"cmd":"worlds"}""");
        var world = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement.GetProperty("worlds")[0];
        Assert.Equal("a", world.GetProperty("name").GetString());
        Assert.True(world.GetProperty("selected").GetBoolean());
        await w.WriteLineAsync("""{"cmd":"world-item","args":["a","cake"]}""");
        Assert.Contains("a has Cake now", await r.ReadLineAsync(), StringComparison.Ordinal);
        await w.WriteLineAsync("""{"cmd":"worlds"}""");
        Assert.Contains("\"item\":\"cake\"", await r.ReadLineAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task BackupsAndBackupNow()
    {
        Ssh.Answers["backup-get"] = new SshResult(0, "setting enabled on\nsetting keep-days 7\nbackup server-20260101-120000.tar.gz 1 1767268800");
        Ssh.Answers["backup-now now"] = new SshResult(0, "backup done");
        Ssh.Answers["backup-set keep-count 3"] = new SshResult(0, "backup keep-count 3");
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"backups"}""");
        var j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
        Assert.True(j.GetProperty("settings").GetProperty("enabled").GetBoolean());
        Assert.Equal(7, j.GetProperty("settings").GetProperty("keep_days").GetInt32());
        Assert.Equal("server-20260101-120000.tar.gz", j.GetProperty("backups")[0].GetProperty("file").GetString());
        Assert.True(j.TryGetProperty("last", out _));
        await w.WriteLineAsync("""{"cmd":"backup-now"}""");
        Assert.Equal("backup done", JsonDocument.Parse((await r.ReadLineAsync())!).RootElement.GetProperty("message").GetString());
        await w.WriteLineAsync("""{"cmd":"backup-set","args":["keep-count","3"]}""");
        Assert.Equal("backup keep-count 3", JsonDocument.Parse((await r.ReadLineAsync())!).RootElement.GetProperty("message").GetString());
    }

    [Fact]
    public async Task BackupsReplyCarriesLastCheck()
    {
        Ssh.Answers["backup-get"] = new SshResult(0, "setting enabled on");
        Ssh.Answers["backup-check"] = new SshResult(0, "backup ok server-20260101-120000.tar.gz");
        await Admin.Backups.CheckAsync();
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"backups"}""");
        var j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
        Assert.True(j.TryGetProperty("checked_at", out _));
        Assert.True(j.GetProperty("check_ok").GetBoolean());
    }

    [Fact]
    public async Task ChangesPassArgsAndErrors()
    {
        Ssh.Answers["world-select a"] = new SshResult(1, "mcwod: stop the server first");
        Ssh.Answers["ops add Zombey"] = new SshResult(0, "Made Zombey a server operator");
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"world-select","args":["a"]}""");
        var j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
        Assert.False(j.GetProperty("ok").GetBoolean());
        Assert.Equal("stop the server first", j.GetProperty("error").GetString());
        await w.WriteLineAsync("""{"cmd":"ops","args":["add","Zombey"]}""");
        Assert.Equal("Made Zombey a server operator", JsonDocument.Parse((await r.ReadLineAsync())!).RootElement.GetProperty("message").GetString());
        Net.Status = null;
        await w.WriteLineAsync("""{"cmd":"world-select","args":["a b"]}""");
        Assert.Contains("bad argument", await r.ReadLineAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RiskyChangeIsAcceptedAtOnceAndStatusTellsTheEnd()
    {
        Ssh.Answers["set-version 1.21.4"] = new SshResult(0, "version set");
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"set-version","args":["1.21.4"]}""");
        var j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
        Assert.True(j.GetProperty("ok").GetBoolean());
        Assert.Equal("accepted", j.GetProperty("message").GetString());
        await Admin.Background.Running;
        await w.WriteLineAsync("""{"cmd":"status"}""");
        j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
        Assert.False(j.TryGetProperty("busy", out _));
        Assert.Equal("Version set to 1.21.4", j.GetProperty("change_result").GetString());
        Assert.False(j.GetProperty("change_failed").GetBoolean());
        await w.WriteLineAsync("""{"cmd":"set-version","args":["1.21 4"]}""");
        Assert.Contains("bad argument", await r.ReadLineAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task HistoryAndEvents()
    {
        History.Record(new WebhookEvent { Name = "player_join", Player = "Zombey", Time = DateTimeOffset.UtcNow });
        var (_, r2, w2) = await Connect();
        await w2.WriteLineAsync("""{"cmd":"events","args":["5"]}""");
        Assert.Equal("player_join", JsonDocument.Parse((await r2.ReadLineAsync())!).RootElement.GetProperty("events")[0].GetProperty("event").GetString());
        await w2.WriteLineAsync("""{"cmd":"history"}""");
        Assert.Equal("Zombey", JsonDocument.Parse((await r2.ReadLineAsync())!).RootElement.GetProperty("history").GetProperty("players")[0].GetProperty("name").GetString());
    }
}
