using McWod.Core;
using McWod.Core.Tests.Remote.Ssh;
using McWod.Remote.Ssh;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public class BackgroundChangesTests
{
    [Theory]
    [InlineData("set-version", "1.20.4", "Version set to 1.20.4")]
    [InlineData("set-type", "PAPER", "Type set to PAPER")]
    [InlineData("world-delete", "Notch", "World Notch deleted")]
    public async Task BackgroundChangeAcceptsAtOnceThenReports(string verb, string arg, string result)
    {
        var fake = new FakeSshRunner("no backup needed");
        var admin = new ServerAdmin(fake, new FakeBackend());
        var seen = new List<string>();
        admin.Notable += (_, e) => seen.Add(e.Name + ":" + e.Reason);
        Assert.Equal("accepted", admin.Background.Start(verb, [arg]));
        await admin.Background.Running;
        Assert.Null(admin.Background.Busy);
        Assert.False(admin.Background.Failed);
        Assert.Equal(result, admin.Background.Result);
        Assert.Equal(["change_done:" + result], seen);
        Assert.Equal([verb + " " + arg], fake.Sent);
    }

    [Fact]
    public async Task TypeAndVersionRunAsOneChange()
    {
        var gate = new TaskCompletionSource();
        var fake = new GatedSsh(gate.Task);
        var admin = new ServerAdmin(fake, new FakeBackend());
        var seen = new List<string>();
        admin.Notable += (_, e) => seen.Add(e.Name + ":" + e.Reason);
        Assert.Equal("accepted", admin.Background.Start("set-type-version", ["FABRIC", "1.21.4"]));
        Assert.Equal("Changing type and version...", admin.Background.Busy);
        gate.SetResult();
        await admin.Background.Running;
        Assert.Equal(["set-type FABRIC", "set-version 1.21.4"], fake.Sent);
        Assert.Equal(["change_done:Type set to FABRIC; Version set to 1.21.4"], seen);
    }

    [Fact]
    public async Task TypeAndVersionSaysWhatWentThroughWhenTheVersionFails()
    {
        var fake = new FakeSshRunner();
        fake.Script.Enqueue(() => new SshResult(0, "type set"));
        fake.Script.Enqueue(() => new SshResult(1, "mcwod: no such version"));
        var admin = new ServerAdmin(fake, new FakeBackend());
        admin.Background.Start("set-type-version", ["PAPER", "9.9"]);
        await admin.Background.Running;
        Assert.True(admin.Background.Failed);
        Assert.Equal("Type set to PAPER; version 9.9 not changed: no such version", admin.Background.Result);
        Assert.Equal(["set-type"], admin.Background.Done);
    }

    [Fact]
    public void TypeAndVersionNeedsBothAndChecksThem()
    {
        var admin = new ServerAdmin(new FakeSshRunner(), new FakeBackend());
        Assert.Throws<BackendException>(() => admin.Background.Start("set-type-version", ["PAPER"]));
        Assert.Throws<BackendException>(() => admin.Background.Start("set-type-version", ["PAPER", "1.21 4"]));
        Assert.Null(admin.Background.Busy);
    }

    [Fact]
    public async Task BackgroundChangeRefusesASecondOneWhileBusy()
    {
        var gate = new TaskCompletionSource();
        var fake = new GatedSsh(gate.Task);
        var admin = new ServerAdmin(fake, new FakeBackend());
        admin.Background.Start("set-version", ["1.21.4"]);
        Assert.Equal("Changing version...", admin.Background.Busy);
        var e = Assert.Throws<BackendException>(() => admin.Background.Start("set-type", ["PAPER"]));
        Assert.Contains("another change is running", e.Message, StringComparison.Ordinal);
        gate.SetResult();
        await admin.Background.Running;
        Assert.Null(admin.Background.Busy);
        Assert.Equal("accepted", admin.Background.Start("set-type", ["PAPER"]));
        await admin.Background.Running;
    }

    [Fact]
    public async Task BackgroundChangeFailureIsReported()
    {
        var fake = new FakeSshRunner();
        fake.Script.Enqueue(() => new SshResult(1, "mcwod: no such version"));
        var admin = new ServerAdmin(fake, new FakeBackend());
        var seen = new List<string>();
        admin.Notable += (_, e) => seen.Add(e.Name);
        admin.Background.Start("set-version", ["9.9"]);
        await admin.Background.Running;
        Assert.True(admin.Background.Failed);
        Assert.Equal("version 9.9 not changed: no such version", admin.Background.Result);
        Assert.Equal(["change_failed"], seen);
    }

    [Fact]
    public void BackgroundChangeChecksArgsAtOnce()
    {
        var admin = new ServerAdmin(new FakeSshRunner(), new FakeBackend());
        Assert.Throws<BackendException>(() => admin.Background.Start("set-version", ["1.21 4"]));
        Assert.Throws<BackendException>(() => admin.Background.Start("set-ram", ["4G"]));
        Assert.Null(admin.Background.Busy);
    }
}
