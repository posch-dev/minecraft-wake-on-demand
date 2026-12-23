using System.Text.Json;
using McWod.App.Control;
using McWod.Remote.Ssh;
using Microsoft.Extensions.Logging.Abstractions;

namespace McWod.Core.Tests.App.Control;

/// <summary>world restores and datapack routing.</summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class WorldCommandsTests : ControlServerTestBase
{
    [Fact]
    public async Task DatapacksRoute()
    {
        Ssh.Answers["props-get"] = new SshResult(0, "level-name=w\n");
        Ssh.Answers["datapacks w"] = new SshResult(0, "pack a.zip 2\n");
        var (_, r, w) = await Connect();
        await w.WriteLineAsync("""{"cmd":"datapacks","args":["w"]}""");
        var j = JsonDocument.Parse((await r.ReadLineAsync())!).RootElement.GetProperty("datapacks");
        Assert.Equal("a.zip", j[0].GetProperty("name").GetString());
        Assert.Equal(2048, j[0].GetProperty("size_bytes").GetInt64());

        await w.WriteLineAsync("""{"cmd":"datapack-enable","args":["w","a.zip"]}""");
        Assert.Contains("next start", await r.ReadLineAsync());
        await w.WriteLineAsync("""{"cmd":"datapack-remove","args":["..","a.zip"]}""");
        Assert.Contains("\"ok\":false", await r.ReadLineAsync());

        // routed, but this test admin has no modrinth client
        foreach (var cmd in new[] { """{"cmd":"modrinth-browse","args":["relevance","-","0","vein","miner"]}""", """{"cmd":"datapack-modrinth","args":["w","veinminer"]}""", """{"cmd":"datapack-updates","args":["w"]}""", """{"cmd":"addon-browse","args":["w","relevance","-","0","vein"]}""", """{"cmd":"addon-add","args":["w","veinminer"]}""", """{"cmd":"addon-breaking","args":["w","1.21.5"]}""", """{"cmd":"addon-plan","args":["w","veinminer"]}""" })
        {
            await w.WriteLineAsync(cmd);
            Assert.Contains("modrinth", await r.ReadLineAsync(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task RenameRenewsAnOldScriptFirst()
    {
        Net.Status = null;
        Net.HostUp = true;
        await Instance.RefreshAsync();
        Ssh.Answers["props-get"] = new SshResult(0, "level-name=w\nworlds=w\n");
        Ssh.Answers["version"] = new SshResult(0, "1.0.0");
        Admin.Wrapper = new WrapperSync(Ssh, "1.0.1", NullLogger.Instance);
        var reply = await Control.HandleAsync("world-rename", ["w", "notchland"], default);
        Assert.True(reply.Ok, reply.Error);
        var sent = Ssh.Sent.ToList();
        Assert.InRange(sent.IndexOf("self-update 1.0.1"), 0, sent.IndexOf("world-rename w notchland") - 1);
    }

    [Fact]
    public async Task WakeAndRestoreTellWhyTheyWait()
    {
        // online: the restore never reaches the wrapper
        Assert.Equal("stop the server first", (await Control.HandleAsync("world-restore", ["w", "w-20260101-120000.tar.gz"], default)).Error);
        Assert.DoesNotContain(Ssh.Sent, c => c.StartsWith("world-restore", StringComparison.Ordinal));

        Net.Status = null;
        Net.HostUp = true;
        await Instance.RefreshAsync();
        Assert.True((await Control.HandleAsync("world-restore-auto", ["w", "server-20260101-120000.tar.gz"], default)).Ok);
        Assert.Contains("world-restore-auto w server-20260101-120000.tar.gz", Ssh.Sent);

        var end = new TaskCompletionSource<string>();
        var restore = Instance.RestoreAsync(() => end.Task);
        Assert.True(((StatusReply)await Control.HandleAsync("status", [], default)).Restoring);
        Assert.Contains("a restore is running", (await Control.HandleAsync("wake", ["force"], default)).Error, StringComparison.Ordinal);
        Assert.Equal("wait for the restore", (await Control.HandleAsync("world-restore", ["w", "w-20260101-120000.tar.gz"], default)).Error);
        Assert.Equal(0, Backend.Starts);

        end.SetResult("restored");
        await restore;
        Assert.Null(((StatusReply)await Control.HandleAsync("status", [], default)).Restoring);
    }
}
