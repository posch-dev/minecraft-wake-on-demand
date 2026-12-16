using System.Diagnostics;

namespace McWod.Core.Tests.Power.Server;

// backup-set/get/now/check/status, before and after sleep
public sealed partial class WrapperTests
{
    [Fact]
    public void BackupSetWritesEnvAndChecksValues()
    {
        var script = Env("MC_BACKEND=compose\n");
        Assert.Equal("backup interval-hours 12", Run("backup-set interval-hours 12", "false", script).Out.Trim());
        Assert.Equal("backup enabled off", Run("backup-set enabled off", "false", script).Out.Trim());
        var env = File.ReadAllText(Path.Combine(dir, ".env"));
        Assert.Contains("MC_BACKUP_INTERVAL_HOURS=12\n", env, StringComparison.Ordinal);
        Assert.Contains("MC_BACKUP_ENABLED=false\n", env, StringComparison.Ordinal);
        Assert.Equal(1, Run("backup-set keep-count 0", "false", script).Code + Run("backup-set keep-days 0", "false", script).Code);
        Assert.Contains("can't both be 0", Run("backup-set keep-days 0", "false", script).Err, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("backup-set interval-hours 0")]
    [InlineData("backup-set interval-hours 721")]
    [InlineData("backup-set interval-hours 1h")]
    [InlineData("backup-set keep-days -1")]
    [InlineData("backup-set keep-count 1000")]
    [InlineData("backup-set enabled yes")]
    [InlineData("backup-set path /etc")]
    [InlineData("backup-set enabled")]
    [InlineData("backup-set exclude a,,b")]
    [InlineData("backup-set exclude ,logs")]
    [InlineData("backup-set exclude logs,")]
    [InlineData("backup-set exclude -rf")]
    [InlineData("backup-set exclude a$b")]
    [InlineData("backup-set compression zstd")]
    [InlineData("backup-now later")]
    [InlineData("backup-now risk")]
    [InlineData("backup-get x")]
    [InlineData("backup-status x")]
    [InlineData("backup-check x")]
    public void BackupArgsAreChecked(string cmd) =>
        Assert.Equal(2, Run(cmd, "false", Env("MC_BACKEND=compose\n")).Code);

    [Fact]
    public void BackupGetListsSettingsAndFiles()
    {
        var script = Env("MC_BACKEND=compose\nMC_BACKUP_KEEP_COUNT=5\nMC_BACKUP_ON_SLEEP=false\n");
        Directory.CreateDirectory(Path.Combine(dir, "backups"));
        File.WriteAllText(Path.Combine(dir, "backups", "server-20260101-120000.tar.gz"), "x");
        File.WriteAllText(Path.Combine(dir, "backups", "server-20260102-120000.tar.zst"), "x"); // old archive, not listed
        var o = Run("backup-get", "false", script).Out;
        Assert.DoesNotContain("tar.zst", o, StringComparison.Ordinal);
        Assert.Contains("setting enabled on\n", o, StringComparison.Ordinal);
        Assert.Contains("setting interval-hours 6\n", o, StringComparison.Ordinal);
        Assert.Contains("setting keep-count 5\n", o, StringComparison.Ordinal);
        Assert.Contains("setting on-sleep off\n", o, StringComparison.Ordinal);
        Assert.Contains("setting exclude *.jar,*.tmp,cache,logs,crash-reports,dynmap/web/tiles,bluemap/web/maps\n", o, StringComparison.Ordinal);
        Assert.Contains("backup server-20260101-120000.tar.gz 4 ", o, StringComparison.Ordinal);
    }

    [Fact]
    public void BackupGetHidesAnArchiveStillBeingWritten()
    {
        var script = Env("MC_BACKEND=compose\n");
        Directory.CreateDirectory(Path.Combine(dir, "backups"));
        var old = Path.Combine(dir, "backups", "server-20260101-120000.tar.gz");
        File.WriteAllText(old, "x");
        File.SetLastWriteTimeUtc(old, DateTime.UtcNow.AddMinutes(-1));
        File.WriteAllText(Path.Combine(dir, "backups", "server-20260102-120000.tar.gz"), "x");

        extraEnv["FAKE_TOP"] = "UID PID CMD\n1000 42 tar --gzip -cf /backups/server-20260102-120000.tar.gz .";
        var busy = Run("backup-get", "false", script).Out;
        Assert.Contains("backup server-20260101", busy, StringComparison.Ordinal);
        Assert.DoesNotContain("backup server-20260102", busy, StringComparison.Ordinal);

        extraEnv["FAKE_TOP"] = "UID PID CMD\n1000 1 sleep 6h";
        Assert.Contains("backup server-20260102", Run("backup-get", "false", script).Out, StringComparison.Ordinal);
    }

    [Fact]
    public void BackupExcludeIsAListNotAnOnOff()
    {
        var script = Env("MC_BACKEND=compose\n");
        Assert.Equal("backup exclude on", Run("backup-set exclude on", "false", script).Out.Trim());
        Assert.Contains("MC_BACKUP_EXCLUDES=on\n", File.ReadAllText(Path.Combine(dir, ".env")), StringComparison.Ordinal);
        Assert.Equal("backup exclude logs,cache,crash-reports", Run("backup-set exclude logs,cache,crash-reports", "false", script).Out.Trim());
        Assert.Contains("setting exclude logs,cache,crash-reports\n", Run("backup-get", "false", script).Out, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("running 0", 0, "backup running")]
    [InlineData("exited 0", 0, "backup done")]
    [InlineData("exited 1", 1, "backup failed")]
    [InlineData("", 1, "no backup running")]
    public void BackupStatusReadsTheRunContainer(string state, int code, string text)
    {
        var (c, o, e) = Run("backup-status", state, Env("MC_BACKEND=compose\n"));
        Assert.Equal(code, c);
        Assert.Contains(text, o + e, StringComparison.Ordinal);
    }

    [Fact]
    public void BackupNowStartsDetachedAndReturns()
    {
        services = "minecraft\\nbackup\\n";
        ps = "abc";
        var (code, o, _) = Run("backup-now now", "false", Env("MC_BACKEND=compose\n"));
        Assert.Equal(0, code);
        Assert.Equal("backup started", o.Trim());
        Assert.Equal("compose|--project-directory|" + dir + "|run|-d|--no-deps|-T|--name|minecraft-backup-now|backup|now", string.Join('|', File.ReadAllLines(Path.Combine(dir, "log"))));
    }

    [Fact]
    public void BackupNowJoinsRunningOne()
    {
        services = "minecraft\\nbackup\\n";
        ps = "abc";
        var (code, o, _) = Run("backup-now now", "running", Env("MC_BACKEND=compose\n"));
        Assert.Equal(0, code);
        Assert.Equal("backup started", o.Trim());
        Assert.DoesNotContain("run", File.ReadAllLines(Path.Combine(dir, "log")));
    }

    [Fact]
    public void BackupCheckReadsTheNewestFinishedArchive()
    {
        var script = Env("MC_BACKEND=compose\n");
        var old = Path.Combine(dir, "backups", "server-20260101-120000.tar.gz");
        var fresh = Path.Combine(dir, "backups", "server-20260102-120000.tar.gz");
        Assert.Equal("nothing to check", Run("backup-check", "false", script).Out.Trim());
        Directory.CreateDirectory(Path.Combine(dir, "backups"));
        WriteArchive(old, true);
        WriteArchive(fresh, true);
        File.SetLastWriteTime(old, DateTime.Now.AddHours(-2));
        File.SetLastWriteTime(fresh, DateTime.Now.AddSeconds(-30));
        Assert.Equal("backup ok server-20260101-120000.tar.gz", Run("backup-check", "false", script).Out.Trim());
        File.SetLastWriteTime(fresh, DateTime.Now.AddHours(-1));
        Assert.Equal("backup ok server-20260102-120000.tar.gz", Run("backup-check", "false", script).Out.Trim());
        WriteArchive(fresh, false);
        File.SetLastWriteTime(fresh, DateTime.Now.AddHours(-1));
        var (code, _, err) = Run("backup-check", "false", script);
        Assert.Equal(1, code);
        Assert.Contains("backup check failed server-20260102-120000.tar.gz", err, StringComparison.Ordinal);
    }

    [Fact]
    public void BackupBeforeSleepIsSilentWithoutCompose()
    {
        var (code, o, _) = Run("backup-now sleep", "true");
        Assert.Equal(0, code);
        Assert.Equal("no backup needed", o.Trim());
    }

    [Fact]
    public void BackupNowNeedsRunningServer()
    {
        services = "minecraft\\nbackup\\n";
        Assert.Contains("not running", Run("backup-now now", "false", Env("MC_BACKEND=compose\n")).Err, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("sleep", "", "MC_BACKUP_ON_SLEEP=false\n", false)]
    [InlineData("sleep", "", "MC_BACKUP_ENABLED=false\n", false)]
    [InlineData("sleep", "", "", true)]
    [InlineData("sleep", "old", "", false)]
    [InlineData("sleep", "new", "", true)]
    public void BackupBeforeSleepOnlyWhenPlayed(string mode, string state, string env, bool runs)
    {
        // state: none = no backup yet, old = world older than the backup, new = world changed after it
        services = "minecraft\\nbackup\\n";
        ps = string.Empty;
        World("world");
        var level = Path.Combine(Data, "world", "region.mca");
        File.WriteAllText(level, "x");
        File.WriteAllText(Path.Combine(Data, "world", "session.lock"), "x");
        Directory.CreateDirectory(Path.Combine(dir, "backups"));
        if (state != string.Empty)
        {
            var b = Path.Combine(dir, "backups", "server-20260101-120000.tar.gz");
            File.WriteAllText(b, "x");
            var t = DateTime.UtcNow;
            File.SetLastWriteTimeUtc(level, state == "old" ? t.AddHours(-2) : t);
            File.SetLastWriteTimeUtc(Path.Combine(Data, "world", "session.lock"), t);
            File.SetLastWriteTimeUtc(Path.Combine(Data, "world", "level.dat"), t);
            File.SetLastWriteTimeUtc(b, t.AddHours(-1));
            if (state == "new")
            {
                File.SetLastWriteTimeUtc(b, t.AddHours(-3));
            }
        }

        var (code, o, _) = Run("backup-now " + mode, "false", Env("MC_BACKEND=compose\nMC_DATA_DIR=" + Data + "\n" + env));
        Assert.Equal(0, code);
        Assert.Equal(runs ? "backup started" : "no backup needed", o.Trim());
        Assert.Equal(runs, File.Exists(Path.Combine(Data, ".paused")));
    }

    [Fact]
    public void BackupAfterSleepNeedsStoppedServerAndStartClearsMarker()
    {
        services = "minecraft\\nbackup\\n";
        ps = "abc";
        World("world");
        var env = Env("MC_BACKEND=compose\nMC_DATA_DIR=" + Data + "\n");
        Assert.Contains("stop the server first", Run("backup-now sleep", "false", env).Err, StringComparison.Ordinal);

        ps = string.Empty;
        Run("backup-now sleep", "false", env);
        Assert.True(File.Exists(Path.Combine(Data, ".paused")));
        Run("start", "false", env);
        Assert.False(File.Exists(Path.Combine(Data, ".paused")));
    }
}
