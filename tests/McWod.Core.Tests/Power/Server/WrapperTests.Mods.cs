using System.Diagnostics;
using McWod.Core;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Power.Server;

// mods, plugins and config per world: parked beside the server dir on a switch
public sealed partial class WrapperTests
{
    [Fact]
    public void WorldSwitchParksModsAndBringsThemBack()
    {
        World("a");
        World("b");
        File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=a\n");
        Mods(Data, "a", string.Empty);
        Assert.Equal(0, Run("world-select b", "false").Code);
        Assert.False(Directory.Exists(Path.Combine(Data, "mods")));
        Assert.Equal("mods-a", File.ReadAllText(Parked("a", "mods")));
        Assert.Equal(0, Run("worlds", "false").Code);
        Assert.DoesNotContain(".mcwod-worlds", Run("worlds", "false").Out, StringComparison.Ordinal);

        Mods(Data, "b", string.Empty);
        Assert.Equal(0, Run("world-select a", "false").Code);
        Assert.Equal("config-a", File.ReadAllText(Active("config")));
        Assert.Equal("plugins-b", File.ReadAllText(Parked("b", "plugins")));
    }

    [Fact]
    public void WorldSwitchAbortedAfterAnyMoveFinishesOnRetry()
    {
        for (var k = 0; k < 10; k++)
        {
            if (Directory.Exists(Data))
            {
                Directory.Delete(Data, true);
            }

            Directory.CreateDirectory(Data);
            World("a");
            World("b");
            File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=a\n");
            Mods(Data, "a", string.Empty);
            Directory.CreateDirectory(Path.Combine(Data, ".mcwod-worlds", "b"));
            Mods(Path.Combine(Data, ".mcwod-worlds", "b"), "b", string.Empty);
            var mv = Path.Combine(dir, "mv");
            File.WriteAllText(mv, "#!/bin/sh\ncase \"$*\" in *.mcwod-worlds*) n=$(cat \"$FAKE_MVN\" 2>/dev/null || echo 99); [ \"$n\" -gt 0 ] || exit 1; echo $((n-1)) > \"$FAKE_MVN\";; esac\nexec /bin/mv \"$@\"\n");
            File.SetUnixFileMode(mv, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
            File.WriteAllText(Path.Combine(dir, "mvn"), k.ToString(System.Globalization.CultureInfo.InvariantCulture));
            extraEnv["FAKE_MVN"] = Path.Combine(dir, "mvn");
            Assert.True(Run("world-select b", "false").Code == 0 || k < 9);
            File.Delete(mv);
            Assert.Equal(0, Run("world-select b", "false").Code);
            foreach (var x in new[] { "mods", "plugins", "config" })
            {
                Assert.Equal(x + "-b", File.ReadAllText(Active(x)));
                Assert.Equal(x + "-a", File.ReadAllText(Parked("a", x)));
            }
        }
    }

    [Fact]
    public void WorldSwitchRefusesToOverwriteParkedDirs()
    {
        World("a");
        World("b");
        File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=a\n");
        Mods(Data, "a", string.Empty);
        Mods(Path.Combine(Data, ".mcwod-worlds", "a"), "old", string.Empty);
        var r = Run("world-select b", "false");
        Assert.NotEqual(0, r.Code);
        Assert.Equal("mods-a", File.ReadAllText(Active("mods")));
        Assert.Equal("mods-old", File.ReadAllText(Parked("a", "mods")));
    }

    [Fact]
    public void BackupRestoreDeleteTakeModsOfActiveAndParkedWorld()
    {
        World("a");
        World("b");
        File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=a\n");
        Mods(Data, "a", string.Empty);
        Assert.Equal(0, Run("world-select b", "false").Code);
        Mods(Data, "b", string.Empty);

        var fa = Run("world-backup a", "false").Out.Trim();
        var fb = Run("world-backup b", "false").Out.Trim();
        Assert.Contains("mods", Tar(Path.Combine(dir, "world-backups", fa)), StringComparison.Ordinal);
        Assert.Contains("config", Tar(Path.Combine(dir, "world-backups", fb)), StringComparison.Ordinal);

        File.WriteAllText(Parked("a", "mods"), "changed");
        File.WriteAllText(Active("mods"), "changed");
        Assert.Equal(0, Run("world-restore a " + fa, "false").Code);
        Assert.Equal("mods-a", File.ReadAllText(Parked("a", "mods")));
        Assert.Equal(0, Run("world-restore b " + fb, "false").Code);
        Assert.Equal("mods-b", File.ReadAllText(Active("mods")));

        Assert.Equal(0, Run("world-delete a", "false").Code);
        Assert.False(Directory.Exists(Path.Combine(Data, ".mcwod-worlds", "a")));
        Assert.Equal("mods-b", File.ReadAllText(Active("mods")));
    }

    [Fact]
    public void RestoreOfOldArchiveKeepsMods()
    {
        World("a");
        File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=a\n");
        var f = Run("world-backup a", "false").Out.Trim();
        Mods(Data, "a", string.Empty);
        Assert.Equal(0, Run("world-restore a " + f, "false").Code);
        Assert.Equal("mods-a", File.ReadAllText(Active("mods")));
    }

    [Fact]
    public void RestoreOfDeletedWorldFromNewArchiveBringsModsBack()
    {
        World("a");
        World("b");
        File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=a\n");
        Mods(Data, "a", string.Empty);
        var f = Run("world-backup a", "false").Out.Trim();
        Assert.Equal(0, Run("world-select b", "false").Code);
        Assert.Equal(0, Run("world-delete a", "false").Code);
        Assert.Equal(0, Run("world-restore a " + f, "false").Code);
        Assert.Equal("a", File.ReadAllText(Path.Combine(Data, "a", "level.dat")));
        Assert.Equal("mods-a", File.ReadAllText(Parked("a", "mods")));
    }

    [Fact]
    public void RestoreWithWorldGoneButParkedModsKeepsThemInABackup()
    {
        World("a");
        World("b");
        File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=a\n");
        Mods(Data, "a", string.Empty);
        var f = Run("world-backup a", "false").Out.Trim();
        Assert.Equal(0, Run("world-select b", "false").Code);
        Directory.Delete(Path.Combine(Data, "a"), true);
        File.WriteAllText(Parked("a", "mods"), "newer");
        Assert.Equal(0, Run("world-restore a " + f, "false").Code);
        Assert.Equal("mods-a", File.ReadAllText(Parked("a", "mods")));
        var saved = Directory.GetFiles(Path.Combine(dir, "world-backups"), "a-*").Select(Tar).Count(x => x.Contains("mods/f", StringComparison.Ordinal));
        Assert.Equal(2, saved);
    }

    [Theory]
    [InlineData("mods")]
    [InlineData("plugins")]
    [InlineData("config")]
    public void WorldCreateRefusesNamesOfTheServerFolders(string name)
    {
        World("old");
        Assert.Contains("server folder", Run("world-create " + name, "false").Err, StringComparison.Ordinal);
        Assert.Throws<BackendException>(() => McWod.Worlds.Admin.AdminShell.Check("world-create", [name]));
    }

    [Fact]
    public void WorldCreateRefusesParkedLeftovers()
    {
        World("old");
        Mods(Path.Combine(Data, ".mcwod-worlds", "new"), "x", string.Empty);
        Assert.Contains("leftover", Run("world-create new", "false").Err, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(Data, "server.properties")));
    }

