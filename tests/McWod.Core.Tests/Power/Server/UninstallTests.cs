using System.Diagnostics;
using System.Runtime.Versioning;
using McWod.Remote.Ssh;

namespace McWod.Core.Tests.Power.Server;

// uninstall-plan and uninstall, in a temp home with a fake docker that keeps its state in files
[UnsupportedOSPlatform("windows")]
public sealed class UninstallTests : IDisposable
{
    private const string Fake = """
        #!/bin/sh
        s=$FAKE_STATE
        echo "$*" >>"$s/log"
        case "$*" in
        "ps -q") [ ! -e "$s/nodaemon" ] ;;
        *" ps --status running -q "*) [ ! -e "$s/up" ] || echo id1 ;;
        *" ps -aq"*) [ ! -e "$s/container" ] || echo id1 ;;
        *" config --services") printf 'minecraft\nbackup\n' ;;
        *" config --images") printf 'itzg/minecraft-server:t\nitzg/mc-backup:t\n' ;;
        *" config") printf 'name: mcwod\nservices:\n  minecraft:\n    volumes:\n      - type: bind\n        source: %s\n        target: /data\n' "$FAKE_DATA" ;;
        compose*" stop "*) [ ! -e "$s/nostop" ] || exit 1; rm -f "$s/up" ;;
        compose*" down") [ ! -e "$s/nodown" ] || { echo boom >&2; exit 1; }; rm -f "$s/container" ;;
        "inspect -f {{range"*) [ ! -e "$s/container" ] || echo "$FAKE_DATA" ;;
        "inspect -f {{.State.Status}} minecraft-backup-now") [ -e "$s/backup" ] && cat "$s/backup" ;;
        "inspect -f {{.Name}} minecraft-backup-now") [ -e "$s/backup" ] && echo /minecraft-backup-now ;;
        "inspect -f {{.Name}} id1") echo /minecraft ;;
        "inspect -f {{.Config.Image}} id1") echo itzg/minecraft-server:t ;;
        "rm -f minecraft-backup-now") rm -f "$s/backup" ;;
        "network ls "*) echo mcwod_default ;;
        "image inspect "*) grep -qx "$3" "$s/images" ;;
        "image rm "*) sed -i "\,^$3\$,d" "$s/images" ;;
        "run --rm "*) [ -e "$s/asroot" ] || exit 1; chmod -R u+w "$FAKE_DATA"; for a; do :; done; rm -rf "$FAKE_DATA/../$(basename "$a")" "$FAKE_DATA/$(basename "$a")" ;;
        esac
        """;

    private readonly string _root = Directory.CreateTempSubdirectory("mcwod-uninstall").FullName;
    private readonly string _home;
    private readonly string _dir;
    private readonly string _data;
    private readonly string _state;
    private readonly string _auth;

