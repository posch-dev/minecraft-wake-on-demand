using System.Text.Json;
using McWod.Remote.Ssh;

namespace McWod.Core.Tests.App.Control;

/// <summary>player lists, bans and rcon.</summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class PlayerCommandsTests : ControlServerTestBase
{
    [Fact]
    public async Task BanThatCanNotBeWrittenKeepsTheServerOff()
    {
        Ssh.Answers["whitelist"] = Ssh.Answers["ops"] = Ssh.Answers["bans"] = new SshResult(0, "[]");
        Net.Status = null;
        Net.HostUp = true;
        Assert.True((await Control.HandleAsync("bans", ["add", "Dner", "Griefing"], CancellationToken.None)).Ok);
        Ssh.Answers["bans"] = new SshResult(1, "mcwod: disk broken");

        Assert.False((await Control.HandleAsync("wake", [], CancellationToken.None)).Ok);
        Assert.Equal(0, Backend.Starts);
    }

    [Fact]
    public async Task ServerWithABanItDoesNotTakeIsStopped()
    {
        Control.RetryDelay = TimeSpan.FromMilliseconds(1);
        Ssh.Answers["whitelist"] = Ssh.Answers["ops"] = Ssh.Answers["bans"] = new SshResult(0, "[]");
        Ssh.Answers["bans add Dner"] = new SshResult(1, "mcwod: rcon broken");
        await Control.HandleAsync("bans", ["add", "Dner"], CancellationToken.None);
        var stopped = new TaskCompletionSource();
        Backend.OnStop = stopped.SetResult;

        // started by hand, so nothing went into the files before
        await Instance.RefreshAsync();

        await stopped.Task.WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task PlayerListsTellTheNamesOnThem()
    {
        Ssh.Answers["props-get"] = new SshResult(0, "level-name=Gronkh\nworlds=Gronkh Notch\n");
        Ssh.Answers["whitelist"] = new SshResult(0, "[{\"name\":\"Paluten\"}]");
        Ssh.Answers["ops"] = Ssh.Answers["bans"] = new SshResult(0, "[]");
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"ops","args":["add","Paluten"]}""");
        Assert.Contains("saved", await r.ReadLineAsync(), StringComparison.Ordinal);
        await w.WriteLineAsync("""{"cmd":"player-lists"}""");
        var j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement;
        Assert.Equal("player_lists", j.GetProperty("type").GetString());
        Assert.Equal("Paluten", j.GetProperty("names").GetProperty("whitelist")[0].GetString());
        Assert.Equal("Paluten", j.GetProperty("names").GetProperty("ops")[0].GetString());
    }

    [Fact]
    public async Task RconForTheConsole()
    {
        Backend.OnRcon = () => "There are 0 of a max of 10 players online:";
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"rcon","args":["list"]}""");
        Assert.Contains("max of 10", await r.ReadLineAsync(), StringComparison.Ordinal);
        Assert.Equal(["list"], Backend.RconCommands);
    }
}
