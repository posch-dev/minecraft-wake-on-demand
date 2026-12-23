using System.Diagnostics;

namespace McWod.Core.Tests.Power.Server;

// worlds: create, select, backup, restore, delete, download
public sealed partial class WrapperTests
{
    [Fact]
    public void WrapperAndWebTakeTheWorldNameRule()
    {
        var root = Path.GetDirectoryName(Path.GetDirectoryName(ScriptPath()))!;
        Assert.Contains($"world_re='{WorldName.Rule}'", File.ReadAllText(ScriptPath()), StringComparison.Ordinal);
        Assert.Contains($"/^{WorldName.Rule}$/", File.ReadAllText(Path.Combine(root, "web", "src", "lib", "worldName.ts")), StringComparison.Ordinal);
    }

    [Fact]
    public void WorldsMarksSelectedAndListsBackups()
    {
        World("a");
        World("b");
        File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=b\n");
        Directory.CreateDirectory(Path.Combine(dir, "world-backups"));
        File.WriteAllText(Path.Combine(dir, "world-backups", "a-20260101-120000.tar.gz"), "x");
        var lines = Run("worlds", "false").Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Matches(@"^world a \d+ \d+$", lines[0]);
        Assert.Matches(@"^world b \d+ \d+ \*$", lines[1]);
        Assert.StartsWith("backup a-20260101-120000.tar.gz ", lines[2], StringComparison.Ordinal);
    }

    [Fact]
    public void WorldsListsCreatedWorldNotStartedYet()
    {
        World("old");
        Directory.CreateDirectory(Path.Combine(Data, "junk"));
        Assert.Equal(0, Run("world-create fresh", "false").Code);
        var lines = Run("worlds", "false").Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(["world old " + lines[0].Split(' ')[2] + " " + lines[0].Split(' ')[3], "world fresh 0 0 * new"], lines);
    }

    [Fact]
    public void WorldCreateSetsNameAndSeed()
    {
        World("old");
        Assert.Equal(0, Run("world-create new -42", "false").Code);
        var props = File.ReadAllText(Path.Combine(Data, "server.properties"));
        Assert.Contains("level-name=new\n", props, StringComparison.Ordinal);
        Assert.Contains("level-seed=-42\n", props, StringComparison.Ordinal);
        Assert.Contains("exists", Run("world-create old", "false").Err, StringComparison.Ordinal);
        Assert.Contains("stop the server", Run("world-create other", "true").Err, StringComparison.Ordinal);
    }

    [Fact]
    public void StartNeedsAWorld()
    {
        var w = Env("MC_BACKEND=docker\n");
        Directory.CreateDirectory(Data);
        var (code, _, err) = Run("start", "false", w);
        Assert.Equal(1, code);
        Assert.Contains("no world yet", err, StringComparison.Ordinal);

        // a world made by world-create counts before its first start, a real one too
        Assert.Equal(0, Run("world-create fresh", "false", w).Code);
        Assert.Equal(0, Run("start", "false", w).Code);
        File.Delete(Path.Combine(Data, "server.properties"));
        World("old");
        Assert.Equal(0, Run("start", "false", w).Code);
    }

    [Theory]
    [InlineData("worlds/main", true)]
    [InlineData("My World", true)]
    [InlineData("worlds/gone", false)]
    [InlineData("../outside/main", false)]
    [InlineData("link/main", false)]
    public void StartTakesAnyWorldNameInsideTheDataDir(string level, bool starts)
    {
        var w = Env("MC_BACKEND=docker\n");
        Directory.CreateDirectory(Data);
        World("../outside/main");
        Directory.CreateSymbolicLink(Path.Combine(Data, "link"), Path.Combine(dir, "outside"));
        File.WriteAllText(Path.Combine(Data, "server.properties"), $"level-name={level}\n");
        if (starts)
        {
            World(level);
        }

        Assert.Equal(starts ? 0 : 1, Run("start", "false", w).Code);
        var list = Run("worlds", "false", w).Out;
        Assert.Equal(starts, list.StartsWith($"world {level} ", StringComparison.Ordinal) && list.EndsWith(" *\n", StringComparison.Ordinal));

        // it starts, but nothing here saves or deletes it
        Assert.Equal(2, Run("world-delete " + level, "false", w).Code);
        Assert.Equal(2, Run("world-backup " + level, "false", w).Code);
    }