    public UninstallTests()
    {
        _home = Directory.CreateDirectory(Path.Combine(_root, "home")).FullName;
        _dir = Path.Combine(_home, "mcwod");
        _data = Path.Combine(_dir, "data");
        _state = Directory.CreateDirectory(Path.Combine(_root, "state")).FullName;
        _auth = Path.Combine(_home, ".ssh", "authorized_keys");
        var bin = Directory.CreateDirectory(Path.Combine(_root, "bin")).FullName;
        File.WriteAllText(Path.Combine(bin, "docker"), Fake);
        File.SetUnixFileMode(Path.Combine(bin, "docker"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        State("images", "itzg/minecraft-server:t\nitzg/mc-backup:t\nitzg/minecraft-server:old\npostgres:17\n");
    }

    private string Worlds => Path.Combine(_dir, "world-backups");

    private string Auto => Path.Combine(_dir, "backups");

    public void Dispose()
    {
        Sh("chmod -R u+rwx \"$1\"", _root);
        Directory.Delete(_root, true);
    }

    [Fact]
    public void OnlyTheNewestBackupOfEachWorldIsLeft()
    {
        Setup();
        Create("a");
        Create("b");
        State("container", string.Empty);
        State("up", string.Empty);
        State("backup", "exited");
        File.AppendAllText(Path.Combine(_dir, ".mcwod-own"), "image itzg/minecraft-server:old\n");
        var older = Pack(Auto, "server-20300101-000000.tar.gz", 1000, "a", "b");
        var newer = Pack(Auto, "server-20300102-000000.tar.gz", 2000, "a", "b");
        var b = Pack(Worlds, "b-20300103-000000.tar.gz", 3000, "b");

        var plan = Run("uninstall-plan");
        Assert.Equal(0, plan.Code);
        Assert.Equal(
            [
                "delete container minecraft", "delete container minecraft-backup-now", "delete network mcwod_default",
                "delete image itzg/mc-backup:t", "delete image itzg/minecraft-server:old", "delete image itzg/minecraft-server:t",
                "delete world a", "make backup a " + Worlds, "delete world b", "make backup b " + Worlds,
                "delete backup " + b, "delete backup " + newer, "delete backup " + older, "delete folder " + _data, "keep server files " + Worlds + "/server-files.tgz", "delete file " + _dir + "/.env", "delete file " + _dir + "/docker-compose.yml",
                "delete key " + _auth, "delete file " + _dir + "/mcwod-wrapper.sh",
            ],
            plan.Out.Split('\n', StringSplitOptions.RemoveEmptyEntries));
        Assert.True(File.Exists(older));
        Assert.True(File.Exists(Path.Combine(_state, "up")));

        var (code, o, err) = Run("uninstall");
        Assert.True(code == 0, o + err);
        Assert.EndsWith("uninstalled\n", o, StringComparison.Ordinal);
        Assert.Collection(Files(), f => Assert.StartsWith(Worlds + "/a-2", f, StringComparison.Ordinal), f => Assert.StartsWith(Worlds + "/b-2", f, StringComparison.Ordinal));
        Assert.DoesNotContain(b, Files());
        Assert.Equal("postgres:17\n", File.ReadAllText(Path.Combine(_state, "images")));
        Assert.False(File.Exists(Path.Combine(_state, "container")));
        Assert.False(File.Exists(Path.Combine(_state, "backup")));
        Assert.Equal("ssh-ed25519 AAAAother me@pc\n", File.ReadAllText(_auth));
    }

    [Fact]
    public void PlanChangesNothing()
    {
        Setup();
        Assert.Equal(0, Run("uninstall-plan").Code);
        Assert.False(Directory.Exists(_data));
        Create("a");
        var before = Files();
        Assert.Contains("make backup a " + Worlds, Run("uninstall-plan").Out, StringComparison.Ordinal);
        Assert.Equal(before, Files());
    }

    [Fact]
    public void EveryWorldIsSavedAgainWithAllOfIt()
    {
        Setup();
        Create("a");
        Write("mods/a.jar", "old");
        Ok(Run("world-backup a"));
        Write("mods/new.jar", "new");
        Write("config/a.toml", "new");
        Create("b");
        Write("plugins/b.jar", "b");
        Ok(Run("world-create never"));
        Write("mods/never.jar", "never");

        // the newest of all, but like the automatic ones without jars
        Pack(Auto, "server-20300101-000000.tar.gz", 1000, "a", "b");
        var plan = Run("uninstall-plan").Out;
        Assert.Contains("delete world never\nmake backup never " + Worlds + "\n", plan, StringComparison.Ordinal);
        Ok(Run("uninstall"));
        Assert.Equal(3, Files().Length);
        Assert.Equal("oldnewnewa", Sh("tar xzOf \"$1\" mods/a.jar; tar xzOf \"$1\" mods/new.jar; tar xzOf \"$1\" config/a.toml; tar xzOf \"$1\" a/level.dat", Files()[0]));
        Assert.Equal("bb", Sh("tar xzOf \"$1\" plugins/b.jar; tar xzOf \"$1\" b/level.dat", Files()[1]));
        Assert.Equal("never", Sh("tar xzOf \"$1\" mods/never.jar", Files()[2]));
    }

    [Fact]
    public void ModsOfAHalfSwitchAreSavedToo()
    {
        Setup();
        Create("a");
        Write("mods/a.jar", "active");
        Write(".mcwod-worlds/a/plugins/a.jar", "parked");
        Ok(Run("uninstall"));
        Assert.Equal("activeparked", Sh("tar xzOf \"$1\" mods/a.jar; tar xzOf \"$1\" plugins/a.jar", Assert.Single(Files())));
    }

    [Fact]
    public void SameModsDirTwiceStopsIt()
    {
        Setup();
        Create("a");
        Write("mods/a.jar", "active");
        Write(".mcwod-worlds/a/mods/a.jar", "parked");
        Assert.Contains("there twice", Run("uninstall-plan").Err, StringComparison.Ordinal);
        Assert.Contains("there twice", Run("uninstall").Err, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(_data, "mods", "a.jar")));
    }

    [Fact]
    public void TooLittleSpaceStopsBeforeAnythingIsDeleted()
    {
        Setup();
        Create("a");
        State("container", string.Empty);
        State("up", string.Empty);
        var df = Path.Combine(_root, "bin", "df");
        File.WriteAllText(df, "#!/bin/sh\nprintf 'h\\nd 9 9 4 9%% /\\n'\n");
        File.SetUnixFileMode(df, UnixFileMode.UserRead | UnixFileMode.UserExecute);
        Assert.Contains("not enough space", Run("uninstall-plan").Err, StringComparison.Ordinal);
        var (code, _, err) = Run("uninstall");
        Assert.Equal(1, code);
        Assert.Contains("not enough space", err, StringComparison.Ordinal);
        Assert.EndsWith("nothing deleted\n", err, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(_data, "a", "level.dat")));
        Assert.True(File.Exists(Path.Combine(_state, "up")));
        Assert.DoesNotContain(Files(), f => f.EndsWith(".tar.gz", StringComparison.Ordinal));
    }

