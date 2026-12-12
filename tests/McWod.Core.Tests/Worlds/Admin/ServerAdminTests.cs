using McWod.Core;
using McWod.Core.Tests.Remote.Ssh;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public class ServerAdminTests
{
    [Fact]
    public async Task TpsOnlyWhenOnline()
    {
        var fake = new FakeSshRunner("disk 1 1");
        var backend = new FakeBackend { OnRcon = () => "TPS from last 1m, 5m, 15m: 19.5, 20.0, 20.0" };
        var admin = new ServerAdmin(fake, backend);
        Assert.Null((await admin.StatsAsync(false)).Tps);
        Assert.Empty(backend.RconCommands);
        var s = await admin.StatsAsync(true);
        Assert.Equal(19.5, s.Tps);
        Assert.Equal(["tps", "mspt"], backend.RconCommands);
    }

    [Fact]
    public async Task RconFailureLeavesTpsEmpty()
    {
        var admin = new ServerAdmin(new FakeSshRunner("disk 1 1"), new FakeBackend { RconError = new BackendException("down") });
        Assert.Null((await admin.StatsAsync(true)).Tps);
    }

    [Fact]
    public async Task PropsDecodeEscapes()
    {
        var p = await new ServerAdmin(new FakeSshRunner("motd=\\u00A77Hi\npvp=true\nenv.TYPE=PAPER\n"), new FakeBackend()).PropsAsync();
        Assert.Equal("\u00a77Hi", p["motd"]);
        Assert.Equal("PAPER", p["env.TYPE"]);
    }

    [Theory]
    [InlineData("world-select", new[] { "survival" }, "world-select survival")]
    [InlineData("props-set", new[] { "motd", "\u00a7eHi there" }, "props-set motd \\u00A7eHi there")]
    [InlineData("props-set", new[] { "resource-pack", "" }, "props-set resource-pack")]
    [InlineData("end-set", new[] { "off" }, "end-set off")]
    [InlineData("whitelist", new[] { "add", "Notch" }, "whitelist add Notch")]
    [InlineData("world-restore-auto", new[] { "Gronkh", "server-20260101-120000.tar.zst" }, "world-restore-auto Gronkh server-20260101-120000.tar.zst")]
    public async Task ChangesSendWords(string verb, string[] args, string sent)
    {
        var fake = new FakeSshRunner("ok");
        Assert.Equal("ok", await new ServerAdmin(fake, new FakeBackend()).ChangeAsync(verb, args));
        Assert.Equal([sent], fake.Sent);
    }

    [Fact]
    public async Task WorldKnownAfterCreateAndUnknownAfterDelete()
    {
        var admin = new ServerAdmin(new FakeSshRunner("ok"), new FakeBackend());
        Assert.Null(admin.HasWorld);
        admin.MarkNoWorld();
        Assert.False(admin.HasWorld);
        await admin.ChangeAsync("world-create", ["a"]);
        Assert.True(admin.HasWorld);
        await admin.ChangeAsync("world-delete", ["a"]);
        Assert.Null(admin.HasWorld);
        await admin.ChangeAsync("world-restore", ["a", "a-20260101-120000.tar.gz"]);
        Assert.True(admin.HasWorld);
    }

    [Theory]
    [InlineData("world-restore", "a-20260101-120000.tar.gz", true)]
    [InlineData("world-restore-auto", "server-20260101-120000.tar.gz", true)]
    [InlineData("world-create", "5", false)]
    public async Task OnlyARestoreHasNoTimeLimit(string verb, string arg, bool endless)
    {
        var fake = new FakeSshRunner("ok");
        await new ServerAdmin(fake, new FakeBackend()).ChangeAsync(verb, ["a", arg]);
        Assert.Equal(endless ? Timeout.InfiniteTimeSpan : TimeSpan.FromMinutes(60), fake.Limit);
    }

    [Theory]
    [InlineData("rcon", new[] { "stop" })]
    [InlineData("start", new[] { "x" })]
    [InlineData("world-select", new string[0])]
    [InlineData("world-select", new[] { "a b" })]
    [InlineData("world-restore", new[] { "a", "" })]
    [InlineData("props-set", new[] { "motd", "a\nb" })]
    [InlineData("props-set", new[] { "motd", "" })]
    public async Task ChangesRejectBadInput(string verb, string[] args)
    {
        var fake = new FakeSshRunner("ok");
        await Assert.ThrowsAsync<BackendException>(() => new ServerAdmin(fake, new FakeBackend()).ChangeAsync(verb, args));
        Assert.Empty(fake.Sent);
    }

    [Fact]
    public async Task WrapperErrorBecomesMessage()
    {
        var e = await Assert.ThrowsAsync<BackendException>(() => new ServerAdmin(new FakeSshRunner("mcwod: stop the server first", 1), new FakeBackend()).ChangeAsync("world-delete", ["a"]));
        Assert.Equal("stop the server first", e.Message);
    }

    [Fact]
    public async Task ConsoleStreamsLines()
    {
        var fake = new FakeSshRunner() { Lines = ["[INFO] a", "[INFO] b"] };
        var got = new List<string>();
        await new ServerAdmin(fake, new FakeBackend()).ConsoleAsync(got.Add);
        Assert.Equal(["[INFO] a", "[INFO] b"], got);
        Assert.Equal(["logs"], fake.Sent);
    }

    [Fact]
    public async Task ConsoleFailureThrows()
    {
        var fake = new FakeSshRunner("mcwod: data dir unknown, set MC_DATA_DIR in .env", 1);
        var e = await Assert.ThrowsAsync<BackendException>(() => new ServerAdmin(fake, new FakeBackend()).ConsoleAsync(_ => { }));
        Assert.Contains("MC_DATA_DIR", e.Message, StringComparison.Ordinal);
    }
}