    [Fact]
    public void FirstWorldCanBeMadeBeforeTheContainerEverRan()
    {
        // no container: inspect answers nothing, the mount comes from the compose file
        var data = Path.Combine(dir, "fresh", "data");
        extraEnv["FAKE_DATA"] = string.Empty;
        extraEnv["FAKE_CONFIG"] = $"services:\n  minecraft:\n    volumes:\n      - type: bind\n        source: {data}\n        target: /data\n";
        var w = Env("MC_BACKEND=compose\n");
        Assert.Equal(string.Empty, Run("worlds", "false", w).Out);
        Assert.Contains("no world yet", Run("start", "false", w).Err, StringComparison.Ordinal);
        Assert.Equal(0, Run("world-create first", "false", w).Code);
        Assert.Contains("level-name=first", File.ReadAllText(Path.Combine(data, "server.properties")), StringComparison.Ordinal);
        Assert.Equal("world first 0 0 * new", Run("worlds", "false", w).Out.Trim());
    }

    [Fact]
    public void WorldSelectWithComposeAlsoSetsEnv()
    {
        World("b");
        var w = Env("MC_BACKEND=compose\nMC_DATA_DIR=" + Data + "\nMC_LEVEL=a\n");
        Assert.Equal(0, Run("world-select b", "false", w).Code);
        Assert.Contains("MC_LEVEL=b", File.ReadAllText(Path.Combine(dir, ".env")), StringComparison.Ordinal);
        Assert.DoesNotContain("MC_LEVEL=a", File.ReadAllText(Path.Combine(dir, ".env")), StringComparison.Ordinal);
        Assert.Contains("level-name=b", File.ReadAllText(Path.Combine(Data, "server.properties")), StringComparison.Ordinal);
    }

    [Fact]
    public void WorldSelectNeedsAStoppedServer()
    {
        World("b");
        File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=a\n");
        Assert.Contains("stop the server", Run("world-select b", "true").Err, StringComparison.Ordinal);
        Assert.Contains("level-name=a", File.ReadAllText(Path.Combine(Data, "server.properties")), StringComparison.Ordinal);
    }

    [Fact]
    public void BackupRestoreDelete()
    {
        World("a");
        World("b");
        File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=b\n");
        var (code, file, _) = Run("world-backup a", "false");
        Assert.Equal(0, code);
        file = file.Trim();
        Assert.Matches(@"^a-\d{8}-\d{6}\.tar\.gz$", file);

        File.WriteAllText(Path.Combine(Data, "a", "level.dat"), "changed");
        Assert.Equal(0, Run("world-restore a " + file, "false").Code);
        Assert.Equal("a", File.ReadAllText(Path.Combine(Data, "a", "level.dat")));

        var before = Directory.GetFiles(Path.Combine(dir, "world-backups"), "a-*").Length;
        Assert.Contains("selected", Run("world-delete b", "false").Err, StringComparison.Ordinal);
        Assert.Contains("stop the server", Run("world-delete a", "true").Err, StringComparison.Ordinal);
        Assert.Equal(0, Run("world-delete a", "false").Code);
        Assert.False(Directory.Exists(Path.Combine(Data, "a")));
        Assert.Equal(before, Directory.GetFiles(Path.Combine(dir, "world-backups"), "a-*").Length);
    }

