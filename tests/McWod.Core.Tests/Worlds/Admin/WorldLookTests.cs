using McWod.Core.Config;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

/// <summary>own look values per world over the standard.</summary>
public sealed class WorldLookTests
{
    [Fact]
    public void OwnValuesWinAndOthersFollowTheStandard()
    {
        var store = new PendingGameplay(null);
        var worlds = new WorldLook(store);
        worlds.Set("Dner", "icon-source", "world");
        worlds.Set("Dner", "motd-asleep", "{\"text\":\"zzz\"}");
        var look = new LookConfig { IconSource = "custom" };

        Assert.Equal("world", look.With(k => worlds.Own("Dner", k)).IconSource);
        Assert.Equal("custom", look.With(k => worlds.Own("Notch", k)).IconSource);
        Assert.Equal("{\"text\":\"zzz\"}", new MotdConfig().With(k => worlds.Own("Dner", k)).Sleeping);
        Assert.Equal(MotdConfig.DefaultSleeping, new MotdConfig().With(k => worlds.Own("Notch", k)).Sleeping);
    }

    [Fact]
    public void DeletedWorldTakesItsIconFilesAlong()
    {
        var dir = Directory.CreateTempSubdirectory();
        var (mine, other) = (Path.Combine(dir.FullName, "look-icon-asleep-44.png"), Path.Combine(dir.FullName, "other.png"));
        File.WriteAllBytes(mine, [1]);
        File.WriteAllBytes(other, [1]);
        var store = new PendingGameplay(null);
        var worlds = new WorldLook(store);
        worlds.Set("Dner", "icon-asleep", mine);
        worlds.Set("Dner", "icon-waking", other);

        PlayerLists.Delete(store, "Dner");

        Assert.False(File.Exists(mine));
        Assert.True(File.Exists(other));
        dir.Delete(true);
    }

    [Fact]
    public void RenamedWorldKeepsAllThatIsSavedForIt()
    {
        var dir = Directory.CreateTempSubdirectory();
        var file = Path.Combine(dir.FullName, "look-icon-asleep-446e6572.png");
        File.WriteAllBytes(file, [1]);
        var store = new PendingGameplay(null);
        var worlds = new WorldLook(store);
        worlds.Set("Dner", "icon-asleep", file);
        store.Set(("own:Dner/hardcore", "true"), ("own:Dner2/hardcore", "false"), ("item:Dner/", "stone"), ("own:Notch/pvp", "false"));
        PlayerLists.See(store, "Dner");

        PlayerLists.Rename(store, "Dner", "Notch");

        var moved = Path.Combine(dir.FullName, "look-icon-asleep-4e6f746368.png");
        Assert.True(File.Exists(moved));
        Assert.Equal(moved, worlds.Own("Notch", "icon-asleep"));
        Assert.Equal(["item:Notch/", "known:world", "look:Notch/icon-asleep", "own:Dner2/hardcore", "own:Notch/hardcore"], store.All.Keys.Order(StringComparer.Ordinal));
        Assert.Equal("Notch", store.All["known:world"]);
        dir.Delete(true);
    }

    [Fact]
    public void DeletedWorldLosesItsLook()
    {
        var store = new PendingGameplay(null);
        var worlds = new WorldLook(store);
        worlds.Set("Dner", "icon-source", "world");

        store.RemoveWorld("Dner");

        Assert.Null(worlds.Own("Dner", "icon-source"));
    }
}