    [Fact]
    public void WorldWithAnOldBackupGetsANewOne()
    {
        Setup();
        Create("a");
        Create("b");
        var old = Pack(Auto, "server-20300101-000000.tar.gz", 1000, "a");
        File.WriteAllText(Path.Combine(_data, "a", "region.mca"), "played on");

        // like out of a restore: old file time, but put there after the backup
        Touch(Path.Combine(_data, "a", "region.mca"), -5000);
        Touch(old, -50);
        var made = Path.Combine(_data, ".mcwod-worlds", ".made");
        File.WriteAllText(made, string.Join('\n', File.ReadAllLines(made).Select(l => l[..l.LastIndexOf(' ')] + " 1")) + "\n");

        Ok(Run("uninstall"));
        var left = Files();
        Assert.Equal(2, left.Length);
        Assert.StartsWith(Worlds + "/a-", left[0], StringComparison.Ordinal);
        Assert.StartsWith(Worlds + "/b-", left[1], StringComparison.Ordinal);
        Assert.Contains("a/region.mca", Sh("tar tzf \"$1\"", left[0]), StringComparison.Ordinal);
    }

    [Fact]
    public void UnreadableBackupDoesNotCount()
    {
        Setup();
        Create("a");
        var broken = Path.Combine(Directory.CreateDirectory(Worlds).FullName, "a-20300101-000000.tar.gz");
        File.WriteAllText(broken, "x");
        Touch(broken, 5000);
        var r = Run("uninstall");
        Ok(r);
        Assert.Contains("stay backup " + broken, r.Out, StringComparison.Ordinal);
        Assert.Equal(2, Files().Length);
    }

    [Fact]
    public void ForeignWorldStaysWithItsBackupsAndSharedArchives()
    {
        Setup();
        Create("a");
        World("mine");
        var shared = Pack(Auto, "server-20300101-000000.tar.gz", 1000, "a", "mine");
        var theirs = Pack(Worlds, "mine-20300101-000000.tar.gz", 1000, "mine");
        var keep = Pack(Worlds, "a-20300102-000000.tar.gz", 2000, "a");
        var gone = Pack(Worlds, "a-20300101-000000.tar.gz", 1000, "a");
        var plan = Run("uninstall-plan").Out;
        Assert.Contains("stay world mine\nstay folder " + _data + "\n", plan, StringComparison.Ordinal);
        Assert.Contains("stay backup " + shared, plan, StringComparison.Ordinal);

        Ok(Run("uninstall"));
        Assert.Equal("mine", File.ReadAllText(Path.Combine(_data, "mine", "level.dat")));
        Assert.False(Directory.Exists(Path.Combine(_data, "a")));
        Assert.False(File.Exists(gone));
        Assert.False(File.Exists(keep));
        Assert.All([shared, theirs], f => Assert.True(File.Exists(f), f));
    }

    [Fact]
    public void ArchivesThatAreNotMcWodsStay()
    {
        Setup();
        Create("a");
        string[] foreign =
        [
            Pack(Worlds, "a-20200101-000000.tar.gz", -100000, "a"),

            // copied here: new file time, the name tells
            Pack(Worlds, "a-20200102-000000.tar.gz", 1000, "a"),
            Pack(Worlds, "from-old-pc.tar.gz", 2000, "a"),
            Pack(Auto, "server-20300101-000000.tar.gz", 2000, "a", "worlds/main"),
            Pack(Auto, "server-20300102-000000.tar.gz", 2000, "a", "My World"),
        ];
        var own = Pack(Worlds, "a-20300101-000000.tar.gz", 1000, "a");
        Ok(Run("uninstall"));
        Assert.All(foreign, f => Assert.True(File.Exists(f), f));
        Assert.False(File.Exists(own));
        Assert.Equal(foreign.Length + 1, Files().Length);
    }