    [Fact]
    public void RenameMovesTheWorldWithAllThatBelongsToIt()
    {
        World("old");
        var w = Env("MC_BACKEND=compose\nMC_DATA_DIR=" + Data + "\n");
        Assert.Equal(0, Run("world-create a", "false", w).Code);
        World("a");
        World("a_nether");
        Directory.CreateDirectory(Path.Combine(Data, "mods"));
        ps = "running";
        Assert.Contains("stop the server", Run("world-rename a b", "true", w).Err, StringComparison.Ordinal);
        ps = string.Empty;

        Assert.Equal(0, Run("world-rename a b", "false", w).Code);
        Assert.True(File.Exists(Path.Combine(Data, "b", "level.dat")));
        Assert.True(Directory.Exists(Path.Combine(Data, "b_nether")));
        Assert.False(Directory.Exists(Path.Combine(Data, "a")));
        Assert.True(Directory.Exists(Path.Combine(Data, "mods")));
        Assert.Equal("b", File.ReadAllText(Path.Combine(Data, ".mcwod-worlds", ".owner")).Trim());
        Assert.Contains("level-name=b\n", File.ReadAllText(Path.Combine(Data, "server.properties")), StringComparison.Ordinal);
        Assert.Contains("MC_LEVEL=b\n", File.ReadAllText(Path.Combine(dir, ".env")), StringComparison.Ordinal);
        Assert.Equal(["+ b", "- a"], Made);

        // parked mods go along too
        Assert.Equal(0, Run("world-select old", "false", w).Code);
        Assert.Equal(0, Run("world-rename b c", "false", w).Code);
        Assert.True(Directory.Exists(Path.Combine(Data, ".mcwod-worlds", "c", "mods")));
        Assert.Contains("level-name=old\n", File.ReadAllText(Path.Combine(Data, "server.properties")), StringComparison.Ordinal);
        Assert.Equal(0, Run("start", "false", w).Code);
    }

