using System.Diagnostics;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using McWod.Core.Tests;
using McWod.Host.Install;

namespace McWod.Core.Tests.Host.Install;

// deploy/mcwod-helper.sh in a temp root, every command that would touch the host is a fake
[UnsupportedOSPlatform("windows")]
public sealed class HelperScriptTests : IDisposable
{
    private const string Fake = """
        #!/bin/sh
        echo "${0##*/} $*" >>"$FAKE_LOG"
        case "${0##*/} $*" in
        "getent passwd mcwod") echo "mcwod:x:990:990::$FAKE_HOME:/usr/sbin/nologin" ;;
        "runuser -u mcwod -- "*) shift 3; exec "$@" ;;
        "od "*) echo " 62" ;;
        "mcwod version") echo "McWOD $V+abc" ;;
        "docker image ls"*) echo ghcr.io/posch-dev/minecraft-wake-on-demand:1.0.0 ;;
        "$FAKE_FAIL") exit 1 ;;
        esac
        """;

    private readonly string _tmp = Directory.CreateTempSubdirectory("mcwod-helper").FullName;
    private readonly string _root;
    private readonly string _script;
    private string _fail = "-";
    private string _home;

    public HelperScriptTests()
    {
        _root = Path.Combine(_tmp, "root");
        _home = State;
        foreach (var d in new[] { State, Docker + "/data", Units, _root + "/usr/local/lib", _root + "/usr/local/bin", _tmp + "/bin" })
        {
            Directory.CreateDirectory(d);
        }

        foreach (var n in new[] { "systemctl", "docker", "getent", "userdel", "runuser", "od", "sync" })
        {
            File.WriteAllText($"{_tmp}/bin/{n}", Fake);
            File.SetUnixFileMode($"{_tmp}/bin/{n}", UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }

        _script = _root + "/usr/local/lib/mcwod-helper.sh";
        using var s = typeof(McWod.Host.Install.Installer).Assembly.GetManifestResourceStream("mcwod-helper.sh")!;
        using (var f = File.Create(_script))
        {
            s.CopyTo(f);
        }

        File.WriteAllText(Units + "/mcwod.service", "x");
        File.WriteAllText(State + "/config.yml", "x");
        File.WriteAllText(_tmp + "/outside", "uninstall");
        File.CreateSymbolicLink(Link, Docker + "/mcwod");
        File.WriteAllText(Bin, Binary("1.0.0"));
        File.SetUnixFileMode(Bin, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Assert.Equal(0, Run("install"));
        Assert.Equal($"{_tmp}/bin/docker\n{_tmp}/bin/systemctl\n{_tmp}/bin/runuser\n", Shell("for c in docker systemctl runuser; do command -v $c; done"));
    }

    private string State => _root + "/var/lib/mcwod";

    private string Docker => _root + "/opt/mcwod";

    private string Units => _root + "/etc/systemd/system";

    private string Link => _root + "/usr/local/bin/mcwod";

    private string Request => State + "/.helper-request";

    private string Log => File.ReadAllText(_tmp + "/log");

    private string Bin => Docker + "/mcwod";

    private string Compose => Docker + "/docker-compose.yml";

    private string Result => File.ReadAllText(State + "/.update-result");

    public void Dispose() => Directory.Delete(_tmp, true);

    [Fact]
    public void UnitWatchesBothFolders()
    {
        var unit = File.ReadAllLines(Units + "/mcwod-helper.path");
        Assert.Contains("PathExists=" + Request, unit);
        Assert.Contains("PathExists=" + Docker + "/data/.helper-request", unit);
        Assert.Contains("ExecStart=/bin/sh " + _script + " run", File.ReadAllLines(Units + "/mcwod-helper.service"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("uninstall /etc")]
    [InlineData("Uninstall")]
    [InlineData("$(uninstall)")]
    [InlineData("uninstall\nuninstall")]
    [InlineData("update ../1.1.0")]
    [InlineData("update 1.1")]
    [InlineData("update 1..1.0")]
    [InlineData("update 1.1.0 x")]
    [InlineData("update 1.1.0\nuninstall")]
    public void AnythingElseIsIgnoredAndDropped(string text)
    {
        File.WriteAllText(Request, text);
        Assert.Equal(0, Run("run"));
        Untouched();
    }

    [Fact]
    public void LinkPipeAndFolderAreNoRequest()
    {
        File.CreateSymbolicLink(Request, _tmp + "/outside");
        Assert.Equal(0, Run("run"));
        Untouched();
        Assert.True(File.Exists(_tmp + "/outside"));

        using (var p = Process.Start("mkfifo", [Request]))
        {
            p.WaitForExit();
        }

        Assert.Equal(0, Run("run"));
        Untouched();

        Directory.CreateDirectory(Request + "/x");
        Assert.Equal(0, Run("run"));
        Untouched();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RequestRemovesEverythingAndItself(bool docker)
    {
        if (docker)
        {
            File.Delete(Units + "/mcwod.service");
            File.WriteAllText(Docker + "/docker-compose.yml", "x");
            _home = Docker + "/data";
        }

        File.WriteAllText(Bin + ".old", "x");
        File.WriteAllText(docker ? Docker + "/data/.helper-request" : Request, "uninstall");
        Assert.Equal(0, Run("run"));
        Assert.Empty(Directory.GetFileSystemEntries(_root, "*mcwod*", SearchOption.AllDirectories));
        Assert.Contains("userdel mcwod\n", Log, StringComparison.Ordinal);
        Assert.Equal(docker, Log.Contains("docker compose down\ndocker image ls", StringComparison.Ordinal));
        Assert.Equal(docker, Log.Contains("docker image rm ghcr.io/posch-dev/minecraft-wake-on-demand:1.0.0\n", StringComparison.Ordinal));
        Assert.Equal(!docker, Log.Contains("systemctl disable --now mcwod\n", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("systemctl disable --now mcwod")]
    [InlineData("docker compose down")]
    public void NothingIsDeletedWhenMcwodDoesNotStop(string fail)
    {
        File.WriteAllText(Docker + "/docker-compose.yml", "x");
        File.WriteAllText(Request, "uninstall");
        _fail = fail;
        Assert.Equal(1, Run("run"));
        Untouched();
    }

    [Fact]
    public void ForeignUserAndLinkStay()
    {
        _home = "/home/mcwod";
        File.Delete(Link);
        File.CreateSymbolicLink(Link, "/somewhere/else");
        File.WriteAllText(Request, "uninstall");
        Assert.Equal(0, Run("run"));
        Assert.DoesNotContain("userdel", Log, StringComparison.Ordinal);
        Assert.Equal("/somewhere/else", new FileInfo(Link).LinkTarget);
    }

    [Fact]
    public void UpdateSwapsKeepsTheOldAndRenewsUnits()
    {
        Release();
        File.WriteAllText(Request, "update 1.1.0");
        Assert.Equal(0, Run("run"));
        Assert.Equal(File.ReadAllText(_tmp + "/rel/posch-dev/minecraft-wake-on-demand/releases/download/v1.1.0/mcwod_linux_x64"), File.ReadAllText(Bin));
        Assert.Equal(Binary("1.0.0"), File.ReadAllText(Bin + ".old"));
        Assert.Contains("mcwod install\n", Log, StringComparison.Ordinal);
        Assert.InRange(Log.IndexOf("sync \n", StringComparison.Ordinal), 0, Log.IndexOf("mcwod install\n", StringComparison.Ordinal));
        Assert.Contains("runuser -u mcwod -- env MCWOD_CONFIG=" + State + "/config.yml " + Bin + " status\n", Log, StringComparison.Ordinal);
        Assert.Contains("\"from\":\"1.0.0\",\"result\":\"updated\"", Result, StringComparison.Ordinal);
        Assert.False(File.Exists(State + "/config.yml.pre-update"));
        Assert.False(File.Exists(Request) || File.Exists(Docker + "/.update-running"));
    }

    [Theory]
    [InlineData("1.0.0", false, "not newer")]
    [InlineData("0.9.0", false, "not newer")]
    [InlineData("1.1.0", true, "checksum failed")]
    public void UpdateRefusesOlderAndUnchecked(string version, bool tamper, string reason)
    {
        Release();
        if (tamper)
        {
            File.AppendAllText(_tmp + "/rel/posch-dev/minecraft-wake-on-demand/releases/download/v1.1.0/mcwod_linux_x64", "x");
        }

        Assert.Equal(1, Run("update", version));
        Assert.Equal(Binary("1.0.0"), File.ReadAllText(Bin));
        Assert.DoesNotContain("mcwod install", Log, StringComparison.Ordinal);
        Assert.Contains(reason, Result, StringComparison.Ordinal);
    }

    [Fact]
    public void BrokenUpdateBringsBackOldVersionAndConfig()
    {
        Release();
        _fail = "mcwod status";
        Assert.Equal(1, Run("update", "1.1.0"));
        Assert.Equal(Binary("1.0.0"), File.ReadAllText(Bin));
        Assert.Equal("x", File.ReadAllText(State + "/config.yml"));
        Assert.False(File.Exists(State + "/config.yml.pre-update"));
        Assert.Equal("x", File.ReadAllText(State + "/config.yml.v1"));
        Assert.Contains("systemctl stop mcwod\n", Log, StringComparison.Ordinal);
        Assert.Contains("\"result\":\"rolled_back\",\"reason\":\"did not start\"", Result, StringComparison.Ordinal);
        Assert.False(File.Exists(Docker + "/.update-running"));
    }

    [Fact]
    public void FailedRollbackSaysSoAndTriesAgainAtNextStart()
    {
        Release();
        _fail = "mcwod status";
        foreach (var n in new[] { "cp", "ln" })
        {
            // a full disk: only putting back the old binary fails
            File.WriteAllText($"{_tmp}/bin/{n}", $"#!/bin/sh\ncase \"$*\" in *mcwod.old*mcwod.new*) exit 1 ;; esac\nexec /usr/bin/{n} \"$@\"\n");
            File.SetUnixFileMode($"{_tmp}/bin/{n}", UnixFileMode.UserRead | UnixFileMode.UserExecute);
        }

        Assert.Equal(1, Run("update", "1.1.0"));
        Assert.Contains("\"result\":\"rollback_failed\"", Result, StringComparison.Ordinal);
        Assert.True(File.Exists(Docker + "/.update-running"));
        File.Delete(_tmp + "/bin/cp");
        File.Delete(_tmp + "/bin/ln");
        Assert.Equal(0, Run("run"));
        Assert.Equal(Binary("1.0.0"), File.ReadAllText(Bin));
        Assert.Contains("\"result\":\"rolled_back\",\"reason\":\"interrupted\"", Result, StringComparison.Ordinal);
        Assert.False(File.Exists(Docker + "/.update-running"));
    }

    [Fact]
    public void SwapCutByPowerLossIsUndoneAtNextStart()
    {
        File.WriteAllText(Bin + ".old", Binary("1.0.0"));
        File.WriteAllText(Docker + "/.update-running", "1.0.0 1.1.0\n");
        File.WriteAllText(Bin, "half");
        File.WriteAllText(State + "/config.yml", "migrated");
        File.WriteAllText(State + "/config.yml.pre-update", "before");
        Assert.Contains("PathExists=" + Docker + "/.update-running", File.ReadAllLines(Units + "/mcwod-helper.path"));
        Assert.Equal(0, Run("run"));
        Assert.Equal(Binary("1.0.0"), File.ReadAllText(Bin));
        Assert.Contains("\"version\":\"1.1.0\",\"from\":\"1.0.0\",\"result\":\"rolled_back\",\"reason\":\"interrupted\"", Result, StringComparison.Ordinal);
        Assert.Equal("before", File.ReadAllText(State + "/config.yml"));
    }

    [Fact]
    public void TwoUpdatesAtOnceSwapOnlyOnce()
    {
        Release();
        File.WriteAllText(Request, "update 1.1.0");
        Shell($"sh {_script} run & sh {_script} update 1.1.0; wait");
        Assert.Single(Log.Split('\n'), l => l == "mcwod install");
        Assert.Contains("not newer", Result, StringComparison.Ordinal);
        Assert.Equal("x", File.ReadAllText(State + "/config.yml.v1"));
    }

    [Theory]
    [InlineData("-", "updated")]
    [InlineData("docker pull ghcr.io/posch-dev/minecraft-wake-on-demand:1.1.0", "image pull failed")]
    [InlineData("docker compose exec -T mcwod mcwod status", "rolled_back")]
    public void DockerUpdateWritesOnlyTheImageLine(string fail, string outcome)
    {
        Release();
        _home = Docker + "/data";
        var before = "services:\n  mcwod:\n    image: ghcr.io/posch-dev/minecraft-wake-on-demand:1.0.0\n    user: \"990:990\"\n";
        File.WriteAllText(Compose, before);
        File.WriteAllText(Docker + "/data/.helper-request", "update 1.1.0");
        _fail = fail;
        Assert.Equal(outcome == "updated" ? 0 : 1, Run("run"));
        var result = File.ReadAllText(Docker + "/data/.update-result");
        Assert.Contains(outcome, result, StringComparison.Ordinal);
        Assert.Equal(outcome == "updated" ? before.Replace(":1.0.0", ":1.1.0", StringComparison.Ordinal) : before, File.ReadAllText(Compose));
        Assert.Equal(outcome == "updated", File.ReadAllText(_script).EndsWith("# v1.1.0\n", StringComparison.Ordinal));
        if (outcome == "updated")
        {
            Assert.InRange(Log.IndexOf("sync \n", StringComparison.Ordinal), 0, Log.IndexOf("docker compose up -d\n", StringComparison.Ordinal));
            Assert.Contains("docker-compose.yml lacks: restart", result, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ReinstallDropsAnOldRequest()
    {
        File.WriteAllText(Request, "uninstall");
        Assert.Equal(0, Run("install"));
        Untouched();
    }

    private static string Binary(string version) => $"#!/bin/sh\nV={version}\n{Fake[10..]}";

    private void Untouched()
    {
        Assert.False(Path.Exists(Request) || new FileInfo(Request).LinkTarget is not null);
        Assert.True(File.Exists(State + "/config.yml"));
        Assert.True(File.Exists(Units + "/mcwod.service"));
        Assert.True(File.Exists(_script));
        Assert.DoesNotContain("userdel", Log, StringComparison.Ordinal);
    }

    // fake release v1.1.0: binary, helper, compose example, checksums; the new binary migrates the config on install
    private void Release()
    {
        var dir = Directory.CreateDirectory(_tmp + "/rel/posch-dev/minecraft-wake-on-demand/releases/download/v1.1.0").FullName;
        var files = new Dictionary<string, string>
        {
            ["mcwod_linux_x64"] = Binary("1.1.0").Replace("V=1.1.0\n", "V=1.1.0\n[ \"$1\" != install ] || [ -e \"$FAKE_DATA/config.yml.v1\" ] || { cp \"$FAKE_DATA/config.yml\" \"$FAKE_DATA/config.yml.v1\"; echo new >\"$FAKE_DATA/config.yml\"; touch -d 2000-01-01 \"$FAKE_DATA\"/config.yml*; sleep 1; }\n", StringComparison.Ordinal),
            ["mcwod-helper.sh"] = File.ReadAllText(_script) + "# v1.1.0\n",
            ["docker-compose.example.yml"] = "services:\n  mcwod:\n    image: x\n    user: \"1000:1000\"\n    restart: unless-stopped\n",
        };
        var sums = new StringBuilder();
        foreach (var (name, text) in files)
        {
            File.WriteAllText(Path.Combine(dir, name), text);
            sums.Append(Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))).Append("  ").Append(name).Append('\n');
        }

        File.WriteAllText(Path.Combine(dir, "checksums.txt"), sums.ToString());
        File.WriteAllText(State + "/config.yml.v0", "old copy");
    }

    private int Run(params string[] args) => Start([_script, .. args]).ExitCode;

    // the helper never sees the real docker or systemctl
    private string Shell(string command) => Start(["-c", command]).Output;

    private (int ExitCode, string Output) Start(string[] args)
    {
        var psi = new ProcessStartInfo("/bin/sh", args) { RedirectStandardOutput = true, RedirectStandardError = true };
        psi.Environment["MCWOD_ROOT"] = _root;
        psi.Environment.Remove("MCWOD_DOCKER_DIR");
        psi.Environment["PATH"] = _tmp + "/bin:/usr/bin:/bin";
        psi.Environment["FAKE_LOG"] = _tmp + "/log";
        psi.Environment["FAKE_HOME"] = _home;
        psi.Environment["FAKE_FAIL"] = _fail;
        psi.Environment["FAKE_DATA"] = State;
        psi.Environment["MCWOD_DOWNLOAD_BASE"] = "file://" + _tmp + "/rel";
        psi.Environment["MCWOD_UPDATE_WAIT"] = "2";
        using var p = Process.Start(psi)!;
        var err = p.StandardError.ReadToEndAsync();
        var output = p.StandardOutput.ReadToEnd();
        Assert.True(p.WaitForExit(20000), "hangs");
        err.Wait();
        return (p.ExitCode, output);
    }
}
