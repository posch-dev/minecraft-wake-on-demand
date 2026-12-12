namespace McWod.Core.Tests.Worlds.Admin;

public class PropsSharingTests
{
    [Fact]
    public async Task CallsAtTheSameTimeShareOneRead()
    {
        var gate = new TaskCompletionSource();
        var ssh = new GatedSsh(gate.Task) { Output = "level-name=w\n" };
        var admin = new McWod.Worlds.Admin.ServerAdmin(ssh, new FakeBackend(), null);

        var both = Task.WhenAll(admin.PropsAsync(), admin.PropsAsync());
        gate.SetResult();
        var (a, b) = (await both)[..2] is [var x, var y] ? (x, y) : default;
        await admin.PropsAsync();

        Assert.Equal("w", a["level-name"]);
        Assert.Equal("w", b["level-name"]);
        Assert.Equal(["props-get", "props-get"], ssh.Sent);
    }
}