    [Fact]
    public void DeletedWorldKeepsItsNewestBackup()
    {
        Setup();
        Create("a");
        Create("b");
        Assert.Equal(0, Run("world-delete a").Code);
        Pack(Worlds, "a-20300101-000000.tar.gz", 1000, "a");
        var a = Pack(Worlds, "a-20300102-000000.tar.gz", 2000, "a");
        Pack(Auto, "server-20300103-000000.tar.gz", 3000, "a");

        // without jars, so the full one stays beside it
        var auto = Pack(Auto, "server-20300104-000000.tar.gz", 4000, "a");
        var copied = Pack(Worlds, "from-old-pc.tar.gz", 9000, "a");
        Assert.Contains("keep backup a " + a + "\nkeep backup a " + auto + "\n", Run("uninstall-plan").Out, StringComparison.Ordinal);
        Ok(Run("uninstall"));
        Assert.Equal([auto, a, copied], Files().Where(f => !f.Contains("/b-", StringComparison.Ordinal)));
        Assert.Single(Files(), f => f.Contains("/b-", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ForeignOrChangedComposeFileStaysWithAllOfIt(bool changed)
    {
        Directory.CreateDirectory(_dir);
        if (!changed)
        {
            File.WriteAllText(Path.Combine(_dir, "docker-compose.yml"), "theirs\n");
            File.WriteAllText(Path.Combine(_dir, ".env"), "MC_TYPE=FABRIC\n");
        }

        Setup();
        if (changed)
        {
            File.WriteAllText(Path.Combine(_dir, "docker-compose.yml"), "changed\n");
        }

        World("mine");
        State("container", string.Empty);
        State("up", string.Empty);
        Ok(Run("uninstall"));
        Assert.Equal(["container", "images", "log", "up"], [.. Directory.GetFiles(_state).Select(f => Path.GetFileName(f)!).Order(StringComparer.Ordinal)]);
        Assert.DoesNotContain("postgres", Sh("grep -e ' rm ' -e down -e stop \"$1/log\" || true", _state), StringComparison.Ordinal);
        Assert.Equal(string.Empty, Sh("grep -e '^image rm' -e ' down' -e ' stop ' \"$1/log\" || true", _state));
        Assert.True(File.Exists(Path.Combine(_data, "mine", "level.dat")));
        Assert.True(File.Exists(Path.Combine(_dir, ".env")));
        Assert.True(File.Exists(Path.Combine(_dir, "docker-compose.yml")));
        Assert.False(File.Exists(Path.Combine(_dir, "mcwod-wrapper.sh")));
    }

    [Fact]
    public void EnvFileFromBeforeTheSetupStays()
    {
        Directory.CreateDirectory(_dir);
        var env = Path.Combine(_dir, ".env");
        File.WriteAllText(env, "MY_SECRET=abc\n");
        Setup();
        Setup();
        Assert.Contains("stay file " + env + "\ndelete file " + _dir + "/docker-compose.yml\n", Run("uninstall-plan").Out, StringComparison.Ordinal);
        Ok(Run("uninstall"));
        Assert.Equal([env], Files());
        Assert.StartsWith("MY_SECRET=abc\n", File.ReadAllText(env), StringComparison.Ordinal);
    }

    [Fact]
    public void DataDirFromBeforeTheSetupStays()
    {
        Directory.CreateDirectory(_data);
        File.WriteAllText(Path.Combine(_data, "notes.txt"), "x");
        Setup();
        Create("a");
        Directory.CreateDirectory(Path.Combine(_data, "plugins"));
        Ok(Run("uninstall"));
        Assert.True(File.Exists(Path.Combine(_data, "notes.txt")));
        Assert.False(Directory.Exists(Path.Combine(_data, "a")));
        Assert.False(Directory.Exists(Path.Combine(_data, "plugins")));
    }

    [Theory]
    [InlineData("nostop", "", "cannot stop")]
    [InlineData("nodaemon", "", "docker does not answer")]
    [InlineData("backup", "running", "a backup is running")]
    public void StopsBeforeAnythingIsDeleted(string state, string content, string message)
    {
        Setup();
        Create("a");
        Pack(Worlds, "a-20300101-000000.tar.gz", 1000, "a");
        Pack(Worlds, "a-20300102-000000.tar.gz", 2000, "a");
        State("container", string.Empty);
        State("up", string.Empty);
        State(state, content);
        var before = Files();
        var (code, _, err) = Run("uninstall");
        Assert.Equal(1, code);
        Assert.Contains(message, err, StringComparison.Ordinal);
        Assert.Equal(before, Files().Where(f => !f.EndsWith(".restore.lock", StringComparison.Ordinal)));
        Assert.True(File.Exists(Path.Combine(_state, "container")));
        Assert.False(File.Exists(Path.Combine(_dir, ".uninstall")));
    }

    [Fact]
    public void FailedBackupStopsBeforeAnythingIsDeleted()
    {
        Setup();
        Create("a");
        Create("b");
        Directory.CreateDirectory(Worlds);
        File.WriteAllText(Path.Combine(_root, "bin", "tar"), "#!/bin/sh\ncase $1 in czf) exit 1 ;; esac\nexec /usr/bin/tar \"$@\"\n");
        File.SetUnixFileMode(Path.Combine(_root, "bin", "tar"), UnixFileMode.UserRead | UnixFileMode.UserExecute);
        var (code, _, err) = Run("uninstall");
        Assert.Equal(1, code);
        Assert.Contains("no backup of a possible", err, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(_data, "a", "level.dat")));
        Assert.True(File.Exists(Path.Combine(_data, "b", "level.dat")));
        Assert.True(File.Exists(Path.Combine(_dir, ".env")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SecondCallFinishesAfterAFailure(bool newSetup)
    {
        Setup();
        Create("a");
        State("container", string.Empty);
        State("nodown", string.Empty);
        Assert.Contains("boom", Run("uninstall").Err, StringComparison.Ordinal);
        var kept = Files().Single(f => f.EndsWith(".tar.gz", StringComparison.Ordinal));
        Assert.Contains("uninstall has begun", Run("start").Err, StringComparison.Ordinal);
        Assert.Contains("uninstall has begun", Run("world-create c").Err, StringComparison.Ordinal);

        // half of the world is gone as well
        File.Delete(Path.Combine(_data, "a", "level.dat"));
        File.Delete(Path.Combine(_state, "nodown"));
        Assert.Contains("keep backup a " + kept + "\n", Run("uninstall-plan").Out, StringComparison.Ordinal);
        if (newSetup)
        {
            Setup();
            Ok(Run("uninstall"));
            Assert.Contains(kept, Files());
            return;
        }

        var r = Run("uninstall");
        Ok(r);
        Assert.Contains("keep backup a " + kept + "\n", r.Out, StringComparison.Ordinal);
        Assert.Equal([kept], Files());
    }

    [Fact]
    public void SecondCallSavesAWorldThatWentOnOnceMore()
    {
        Setup();
        Create("a");
        State("container", string.Empty);
        State("nodown", string.Empty);
        Assert.Contains("boom", Run("uninstall").Err, StringComparison.Ordinal);
        Thread.Sleep(1100);
        Write("a/region.mca", "played on");
        File.Delete(Path.Combine(_state, "nodown"));
        Ok(Run("uninstall"));
        Assert.Equal(2, Files().Length);
        Assert.Equal("played on", Sh("tar xzOf \"$1\" a/region.mca", Files()[1]));
    }

    [Fact]
    public void SecondCallStopsWhenTheGoodBackupIsGone()
    {
        Setup();
        Create("a");
        State("container", string.Empty);
        State("nodown", string.Empty);
        Assert.Contains("boom", Run("uninstall").Err, StringComparison.Ordinal);
        File.Delete(Files().Single(f => f.EndsWith(".tar.gz", StringComparison.Ordinal)));
        File.Delete(Path.Combine(_state, "nodown"));
        Assert.Contains("gone or broken", Run("uninstall").Err, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(_data, "a", "level.dat")));
    }

    [Fact]
    public void SecondCallFinishesWhenOnlyTheFilesAreLeft()
    {
        Setup();
        File.Delete(Path.Combine(_dir, ".env"));
        File.WriteAllText(Path.Combine(_dir, ".uninstall"), "done\n");
        State("nodaemon", string.Empty);
        Ok(Run("uninstall"));
        Assert.False(Directory.Exists(_dir));
        Assert.Equal("ssh-ed25519 AAAAother me@pc\n", File.ReadAllText(_auth));
    }

    [Fact]
    public void RunsOnWhenTheConnectionIsGone()
    {
        Setup();
        Create("a");

        // nobody reads: every write fails, and a hangup comes on top
        Sh("cd / && { SSH_ORIGINAL_COMMAND=uninstall sh \"$1\" & p=$!; sleep 0.3; kill -HUP $p 2>/dev/null; wait $p; } 2>&1 | true; while [ -e \"$1\" ] && [ $((n = n + 1)) -lt 100 ]; do sleep 0.1; done", Path.Combine(_dir, "mcwod-wrapper.sh"));
        Assert.Single(Files());
        Assert.False(Directory.Exists(_data));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void FilesOfTheContainerUser(bool dockerHelps)
    {
        if (Environment.UserName == "root")
        {
            return;
        }

        Setup();
        Create("a");
        Sh("chmod 555 \"$1\"", Path.Combine(_data, "a"));
        if (dockerHelps)
        {
            State("asroot", string.Empty);
            Ok(Run("uninstall"));
            Assert.False(Directory.Exists(_data));
            return;
        }

        var (code, _, err) = Run("uninstall");
        Assert.Equal(1, code);
        Assert.Contains("belongs to another user", err, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(_dir, "mcwod-wrapper.sh")));
        Sh("chmod 755 \"$1\"", Path.Combine(_data, "a"));
        Ok(Run("uninstall"));
        Assert.False(Directory.Exists(_data));
    }

    [Fact]
    public void LinksAreNotFollowed()
    {
        Setup();
        Create("a");
        var outside = Directory.CreateDirectory(Path.Combine(_root, "outside")).FullName;
        File.WriteAllText(Path.Combine(outside, "precious"), "x");
        Directory.CreateSymbolicLink(Path.Combine(_data, "a", "link"), outside);
        Directory.CreateSymbolicLink(Path.Combine(_data, "logs"), outside);
        Directory.CreateSymbolicLink(Worlds, outside);
        Assert.Contains("follows no links", Run("uninstall").Err, StringComparison.Ordinal);
        Assert.True(Directory.Exists(Path.Combine(_data, "a")));
        File.Delete(Worlds);

        // a world that is one could not be saved, the plan says it already
        Ok(Run("world-create b"));
        Directory.CreateSymbolicLink(Path.Combine(_data, "b"), outside);
        Assert.Contains("b is a link", Run("uninstall-plan").Err, StringComparison.Ordinal);
        Assert.Contains("b is a link", Run("uninstall").Err, StringComparison.Ordinal);
        File.Delete(Path.Combine(_data, "b"));
        Ok(Run("uninstall"));
        Assert.True(File.Exists(Path.Combine(outside, "precious")));
        Assert.False(Directory.Exists(_data));
    }

    [Fact]
    public void OldArchivesInAChosenBackupDirStay()
    {
        Setup();
        var nas = Path.Combine(_home, "nas");
        File.AppendAllText(Path.Combine(_dir, ".env"), "MC_BACKUP_DIR=" + nas + "\n");
        Create("a");
        string[] old = [Pack(nas, "a-20300101-000000.tar.gz", 1000, "a"), Pack(nas, "a-20300102-000000.tar.gz", 2000, "a"), Pack(Auto, "server-20300101-000000.tar.gz", 1000, "a")];
        var plan = Run("uninstall-plan").Out;
        Assert.All(old, f => Assert.Contains("stay backup " + f + "\n", plan, StringComparison.Ordinal));
        Ok(Run("uninstall"));
        Assert.All(old, f => Assert.True(File.Exists(f), f));
        Assert.Equal(3, Directory.GetFiles(nas, "*.tar.gz").Length);
    }

    [Theory]
    [InlineData("mcwod/data/bak")]
    [InlineData("LINK/mcwod/data/bak")]
    [InlineData("HOME/mcwod/x/../data/bak")]
    public void BackupDirInsideDataStays(string path)
    {
        Setup();
        Directory.CreateSymbolicLink(Path.Combine(_root, "link"), _home);
        File.AppendAllText(Path.Combine(_dir, ".env"), "MC_BACKUP_DIR=" + path.Replace("LINK", Path.Combine(_root, "link"), StringComparison.Ordinal).Replace("HOME", _home, StringComparison.Ordinal) + "\n");
        Create("a");
        var bak = Path.Combine(_data, "bak");
        var plan = Run("uninstall-plan").Out;
        Assert.Contains("make backup a " + bak + "\n", plan, StringComparison.Ordinal);
        Assert.Contains("stay folder " + bak + "\n", plan, StringComparison.Ordinal);
        Assert.DoesNotContain("delete folder " + _data + "\n", plan, StringComparison.Ordinal);
        Ok(Run("uninstall"));
        Assert.False(Directory.Exists(Path.Combine(_data, "a")));
        Assert.Equal("a", Sh("tar xzOf \"$1\"/a-*.tar.gz a/level.dat", bak));
    }

    [Theory]
    [InlineData("mcwod/data/a/bak", "lies in")]
    [InlineData("mcwod/data/.mcwod-worlds/a", "lies in")]
    [InlineData("mcwod/data/mods/bak", "lies in")]
    [InlineData("loop/bak", "cannot tell")]
    public void BackupDirThatWouldGoStopsIt(string path, string message)
    {
        Setup();
        Directory.CreateSymbolicLink(Path.Combine(_home, "loop"), Path.Combine(_home, "loop"));
        File.AppendAllText(Path.Combine(_dir, ".env"), "MC_BACKUP_DIR=" + path + "\n");
        Create("a");
        Assert.Contains(message, Run("uninstall-plan").Err, StringComparison.Ordinal);
        Assert.Contains(message, Run("uninstall").Err, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(_data, "a", "level.dat")));
    }

    [Theory]
    [InlineData("alt/survival/level.dat", "folder alt")]
    [InlineData(".oldsurvival/level.dat", "folder .oldsurvival")]
    [InlineData("logs/old/level.dat", "folder logs/old")]
    [InlineData("level.dat", "file level.dat")]
    [InlineData("myworld.zip", "file myworld.zip")]
    [InlineData("a b/c", "folder a b")]
    [InlineData("logs\nx", "file logs?x")]
    [InlineData(".mcwod-worlds/old/mods/x.jar", "folder .mcwod-worlds/old/mods")]
    [InlineData(".mcwod-worlds/a/notes.txt", "file .mcwod-worlds/a/notes.txt")]
    [InlineData("worlds/main/level.dat", "folder worlds/main")]
    public void ForeignThingsInDataStay(string path, string line)
    {
        Setup();
        Create("a");
        Write("mods/a.jar", "a");
        Write("server.properties", "level-name=a\n");
        Write(path, "precious");
        line = "stay " + line.Replace(" ", " " + _data + "/", StringComparison.Ordinal).Replace("a " + _data + "/b", "a b", StringComparison.Ordinal) + "\n";
        var plan = Run("uninstall-plan").Out;
        Assert.Contains(line, plan, StringComparison.Ordinal);
        Assert.Contains("stay folder " + _data + "\n", plan, StringComparison.Ordinal);
        Assert.DoesNotContain("delete folder " + _data + "\n", plan, StringComparison.Ordinal);
        var r = Run("uninstall");
        Ok(r);
        Assert.Contains(line, r.Out, StringComparison.Ordinal);
        Assert.Equal("precious", File.ReadAllText(Path.Combine(_data, path)));
        Assert.False(Directory.Exists(Path.Combine(_data, "a")));
        Assert.False(Directory.Exists(Path.Combine(_data, "mods")));
    }

    [Fact]
    public void WorldWithAnOddNameStaysWithItsMods()
    {
        Setup();
        Create("a");
        World("My World");
        World("a b");
        Write("mods/x.jar", "x");
        Write("server.properties", "level-name=My World\n");
        Write(".mcwod-worlds/.owner", "My World\n");
        Ok(Run("uninstall"));
        Assert.True(File.Exists(Path.Combine(_data, "My World", "level.dat")));
        Assert.True(File.Exists(Path.Combine(_data, "a b", "level.dat")));
        Assert.True(File.Exists(Path.Combine(_data, "mods", "x.jar")));
        Assert.False(Directory.Exists(Path.Combine(_data, "a")));
    }

    [Fact]
    public void ServerFilesAreSavedBeforeTheDataGoes()
    {
        Setup();
        Create("a");
        Write("ops.json", "[ops]");
        Write("server.properties", "rcon.password=x");
        Write("eula.txt", "x");
        var sf = Path.Combine(Worlds, "server-files.tgz");
        Assert.Contains("keep server files " + sf + "\n", Run("uninstall-plan").Out, StringComparison.Ordinal);
        Ok(Run("uninstall"));
        Assert.False(Directory.Exists(_data));
        Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(sf));
        var list = Sh("tar tzf \"$1\"", sf);
        Assert.Equal(["ops.json", "server.properties"], list.Split('\n', StringSplitOptions.RemoveEmptyEntries).Order());
    }

    [Fact]
    public void NoServerFilesIsNoError()
    {
        Setup();
        Create("a");
        Write("eula.txt", "x");
        File.Delete(Path.Combine(_data, "server.properties"));
        Assert.DoesNotContain("server files", Run("uninstall-plan").Out, StringComparison.Ordinal);
        Ok(Run("uninstall"));
        Assert.False(File.Exists(Path.Combine(Worlds, "server-files.tgz")));
    }

    [Fact]
    public void FailedServerFilesArchiveDeletesNothing()
    {
        Setup();
        Create("a");
        Write("ops.json", "x");
        Directory.CreateDirectory(Path.Combine(Worlds, "server-files.tgz.tmp"));
        File.WriteAllText(Path.Combine(Worlds, "server-files.tgz.tmp", "x"), "x");
        var (code, _, err) = Run("uninstall");
        Assert.NotEqual(0, code);
        Assert.Contains("server files", err, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(_data, "ops.json")));
        Assert.True(Directory.Exists(Path.Combine(_data, "a")));
    }

    [Fact]
    public void DataTheServerMadeGoesAsAWhole()
    {
        Setup();
        Create("a");
        foreach (var f in new[] { "eula.txt", "ops.json", "logs/latest.log", "libraries/x/y.jar", "versions/1/z.jar", "paper-1.21.4-232.jar", ".paper.env", ".papermc-manifest.json", ".rcon-cli.env", "a_nether/DIM-1/r.mca", "a/datapacks/x/level.dat" })
        {
            Write(f, "x");
        }

        Directory.CreateDirectory(Path.Combine(_data, "defaultconfigs"));
        Assert.Contains("delete folder " + _data + "\n", Run("uninstall-plan").Out, StringComparison.Ordinal);
        Ok(Run("uninstall"));
        Assert.False(Directory.Exists(_data));
    }

    [Theory]
    [InlineData("uninstall now")]
    [InlineData("uninstall-plan /")]
    public void TakesNoArguments(string cmd)
    {
        Setup();
        Assert.Equal(2, Run(cmd).Code);
        Assert.True(File.Exists(Path.Combine(_dir, ".env")));
    }

    private static void Ok((int Code, string Out, string Err) r) => Assert.True(r.Code == 0, r.Out + r.Err);

    private static void Touch(string path, int seconds) => File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(seconds));

