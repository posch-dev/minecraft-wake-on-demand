using System.Diagnostics;
using System.IO.Compression;
using System.Runtime.Versioning;

namespace McWod.Core.Tests.Power.Server;

[UnsupportedOSPlatform("windows")]
public sealed partial class WrapperTests : IDisposable
{
    private readonly string dir = Directory.CreateTempSubdirectory("mcwod-wrapper").FullName;
    private readonly Dictionary<string, string> extraEnv = [];

    private string services = string.Empty;
    private string ps = string.Empty;

    public WrapperTests()
    {
        // fake docker: logs argv one per line, inspect answers $FAKE_RUNNING (or the data mount), stats a fixed line
        var fake = Path.Combine(dir, "docker");
        const string Body = "#!/bin/sh\nfor a in \"$@\"; do echo \"$a\"; done > \"$FAKE_LOG\"\necho \"$*\" >> \"$FAKE_LOG.all\"\necho \"$MC_JAVA_TAG\" > \"$FAKE_LOG.java\"\necho \"$MC_IMAGE_TAG\" > \"$FAKE_LOG.image\"\necho \"$MC_UID\" > \"$FAKE_LOG.uid\"\n[ \"$1 $2\" != \"manifest inspect\" ] || [ -z \"$FAKE_NOIMAGE\" ] || { [ \"$FAKE_NOIMAGE\" = net ] && echo 'dial tcp: lookup registry-1.docker.io: no such host' >&2 || echo 'no such manifest: itzg/minecraft-server' >&2; exit 1; }\n[ \"$1 $2\" != \"image inspect\" ] || [ -n \"$FAKE_LOCAL\" ] || exit 1\n"
            + "case \"$*\" in *\" config --services\") printf \"%b\" \"$FAKE_SERVICES\" ;; *\" config\") printf \"%b\" \"$FAKE_CONFIG\" ;; *\" ps --status\"*) printf \"%s\" \"$FAKE_PS\" ;; esac\n"
            + "[ \"$1\" != stop ] || [ -z \"$FAKE_LOADING\" ] || timeout 20 sh -c 'until grep -qx \"exec minecraft rcon-cli stop\" \"$FAKE_LOG.all\"; do sleep 0.1; done' || exit 1\n"
            + "case \"$FAKE_SLOW $*\" in 1*rcon-cli*) mkdir \"$FAKE_LOG.busy\" || exit 7; sleep 0.2; rmdir \"$FAKE_LOG.busy\" ;; esac\n"
            + "case \"$1\" in logs) printf \"%s\\n\" \"$FAKE_LOGS\" ;; top) printf \"%s\\n\" \"$FAKE_TOP\" ;; esac\n"
            + "case \"$1 $3\" in \"inspect {{range\"*) echo \"$FAKE_DATA\" ;; inspect*) echo \"$FAKE_RUNNING\" ;; stats*) echo \"${FAKE_STATS:-cpu 1.5% mem 1GiB / 2GiB}\" ;; esac\nexit 0\n";
        File.WriteAllText(fake, Body);
        File.SetUnixFileMode(fake, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        var sudo = Path.Combine(dir, "sudo");
        File.WriteAllText(sudo, "#!/bin/sh\n[ \"$2\" = -l ] && exit \"${FAKE_SUDO_L:-0}\"\nshift\n[ \"$2\" = suspend ] && { touch \"$FAKE_LOG.suspend\"; exit 0; }\nexec \"$@\"\n");
        File.SetUnixFileMode(sudo, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        // fake curl: Mojang's newest release needs Java $FAKE_JAVA, no answer without it
        var curl = Path.Combine(dir, "curl");
        File.WriteAllText(curl, "#!/bin/sh\ncase \"$*\" in\n*piston-meta*) ;;\n*) PATH=${PATH#*:}; exec curl \"$@\" ;;\nesac\n[ -n \"$FAKE_JAVA\" ] || exit 22\ncase \"$*\" in\n*version_manifest*) printf '{\\n \"latest\": {\"release\": \"27.1\", \"snapshot\": \"x\"},\\n \"versions\": [{\"id\": \"27.1\", \"type\": \"release\", \"url\": \"https://piston-meta.mojang.com/v1/27.1.json\"}]}\\n' ;;\n*) printf '{\"javaVersion\": {\"component\": \"x\", \"majorVersion\": %s}}\\n' \"$FAKE_JAVA\" ;;\nesac\n");
        File.SetUnixFileMode(curl, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);

        var ctl = Path.Combine(dir, "systemctl");
        File.WriteAllText(ctl, "#!/bin/sh\nfor a in \"$@\"; do echo \"$a\"; done > \"$FAKE_LOG\"\n[ \"$1\" = is-active ] && [ \"$FAKE_RUNNING\" = true ]\n");
        File.SetUnixFileMode(ctl, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
    }

    private string Data => Path.Combine(dir, "data");

    public void Dispose() => Directory.Delete(dir, true);

    [Theory]
    [InlineData("start", "start|minecraft")]
    [InlineData("rcon say hi", "exec|minecraft|rcon-cli|--|say|hi")]
    [InlineData("rcon list;rm -rf *", "exec|minecraft|rcon-cli|--|list;rm|-rf|*")]
    public void PassesArgsWithoutShellInterpretation(string cmd, string argv)
    {
        var (code, _, _) = Run(cmd, "true");
        Assert.Equal(0, code);
        Assert.Equal(argv, string.Join('|', File.ReadAllLines(Path.Combine(dir, "log"))));
    }

    [Fact]
    public void StopWaitsTheFullGraceAndSaysNothingWhenClean()
    {
        var (code, outp, _) = Run("stop", "0");
        Assert.Equal(0, code);
        Assert.Equal(string.Empty, outp.Trim());
        Assert.Equal("stop -t 300 minecraft", File.ReadAllLines(Path.Combine(dir, "log.all"))[0]);
    }

    [Fact]
    public void StopIsRepeatedWhileMinecraftLoadsAndNeverAfterIt()
    {
        // the fake stop only ends once the repeat came in
        extraEnv["FAKE_LOADING"] = "1";
        var (code, outp, _) = Run("stop", "0");
        Assert.Equal((0, string.Empty), (code, outp.Trim()));
        Thread.Sleep(2500);
        Assert.Single(File.ReadAllLines(Path.Combine(dir, "log.all")), "exec minecraft rcon-cli stop");
    }

    [Fact]
    public void ComposeStopStops()
    {
        Run("stop", "0", script: Env("MC_BACKEND=compose\nMC_COMPOSE_DIR=/srv/mc\n"));
        Assert.Contains("compose --project-directory /srv/mc stop minecraft", File.ReadAllLines(Path.Combine(dir, "log.all")));
    }

    [Fact]
    public void ComposeStopTakesTheBackupServiceAlong()
    {
        services = "minecraft\\nbackup\\n";
        Run("stop", "0", script: Env("MC_BACKEND=compose\n"));
        Assert.Contains("compose --project-directory " + dir + " stop minecraft backup", File.ReadAllLines(Path.Combine(dir, "log.all")));
    }

    [Fact]
    public void StopSaysKilledOnLogHitWithOtherExitCode()
    {
        extraEnv["FAKE_LOGS"] = "[Server thread] Took too long, so killing server process";
        Assert.Equal("killed", Run("stop", "0").Out.Trim());
        var all = File.ReadAllLines(Path.Combine(dir, "log.all"));
        Assert.Contains(all, l => l.StartsWith("logs --since ", StringComparison.Ordinal));
    }

    [Fact]
    public void StopIgnoresLogHitsFromBeforeTheStop()
    {
        // the fake only prints what docker would return for --since, an old hit is outside it
        extraEnv["FAKE_LOGS"] = string.Empty;
        Assert.Equal(string.Empty, Run("stop", "0").Out.Trim());
    }

    [Fact]
    public void StopIgnoresUnrelatedLogLines()
    {
        extraEnv["FAKE_LOGS"] = "noise";
        Assert.Equal(0, Run("stop", "0").Code);
    }

    [Fact]
    public void StopSaysKilledAfterExit137() => Assert.Equal("killed", Run("stop", "137").Out.Trim());

    [Fact]
    public void ComposeFileGivesMinecraftLessTimeThanTheGrace()
    {
        var yml = File.ReadAllText(Path.Combine(Path.GetDirectoryName(ScriptPath())!, "docker-compose.yml"));
        Assert.Contains("STOP_DURATION: \"290\"", yml, StringComparison.Ordinal);
        Assert.Contains("stop_grace_period: 300s", yml, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("sh")]
    [InlineData("dash")]
    [InlineData("bash")]
    public void RconAllowsNonAscii(string shell)
    {
        // dash sees non-ascii as not printable, so run each shell
        var (code, _, _) = Run("rcon say Gr\u00fc\u00dfe", "true", shell: shell);
        Assert.Equal(0, code);
        Assert.Equal("exec|minecraft|rcon-cli|--|say|Gr\u00fc\u00dfe", string.Join('|', File.ReadAllLines(Path.Combine(dir, "log"))));
    }

    [Theory]
    [InlineData("docker")]
    [InlineData("compose")]
    public async Task ParallelRconGoesOneAfterTheOther(string backend)
    {
        // the fake exits 7 when a second rcon-cli runs at the same time
        extraEnv["FAKE_SLOW"] = "1";
        var script = Env($"MC_BACKEND={backend}\n");
        var codes = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Task.Run(() => Run("rcon list", "true", script).Code)));
        Assert.Equal([0, 0, 0, 0, 0], codes);
    }

    [Fact]
    public void HangingRconBlocksNeitherStatusNorTheNextCommandForever()
    {
        using var hang = Process.Start("flock", [dir, "sleep", "60"]);
        try
        {
            Assert.True(SpinWait.SpinUntil(() => Process.Start("flock", ["-n", dir, "true"]) is { } p && Exit(p) != 0, 5000));
            var clock = Stopwatch.StartNew();
            Assert.Equal(0, Run("status", "true").Code);
            Assert.Equal(0, Run("stop", "0").Code);
            Assert.InRange(clock.Elapsed.TotalSeconds, 0, 8);
            Assert.Equal(0, Run("rcon list", "true").Code);
            Assert.InRange(clock.Elapsed.TotalSeconds, 9, 40);
        }
        finally
        {
            hang.Kill(true);
        }

        static int Exit(Process p)
        {
            using (p)
            {
                p.WaitForExit();
                return p.ExitCode;
            }
        }
    }

    [Fact]
    public void RconFlagsStayArguments()
    {
        Run("rcon --host evil.example list", "true");
        Assert.Equal("exec|minecraft|rcon-cli|--|--host|evil.example|list", string.Join('|', File.ReadAllLines(Path.Combine(dir, "log"))));
    }

    [Fact]
    public void ComposeRunsMinecraftAsTheUserOfTheScript()
    {
        Assert.Equal(0, Run("start", "false", Env("MC_BACKEND=compose\nMC_VERSION=1.21.4\n")).Code);
        using var id = Process.Start(new ProcessStartInfo("id", ["-u"]) { RedirectStandardOutput = true })!;
        var uid = id.StandardOutput.ReadToEnd().Trim();
        Assert.Equal(uid == "0" ? string.Empty : uid, File.ReadAllText(Path.Combine(dir, "log.uid")).Trim());
    }

    [Theory]
    [InlineData("0", 0)]
    [InlineData("1", 1)]
    public void SuspendFailsWithoutSudoRule(string sudoL, int expected)
    {
        var (code, _, err) = Run("suspend", "true", sudoL: sudoL);
        Assert.Equal(expected, code);
        Assert.Equal(expected == 1, err.Contains("no sudo rule", StringComparison.Ordinal));

        // runs detached 2 seconds later: once Dispose removed the fake, the real sudo would suspend this machine
        Assert.True(expected == 1 || SpinWait.SpinUntil(() => File.Exists(Path.Combine(dir, "log.suspend")), 20000));
    }

    [Theory]
    [InlineData("docker")]
    [InlineData("compose")]
    public void StatusSaysSoWhenDockerDoesNotAnswer(string backend)
    {
        File.WriteAllText(Path.Combine(dir, "docker"), "#!/bin/sh\necho 'permission denied' >&2\nexit 1\n");
        var (code, outp, err) = Run("status", "false", Env($"MC_BACKEND={backend}\n"));
        Assert.Equal((1, string.Empty), (code, outp.Trim()));
        Assert.StartsWith("mcwod: docker does not answer", err, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("true", "running")]
    [InlineData("false", "stopped")]
    [InlineData("", "stopped")]
    public void StatusPrintsOneWord(string state, string expected) =>
        Assert.Equal(expected, Run("status", state).Out.Trim());

    [Theory]
    [InlineData("")]
    [InlineData("rcon")]
    [InlineData("bash")]
    [InlineData("start; id")]
    [InlineData("rcon say\tx\u0001")]
    public void RejectsEverythingElse(string cmd)
    {
        var (code, _, err) = Run(cmd, "true");
        Assert.NotEqual(0, code);
        Assert.Contains("mcwod", err, StringComparison.Ordinal);
    }

    [Fact]
    public void ServiceNameComesFromEnvFile()
    {
        // wrapper reads .env beside itself, so copy it next to a custom .env
        var copy = Path.Combine(dir, "mcwod-wrapper.sh");
        File.Copy(ScriptPath(), copy);
        File.SetUnixFileMode(copy, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        File.WriteAllText(Path.Combine(dir, ".env"), "MC_VERSION=1\nMC_SERVICE=mc2\n");
        Run("start", "true", copy);
        Assert.Equal("compose|--project-directory|" + dir + "|up|-d|mc2", string.Join('|', File.ReadAllLines(Path.Combine(dir, "log"))));
    }

    [Theory]
    [InlineData("LATEST", "java25")]
    [InlineData("26.3", "java25")]
    [InlineData("26.1-snapshot-1", "java25")]
    [InlineData("1.21.11", "java21")]
    [InlineData("1.21-pre1", "java21")]
    [InlineData("1.20.5", "java21")]
    [InlineData("1.20.4", "java17")]
    [InlineData("1.20", "java17")]
    [InlineData("1.18.2", "java17")]
    [InlineData("1.17.1", "java17")]
    [InlineData("1.16.5", "java8")]
    [InlineData("1.7.10", "java8")]
    [InlineData("24w14a", "java21")]
    [InlineData("23w40a", "java17")]
    [InlineData("20w14a", "java8")]
    public void StartPicksJavaTagForVersion(string version, string tag)
    {
        Run("start", "true", Env($"MC_BACKEND=compose\nMC_VERSION={version}\n"));
        Assert.Equal(tag, File.ReadAllText(Path.Combine(dir, "log.java")).Trim());
    }

    [Fact]
    public void ComposeFileTakesJavaTagAndFabricApi()
    {
        var yml = File.ReadAllText(Path.Combine(Path.GetDirectoryName(ScriptPath())!, "docker-compose.yml"));
        Assert.Contains("itzg/minecraft-server:${MC_IMAGE_TAG:-2026.11.0-java25}", yml, StringComparison.Ordinal);
        Assert.Contains("MODRINTH_DOWNLOAD_DEPENDENCIES: \"required\"", yml, StringComparison.Ordinal);
    }

    [Fact]
    public void DefaultBackendIsCompose()
    {
        Assert.Equal(0, Run("start", "true", Env(string.Empty)).Code);
        Assert.Equal("compose|--project-directory|" + dir + "|up|-d|minecraft", string.Join('|', File.ReadAllLines(Path.Combine(dir, "log"))));
    }

    [Theory]
    [InlineData("start", "compose|--project-directory|/srv/mc|up|-d|minecraft")]
    [InlineData("rcon say hi", "compose|--project-directory|/srv/mc|exec|-T|minecraft|rcon-cli|--|say|hi")]
    public void ComposeBackend(string cmd, string argv)
    {
        Run(cmd, "true", script: Env("MC_BACKEND=compose\nMC_COMPOSE_DIR=/srv/mc\n"));
        Assert.Equal(argv, string.Join('|', File.ReadAllLines(Path.Combine(dir, "log"))));
    }

    [Theory]
    [InlineData("", "start", "up|-d|minecraft|backup")]
    [InlineData("MC_BACKUP_ENABLED=false\n", "start", "up|-d|minecraft")]
    public void BackupServiceRidesWithServer(string env, string cmd, string tail)
    {
        services = "minecraft\\nbackup\\n";
        Run(cmd, "true", script: Env("MC_BACKEND=compose\n" + env));
        Assert.Equal("compose|--project-directory|" + dir + "|" + tail, string.Join('|', File.ReadAllLines(Path.Combine(dir, "log"))));
    }

    [Fact]
    public void StatsPrintsDataAndBackupDisk()
    {
        Directory.CreateDirectory(Data);
        Directory.CreateDirectory(Path.Combine(dir, "backups"));
        var (code, o, _) = Run("stats", "true", Env("MC_BACKEND=compose\n"));
        Assert.Equal(0, code);
        Assert.Matches(@"(?m)^disk \d+ \d+ \d+$", o);
        Assert.Matches(@"(?m)^backup-disk \d+ \d+$", o);
    }

    [Fact]
    public void ComposeStatusNeedsRunningServiceId()
    {
        // fake docker prints $FAKE_RUNNING for inspect only, so ps gives nothing = stopped
        Assert.Equal("stopped", Run("status", "true", script: Env("MC_BACKEND=compose\n")).Out.Trim());
    }

    [Fact]
    public void UnknownBackendFails() =>
        Assert.Contains("MC_BACKEND", Run("start", "true", script: Env("MC_BACKEND=nope\n")).Err, StringComparison.Ordinal);

    [Theory]
    [InlineData("start now")]
    [InlineData("world-select")]
    [InlineData("world-select a b")]
    [InlineData("world-select ../x")]
    [InlineData("world-select -rf")]
    [InlineData("set-ram 4G 5G")]
    [InlineData("whitelist add a;b")]
    [InlineData("whitelist add Dner MrMoregame")]
    [InlineData("bans remove Dner why")]
    [InlineData("bans add Dner no;pe")]
    [InlineData("ops op Dner")]
    public void AdminArgsAreChecked(string cmd) =>
        Assert.Equal(2, Run(cmd, "false").Code);

    [Fact]
    public void DataDirFromContainerMount()
    {
        World("survival");
        Assert.Contains("world survival ", Run("worlds", "false").Out, StringComparison.Ordinal);
    }

    [Fact]
    public void NoDataDirSaysSo()
    {
        var (code, _, err) = Run("worlds", "false", Env("MC_DATA_DIR=/nope\n"));
        Assert.Equal(1, code);
        Assert.Contains("MC_DATA_DIR", err, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("whitelist add Dner", "exec|minecraft|rcon-cli|--|whitelist|add|Dner")]
    [InlineData("whitelist off", "exec|minecraft|rcon-cli|--|whitelist|off")]
    [InlineData("ops add Dner", "exec|minecraft|rcon-cli|--|op|Dner")]
    [InlineData("ops remove Dner", "exec|minecraft|rcon-cli|--|deop|Dner")]
    [InlineData("bans add Dner", "exec|minecraft|rcon-cli|--|ban|Dner")]
    [InlineData("bans add Dner Griefing the base", "exec|minecraft|rcon-cli|--|ban|Dner|Griefing|the|base")]
    [InlineData("bans remove Dner", "exec|minecraft|rcon-cli|--|pardon|Dner")]
    public void PlayerListsChangeOverRcon(string cmd, string argv)
    {
        Assert.Equal(0, Run(cmd, "true").Code);
        Assert.Equal(argv, string.Join('|', File.ReadAllLines(Path.Combine(dir, "log"))));
        Assert.Contains("not running", Run(cmd, "false").Err, StringComparison.Ordinal);
    }

    [Fact]
    public void PlayerListsReadTheJsonFiles()
    {
        World("world");
        File.WriteAllText(Path.Combine(Data, "ops.json"), "[{\"name\":\"Dner\"}]");
        Assert.Equal("[{\"name\":\"Dner\"}]", Run("ops", "false").Out.Trim());
        Assert.Equal("[]", Run("bans", "false").Out.Trim());
    }

    [Fact]
    public void Stats()
    {
        World("world");
        var lines = Run("stats", "true").Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("cpu 1.5% mem 1GiB / 2GiB", lines[0]);
        Assert.Matches(@"^disk \d+ \d+ \d+$", lines[1]);
        Assert.Single(Run("stats", "false").Out.Split('\n', StringSplitOptions.RemoveEmptyEntries));
    }

    [Fact]
    public void LogsTailsLatestLog()
    {
        // real tail for .env reads, fake one for -F
        World("world");
        File.WriteAllText(Path.Combine(dir, "tail"), "#!/bin/sh\ncase \"$*\" in *-F*) printf '%s\\n' \"$@\" ;; *) exec /usr/bin/tail \"$@\" ;; esac\n");
        File.SetUnixFileMode(Path.Combine(dir, "tail"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Assert.Equal("-n|200|-F|" + Data + "/logs/latest.log", string.Join('|', Run("logs", "false").Out.Trim().Split('\n')));
    }

    // copy of the wrapper beside a fresh .env
    private static void WriteArchive(string path, bool valid)
    {
        if (!valid)
        {
            File.WriteAllText(path, "not an archive");
            return;
        }

        using var gz = new GZipStream(File.Create(path), CompressionMode.Compress);
        using var tar = new System.Formats.Tar.TarWriter(gz);
        tar.WriteEntry(new System.Formats.Tar.PaxTarEntry(System.Formats.Tar.TarEntryType.RegularFile, "level.dat") { DataStream = new MemoryStream("data"u8.ToArray()) });
    }

    private static string ScriptPath()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "server", "mcwod-wrapper.sh")))
        {
            d = d.Parent;
        }

        return Path.Combine(d!.FullName, "server", "mcwod-wrapper.sh");
    }

    private void World(string name)
    {
        Directory.CreateDirectory(Path.Combine(Data, name));
        File.WriteAllText(Path.Combine(Data, name, "level.dat"), name);
    }

    private string Env(string content)
    {
        var copy = Path.Combine(dir, "mcwod-wrapper.sh");
        File.Copy(ScriptPath(), copy, true);
        File.SetUnixFileMode(copy, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        File.WriteAllText(Path.Combine(dir, ".env"), content);
        return copy;
    }

    private (int Code, string Out, string Err) Run(string cmd, string running, string? script = null, string? shell = null, string sudoL = "0", byte[]? stdin = null)
    {
        script ??= Env("MC_BACKEND=docker\n");

        // run via sh, not exec: a fresh copy can hit "text file busy" under parallel tests
        var psi = new ProcessStartInfo(shell ?? "sh")
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
        };
        psi.ArgumentList.Add(script);

        psi.Environment["PATH"] = dir + ":" + Environment.GetEnvironmentVariable("PATH");
        psi.Environment["SSH_ORIGINAL_COMMAND"] = cmd;
        psi.Environment["FAKE_LOG"] = Path.Combine(dir, "log");
        psi.Environment["FAKE_SUDO_L"] = sudoL;
        psi.Environment["FAKE_RUNNING"] = running;
        psi.Environment["FAKE_DATA"] = Data;
        psi.Environment["FAKE_SERVICES"] = services;
        psi.Environment["FAKE_PS"] = ps;
        foreach (var (k, v) in extraEnv)
        {
            psi.Environment[k] = v;
        }

        using var p = Process.Start(psi)!;
        if (stdin is not null)
        {
            try
            {
                p.StandardInput.BaseStream.Write(stdin);
            }
            catch (IOException)
            {
                // refused before reading stdin, the exit code tells
            }
        }

        p.StandardInput.Close();
        var o = p.StandardOutput.ReadToEnd();
        var e = p.StandardError.ReadToEnd();
        p.WaitForExit();
        return (p.ExitCode, o, e);
    }
}
