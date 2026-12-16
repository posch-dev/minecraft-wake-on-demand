namespace McWod.Core.Tests.Power.Server;

// which worlds and images McWOD remembers as its own
public sealed partial class WrapperTests
{
    private string[] Made => File.Exists(Path.Combine(Data, ".mcwod-worlds", ".made")) ? [.. File.ReadAllLines(Path.Combine(Data, ".mcwod-worlds", ".made")).Select(l => l[..l.LastIndexOf(' ')])] : [];

    [Fact]
    public void OnlyCreatedWorldsAreRemembered()
    {
        World("old");
        Assert.Equal(0, Run("world-select old", "false").Code);
        Assert.Empty(Made);
        Assert.Equal(0, Run("world-create a", "false").Code);
        Assert.Equal(0, Run("world-create b", "false").Code);
        Assert.Equal(["+ a", "+ b"], Made);
    }

    [Fact]
    public void DeletedWorldStaysRememberedAndComesBackWithItsBackup()
    {
        World("old");
        Assert.Equal(0, Run("world-create a", "false").Code);
        World("a");
        Assert.Equal(0, Run("world-select old", "false").Code);
        var file = Run("world-backup a", "false").Out.Trim();
        Assert.Equal(0, Run("world-delete a", "false").Code);
        Assert.Equal(["- a"], Made);
        Assert.Equal(0, Run("world-restore a " + file, "false").Code);
        Assert.Equal(["+ a"], Made);
    }

    [Fact]
    public void DeletingAForeignWorldRemembersNothing()
    {
        World("old");
        World("b");
        Assert.Equal(0, Run("world-select old", "false").Code);
        Assert.Equal(0, Run("world-delete b", "false").Code);
        Assert.Empty(Made);
    }

    [Fact]
    public void StartRemembersOnlyImagesItPulls()
    {
        World("a");
        var own = Path.Combine(dir, ".mcwod-own");
        var w = Env("MC_BACKEND=compose\nMC_VERSION=1.21.4\n");
        Assert.Equal(0, Run("start", "false", w).Code);
        Assert.False(File.Exists(own));
        File.WriteAllText(own, "data\n");
        extraEnv["FAKE_LOCAL"] = "1";
        Assert.Equal(0, Run("start", "false", w).Code);
        Assert.Equal("data\n", File.ReadAllText(own));
        extraEnv.Remove("FAKE_LOCAL");
        Assert.Equal(0, Run("start", "false", w).Code);
        Assert.Equal(0, Run("start", "false", w).Code);
        Assert.Equal("data\nimage itzg/minecraft-server:2026.11.0-java21\n", File.ReadAllText(own));
    }
}