    private void State(string name, string content) => File.WriteAllText(Path.Combine(_state, name), content);

    // the real setup script, beside a key of somebody else
    private void Setup()
    {
        Directory.CreateDirectory(Path.Combine(_home, ".ssh"));
        File.WriteAllText(_auth, "ssh-ed25519 AAAAother me@pc\n");
        Directory.CreateDirectory(_dir);
        File.WriteAllText(_dir + "/mcwod-wrapper.sh.new", SshSetup.Wrapper()); // what the sftp upload leaves
        File.WriteAllBytes(_dir + "/docker-compose.yml.new", SshSetup.Embedded("docker-compose.yml"));
        Sh(SshSetup.InstallCommand(_dir, "minecraft", SshSetup.AuthorizedLine(_dir + "/mcwod-wrapper.sh", "ssh-ed25519 AAAAfake mcwod")));
    }

    private void Write(string path, string content)
    {
        path = Path.Combine(_data, path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }

    private void World(string name)
    {
        Directory.CreateDirectory(Path.Combine(_data, name));
        File.WriteAllText(Path.Combine(_data, name, "level.dat"), name);
    }

    // made over the wrapper, then "started"
    private void Create(string name)
    {
        Ok(Run("world-create " + name));
        World(name);
    }

    // an archive of the worlds, seconds from now
    private string Pack(string folder, string name, int seconds, params string[] worlds)
    {
        Directory.CreateDirectory(folder);
        var tree = Directory.CreateTempSubdirectory("mcwod-pack").FullName;
        foreach (var w in worlds)
        {
            Directory.CreateDirectory(Path.Combine(tree, w));
            File.WriteAllText(Path.Combine(tree, w, "level.dat"), w);
        }

        var path = Path.Combine(folder, name);
        Sh("tar czf \"$1\" -C \"$2\" .", path, tree);
        Directory.Delete(tree, true);
        Touch(path, seconds);
        return path;
    }

    private string[] Files() => Directory.Exists(_dir) ? [.. Directory.GetFiles(_dir, "*", SearchOption.AllDirectories).Where(f => !f.Contains("server-files.tgz", StringComparison.Ordinal)).Order(StringComparer.Ordinal)] : [];

    private (int Code, string Out, string Err) Run(string cmd) => Start(["-c", "SSH_ORIGINAL_COMMAND=$1 exec sh \"$2\"", "sh", cmd, Path.Combine(_dir, "mcwod-wrapper.sh")]);

    private string Sh(string script, params string[] args)
    {
        var r = Start(["-c", script, "sh", .. args]);
        Ok(r);
        return r.Out;
    }

    private (int Code, string Out, string Err) Start(string[] args)
    {
        var psi = new ProcessStartInfo("sh", args) { WorkingDirectory = _home, RedirectStandardOutput = true, RedirectStandardError = true };
        psi.Environment["PATH"] = Path.Combine(_root, "bin") + ":" + Environment.GetEnvironmentVariable("PATH");
        psi.Environment["HOME"] = _home;
        psi.Environment["FAKE_STATE"] = _state;
        psi.Environment["FAKE_DATA"] = _data;
        using var p = Process.Start(psi)!;
        var e = p.StandardError.ReadToEndAsync();
        var o = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, o, e.Result);
    }
}
