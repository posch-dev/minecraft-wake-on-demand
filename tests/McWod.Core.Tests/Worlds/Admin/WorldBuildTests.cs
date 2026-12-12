using McWod.Core;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

// version and type belong to the world, worlds from before McWOD keep what the server had
public class WorldBuildTests
{
    private const string V = "1.21.9";

    [Fact]
    public async Task WorldsFromBeforeKeepTheServerValuesOnSwitch()
    {
        var server = new WorldServerFake("Gronkh", "Notch") { Props = { ["difficulty"] = "hard" } };
        var admin = server.Admin();

        await admin.Gameplay.SelectAsync(["Notch"], V);

        Assert.Equal("hard", server.Props["difficulty"]);
    }

    [Fact]
    public async Task EachWorldKeepsItsVersionAndTypeAcrossSwitches()
    {
        var server = new WorldServerFake("Gronkh", "Notch") { Props = { ["env.TYPE"] = "PAPER" } };
        var admin = server.Admin();
        Assert.Equal(("1.21.9", "PAPER"), (await admin.Gameplay.BuildsAsync(V))["Notch"]);

        await admin.Gameplay.SetBuildAsync("Notch", "version", "1.20.1", V);
        await admin.Gameplay.SetBuildAsync("Notch", "type", "FABRIC", V);
        Assert.Equal("1.21.9", server.Props["env.VERSION"]);

        await admin.Gameplay.SelectAsync(["Notch"], V);
        Assert.Equal(("1.20.1", "FABRIC"), (server.Props["env.VERSION"], server.Props["env.TYPE"]));

        await admin.Gameplay.SelectAsync(["Gronkh"], V);
        Assert.Equal(("1.21.9", "PAPER"), (server.Props["env.VERSION"], server.Props["env.TYPE"]));
    }

    [Fact]
    public async Task NewWorldStartsWithTheServersVersionAndBadValuesAreRefused()
    {
        var server = new WorldServerFake("Gronkh") { Props = { ["env.TYPE"] = "FABRIC" } };
        var admin = server.Admin();

        await admin.Gameplay.CreateAsync(["Dner"], V);
        await admin.Gameplay.SetBuildAsync("Gronkh", "version", "1.20.1", V);
        await admin.Gameplay.SelectAsync(["Gronkh"], V);
        Assert.Equal("1.20.1", server.Props["env.VERSION"]);
        await admin.Gameplay.SelectAsync(["Dner"], V);

        Assert.Equal(("1.21.9", "FABRIC"), (server.Props["env.VERSION"], server.Props["env.TYPE"]));
        await Assert.ThrowsAsync<BackendException>(() => admin.Gameplay.SetBuildAsync("Dner", "version", "1.2 3", V));
        await Assert.ThrowsAsync<BackendException>(() => admin.Gameplay.SetBuildAsync("Dner", "type", "SPIGOT", V));
    }
}