    [Theory]
    [InlineData("b", "exists")]
    [InlineData("d", "exists")]
    [InlineData("mods", "server folder")]
    [InlineData("b_nether", "dimension")]
    [InlineData("../x", "bad world name")]
    public void RenameTakesNoUsedOrBadName(string name, string error)
    {
        World("a");
        World("b");
        World("d_nether");
        Assert.Contains(error, Run("world-rename a " + name, "false").Err, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(Data, "a", "level.dat")));
    }

    [Fact]
    public void RenameWorksBeforeTheFirstStart()
    {
        World("old");
        Assert.Equal(0, Run("world-create fresh", "false").Code);
        Assert.Equal(0, Run("world-rename fresh newer", "false").Code);
        Assert.Contains("world newer 0 0 * new", Run("worlds", "false").Out, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("world-backup")]
    [InlineData("world-delete")]
    public void WorldCommandsRefuseNonWorldDirs(string cmd)
    {
        World("a");
        foreach (var n in new[] { "plugins", "mods", "config" })
        {
            Directory.CreateDirectory(Path.Combine(Data, n));
            Assert.Contains("no world", Run(cmd + " " + n, "false").Err, StringComparison.Ordinal);
            Assert.True(Directory.Exists(Path.Combine(Data, n)));
        }
    }

    [Fact]
    public void SelectWritesTheSettingsOfTheWorldWithIt()
    {
        World("a");
        World("b");
        var props = Path.Combine(Data, "server.properties");
        File.WriteAllText(props, "#Minecraft server properties\nlevel-name=a\nmax-players=20\nmotd=a\\=b\nresource-pack=x\n");
        var w = Env("MC_BACKEND=compose\nMC_DATA_DIR=" + Data + "\n");

        Assert.Equal(0, Run("world-select b max-players=5 resource-pack= difficulty=hard", "false", w).Code);

        Assert.Equal("#Minecraft server properties\nlevel-name=b\nmax-players=5\nmotd=a\\=b\nresource-pack=\ndifficulty=hard\n", File.ReadAllText(props));
        Assert.Contains("MC_LEVEL=b\n", File.ReadAllText(Path.Combine(dir, ".env")), StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(dir, ".env.switch")));
    }

    [Fact]
    public void SelectSwitchesVersionAndTypeBackAndForth()
    {
        World("a");
        World("b");
        File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=a\n");
        var w = Env("MC_BACKEND=compose\nMC_DATA_DIR=" + Data + "\nMC_VERSION=1.21.4\nMC_TYPE=PAPER\n");
        var env = Path.Combine(dir, ".env");

        Assert.Equal(0, Run("world-select b mc-version=1.20.1 mc-type=FABRIC", "false", w).Code);
        Assert.Contains("MC_VERSION=1.20.1\nMC_TYPE=FABRIC\n", File.ReadAllText(env), StringComparison.Ordinal);
        Assert.Contains("MC_MODRINTH_PROJECTS=no-chat-reports?", File.ReadAllText(env), StringComparison.Ordinal);
        Assert.Equal(0, Run("world-select a mc-version=1.21.4 mc-type=PAPER", "false", w).Code);
        Assert.Contains("MC_VERSION=1.21.4\nMC_TYPE=PAPER\n", File.ReadAllText(env), StringComparison.Ordinal);
        Assert.Contains("MC_MODRINTH_PROJECTS=freedomchat?", File.ReadAllText(env), StringComparison.Ordinal);
        Assert.DoesNotContain("mc-", File.ReadAllText(Path.Combine(Data, "server.properties")), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("world-select b mc-version=1.2 3")]
    [InlineData("world-select b mc-type=SPIGOT")]
    public void BadVersionOrTypeStopsTheSwitch(string cmd)
    {
        World("b");
        var w = Env("MC_BACKEND=compose\nMC_DATA_DIR=" + Data + "\nMC_VERSION=1.21.4\n");
        Assert.NotEqual(0, Run(cmd, "false", w).Code);
        Assert.DoesNotContain("MC_LEVEL=b", File.ReadAllText(Path.Combine(dir, ".env")), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("world-select b max-players=5 difficulty=insane")]
    [InlineData("world-select b max-players=5 online")]
    [InlineData("world-select b rcon.password=x")]
    [InlineData("world-create c 42 max-players=0")]
    public void BadSettingStopsTheSwitch(string cmd)
    {
        World("a");
        World("b");
        File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=a\n");
        Assert.Equal(2, Run(cmd, "false").Code);
        Assert.Equal("level-name=a\n", File.ReadAllText(Path.Combine(Data, "server.properties")));
    }

    [Fact]
    public void CreateTakesSettingsWithAndWithoutASeed()
    {
        World("a");
        Assert.Equal(0, Run("world-create c 42 hardcore=true", "false").Code);
        var text = File.ReadAllText(Path.Combine(Data, "server.properties"));
        Assert.Contains("level-name=c\nlevel-seed=42\nhardcore=true\n", text, StringComparison.Ordinal);
        Assert.Equal(0, Run("world-create e hardcore=false", "false").Code);
        Assert.Contains("level-name=e\nlevel-seed=\nhardcore=false\n", File.ReadAllText(Path.Combine(Data, "server.properties")), StringComparison.Ordinal);
    }

    [Fact]
    public void SwitchThatStopsHalfWayDoesNotStart()
    {
        World("a");
        World("b");
        var props = Path.Combine(Data, "server.properties");
        File.WriteAllText(props, "level-name=a\n");
        var w = Env("MC_BACKEND=compose\nMC_LEVEL=a\nMC_DATA_DIR=" + Data + "\n");

        // properties can not be written: all as before
        Directory.CreateDirectory(props + ".lock");
        Assert.Equal(1, Run("world-select b max-players=5", "false", w).Code);
        Assert.Equal("level-name=a\n", File.ReadAllText(props));
        Assert.Equal(0, Run("start", "false", w).Code);
        Directory.Delete(props + ".lock");

        // properties are written, .env can not be
        Directory.CreateDirectory(Path.Combine(dir, ".env.lock"));
        Assert.Equal(1, Run("world-select b max-players=5", "false", w).Code);
        Assert.Contains("pick the world again", Run("start", "false", w).Err, StringComparison.Ordinal);

        Directory.Delete(Path.Combine(dir, ".env.lock"));
        Assert.Equal(0, Run("world-select a", "false", w).Code);
        Assert.Equal(0, Run("start", "false", w).Code);
    }

    [Fact]
    public void FullDiskDoesNotCutTheProperties()
    {
        World("a");
        World("b");
        var props = Path.Combine(Data, "server.properties");
        File.WriteAllText(props, "level-name=a\nwhite-list=true\n");
        File.WriteAllText(Path.Combine(dir, "awk"), "#!/bin/sh\nhead -c 5\nexit 1\n");
        File.SetUnixFileMode(Path.Combine(dir, "awk"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        Assert.Contains("cannot write", Run("world-select b", "false").Err, StringComparison.Ordinal);

        Assert.Equal("level-name=a\nwhite-list=true\n", File.ReadAllText(props));
        Assert.Equal(["server.properties", "server.properties.lock"], Directory.GetFiles(Data).Select(Path.GetFileName).Order());
    }

    [Fact]
    public void StartAndRestoreExcludeEachOther()
    {
        World("a");
        var file = Run("world-backup a", "false").Out.Trim();
        var path = Path.Combine(dir, "world-backups", ".restore.lock");

        // FileShare.None is flock(LOCK_EX)
        using (new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.Contains("a restore is running", Run("start", "false").Err, StringComparison.Ordinal);
            Assert.Contains("a restore or a start is running", Run("world-restore a " + file, "false").Err, StringComparison.Ordinal);
        }

        Assert.Equal(0, Run("world-restore a " + file, "false").Code);
        Assert.Equal(0, Run("start", "false").Code);
        Assert.Equal("start|minecraft", string.Join('|', File.ReadAllLines(Path.Combine(dir, "log"))));
    }

    [Fact]
    public void RestoreRefusesForeignPaths()
    {
        World("a");
        World("b");
        var bdir = Directory.CreateDirectory(Path.Combine(dir, "world-backups")).FullName;
        var tar = Process.Start("tar", ["czf", Path.Combine(bdir, "a-20260101-120000.tar.gz"), "-C", Data, "a", "b"]);
        tar.WaitForExit();
        var (code, _, err) = Run("world-restore a a-20260101-120000.tar.gz", "false");
        Assert.Equal(1, code);
        Assert.Contains("outside", err, StringComparison.Ordinal);
        Assert.Equal(2, Run("world-restore a b-20260101-120000.tar.gz", "false").Code);
    }

    [Fact]
    public void DownloadSendsOnlyListedArchivesAsTheyAre()
    {
        var script = Env("MC_BACKEND=compose\nMC_DATA_DIR=" + Data + "\n");
        Directory.CreateDirectory(Data);
        var auto = Directory.CreateDirectory(Path.Combine(dir, "backups")).FullName;
        var world = Directory.CreateDirectory(Path.Combine(dir, "world-backups")).FullName;
        File.WriteAllText(Path.Combine(auto, "server-20260101-120000.tar.gz"), "auto");
        File.WriteAllText(Path.Combine(world, "Notchland-20260101-120000.tar.gz"), "world");
        File.CreateSymbolicLink(Path.Combine(auto, "server-20260102-120000.tar.gz"), Path.Combine(dir, ".env"));

        Assert.Equal("auto", Run("backup-download auto server-20260101-120000.tar.gz", "false", script).Out);
        Assert.Equal("world", Run("backup-download world Notchland-20260101-120000.tar.gz", "false", script).Out);
        Assert.Equal("ut", Run("backup-download auto server-20260101-120000.tar.gz 1 2", "false", script).Out);
        Assert.Equal("o", Run("backup-download auto server-20260101-120000.tar.gz 3 2", "false", script).Out);
        Assert.Equal((0, string.Empty), (Run("backup-download auto server-20260101-120000.tar.gz 4 2", "false", script).Code, Run("backup-download auto server-20260101-120000.tar.gz 4 2", "false", script).Out));
        Assert.Equal(2, Run("backup-download auto server-20260101-120000.tar.gz -1 2", "false", script).Code);
        Assert.Contains("no backup", Run("backup-download auto server-20260102-120000.tar.gz", "false", script).Err, StringComparison.Ordinal);
        Assert.Equal(1, Run("backup-download world Dner-20260101-120000.tar.gz", "false", script).Code);
        Assert.Equal(2, Run("backup-download auto ../server-20260101-120000.tar.gz", "false", script).Code);
        Assert.Equal(2, Run("backup-download world Notchland-20260101-120000.tar.zst", "false", script).Code);
        Assert.Equal(2, Run("backup-download other server-20260101-120000.tar.gz", "false", script).Code);
        Assert.Equal(1, Run("backup-download auto server-20260101-120000.tar.gz", "false").Code);
    }

    [Fact]
    public void RestoreAutoNeedsTheWorldItselfNotOnlyItsDimension()
    {
        var script = Env("MC_BACKEND=compose\n");
        World("a");
        Directory.CreateDirectory(Path.Combine(Data, "a_nether"));
        var bk = Directory.CreateDirectory(Path.Combine(dir, "backups")).FullName;
        using var tar = Process.Start("tar", ["czf", Path.Combine(bk, "server-20260101-120000.tar.gz"), "-C", Data, "a_nether"])!;
        tar.WaitForExit();
        Assert.Contains("has no world a", Run("world-restore-auto a server-20260101-120000.tar.gz", "false", script).Err, StringComparison.Ordinal);
        Assert.Equal("a", File.ReadAllText(Path.Combine(Data, "a", "level.dat")));
    }

    [Theory]
    [InlineData("tar.gz", "czf", ".")]
    public void RestoreAutoTakesWorldAndDimensions(string ext, string flags, string members)
    {
        var script = Env("MC_BACKEND=compose\n");
        World("a");
        Directory.CreateDirectory(Path.Combine(Data, "a_nether"));
        File.WriteAllText(Path.Combine(Data, "a_nether", "x"), "n1");
        Directory.CreateDirectory(Path.Combine(Data, "plugins"));
        var bk = Directory.CreateDirectory(Path.Combine(dir, "backups")).FullName;
        var name = $"server-20260101-120000.{ext}";
        using (var tar = Process.Start("tar", [.. flags.Split(' '), Path.Combine(bk, name), "-C", Data, .. members.Split(' ')])!)
        {
            tar.WaitForExit();
            Assert.Equal(0, tar.ExitCode);
        }

        File.WriteAllText(Path.Combine(Data, "a", "level.dat"), "changed");
        File.WriteAllText(Path.Combine(Data, "a_nether", "x"), "changed");
        File.WriteAllText(Path.Combine(Data, "plugins", "keep"), "k");
        ps = "abc";
        Assert.Contains("stop the server", Run("world-restore-auto a " + name, "false", script).Err, StringComparison.Ordinal);
        ps = string.Empty;
        Assert.Equal(0, Run("world-restore-auto a " + name, "false", script).Code);
        Assert.Equal("a", File.ReadAllText(Path.Combine(Data, "a", "level.dat")));
        Assert.Equal("n1", File.ReadAllText(Path.Combine(Data, "a_nether", "x")));
        Assert.Equal("k", File.ReadAllText(Path.Combine(Data, "plugins", "keep")));
        Assert.Single(Directory.GetFiles(Path.Combine(dir, "world-backups"), "a-*"));
        Assert.Empty(Directory.GetFiles(Path.Combine(dir, "world-backups"), "a_nether-*"));
        Assert.Contains("no world", Run("world-restore-auto b " + name, "false", script).Err, StringComparison.Ordinal);
        Assert.Equal(2, Run("world-restore-auto a ../" + name, "false", script).Code);
        Assert.Equal(1, Run("world-restore-auto a other-20260101-120000.tar.gz", "false", script).Code);
        Assert.Equal(1, Run("world-restore-auto a " + name, "false").Code);
    }

    [Fact]
    public void WorldsFoldsBukkitDimensionsIntoTheWorld()
    {
        World("a");
        World("a_nether");
        World("lone_nether");
        File.WriteAllBytes(Path.Combine(Data, "a_nether", "big"), new byte[300 * 1024]);
        var lines = Run("worlds", "false").Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(2, lines.Length);
        Assert.Matches(@"^world a (\d{3,}) \d+$", lines[0]);
        Assert.StartsWith("world lone_nether ", lines[1], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void BackupRestoreDeleteCoverNetherAndEnd(bool bukkit)
    {
        World("a");
        var dims = bukkit
            ? new[] { "a_nether", "a_the_end" }
            : new[] { Path.Combine("a", "DIM-1"), Path.Combine("a", "DIM1") };
        foreach (var x in dims)
        {
            Directory.CreateDirectory(Path.Combine(Data, x));
            File.WriteAllText(Path.Combine(Data, x, "r"), "orig");
        }

        var file = Run("world-backup a", "false").Out.Trim();
        foreach (var x in dims)
        {
            File.WriteAllText(Path.Combine(Data, x, "r"), "changed");
        }

        Assert.Equal(0, Run("world-restore a " + file, "false").Code);
        foreach (var x in dims)
        {
            Assert.Equal("orig", File.ReadAllText(Path.Combine(Data, x, "r")));
        }

        File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=b\n");
        Assert.Equal(0, Run("world-delete a", "false").Code);
        foreach (var x in dims.Append("a"))
        {
            Assert.False(Directory.Exists(Path.Combine(Data, x)));
        }

        // the backup from before brings all three back
        Assert.Equal(0, Run("world-restore a " + file, "false").Code);
        Assert.Equal("orig", File.ReadAllText(Path.Combine(Data, dims[1], "r")));
    }

    [Fact]
    public void RestoreOfOldSingleFolderArchiveLeavesNetherAlone()
    {
        World("a");
        Directory.CreateDirectory(Path.Combine(Data, "a_nether"));
        File.WriteAllText(Path.Combine(Data, "a_nether", "r"), "keep");
        var bdir = Directory.CreateDirectory(Path.Combine(dir, "world-backups")).FullName;
        using (var tar = Process.Start("tar", ["czf", Path.Combine(bdir, "a-20260101-120000.tar.gz"), "-C", Data, "a"])!)
        {
            tar.WaitForExit();
        }

        Assert.Equal(0, Run("world-restore a a-20260101-120000.tar.gz", "false").Code);
        Assert.Equal("keep", File.ReadAllText(Path.Combine(Data, "a_nether", "r")));
    }

    [Fact]
    public void RestoreAutoSavesOneRestorableArchiveAndNamesTheBackup()
    {
        var script = Env("MC_BACKEND=compose\n");
        World("a");
        Directory.CreateDirectory(Path.Combine(Data, "a_the_end"));
        File.WriteAllText(Path.Combine(Data, "a_the_end", "r"), "e");
        var bk = Directory.CreateDirectory(Path.Combine(dir, "backups")).FullName;
        using (var tar = Process.Start("tar", ["czf", Path.Combine(bk, "server-20260101-120000.tar.gz"), "-C", Data, "a", "a_the_end"])!)
        {
            tar.WaitForExit();
        }

        var o = Run("world-restore-auto a server-20260101-120000.tar.gz", "false", script).Out;
        Assert.Contains("restored from server-20260101-120000.tar.gz", o, StringComparison.Ordinal);
        var pre = Directory.GetFiles(Path.Combine(dir, "world-backups"), "a-*");
        Assert.Single(pre);
        File.Delete(Path.Combine(Data, "a_the_end", "r"));
        Assert.Equal(0, Run("world-restore a " + Path.GetFileName(pre[0]), "false").Code);
        Assert.Equal("e", File.ReadAllText(Path.Combine(Data, "a_the_end", "r")));
    }

    [Fact]
    public void WorldCreateRefusesLeftoverDimensions()
    {
        World("old");
        Directory.CreateDirectory(Path.Combine(Data, "new_nether"));
        Assert.Contains("leftover new_nether", Run("world-create new", "false").Err, StringComparison.Ordinal);
    }
}