    [Fact]
    public void ClashInSwitchChangesNothingAndLeavesNoMark()
    {
        World("a");
        World("b");
        File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=a\n");
        Mods(Data, "a", string.Empty);
        Mods(Path.Combine(Data, ".mcwod-worlds", "a"), "old", string.Empty);
        var w = Env("MC_BACKEND=compose\nMC_DATA_DIR=" + Data + "\nMC_LEVEL=a\n");
        Assert.NotEqual(0, Run("world-select b", "false", w).Code);
        Assert.Contains("level-name=a", File.ReadAllText(Path.Combine(Data, "server.properties")), StringComparison.Ordinal);
        Assert.Contains("MC_LEVEL=a", File.ReadAllText(Path.Combine(dir, ".env")), StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(dir, ".env.switch")));
        Assert.False(File.Exists(Path.Combine(Data, ".switch.mcwod")));
    }

    private static void Mods(string root, string world, string text)
    {
        foreach (var x in new[] { "mods", "plugins", "config" })
        {
            Directory.CreateDirectory(Path.Combine(root, x));
            File.WriteAllText(Path.Combine(root, x, "f"), x + "-" + world + text);
        }
    }

    private static string Tar(string path)
    {
        var p = Process.Start(new ProcessStartInfo("tar", ["tzf", path]) { RedirectStandardOutput = true })!;
        var o = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return o;
    }

    private string Parked(string world, string x) => Path.Combine(Data, ".mcwod-worlds", world, x, "f");

    private string Active(string x) => Path.Combine(Data, x, "f");
}
