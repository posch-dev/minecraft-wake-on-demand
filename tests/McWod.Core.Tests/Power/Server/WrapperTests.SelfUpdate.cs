using System.Security.Cryptography;

namespace McWod.Core.Tests.Power.Server;

// self-update from a file:// release, fake docker
public sealed partial class WrapperTests
{
    private const string NewCompose = "services:\n  minecraft:\n    image: new\n";

    [Fact]
    public void SelfUpdateSwapsScriptAndOwnComposeFile()
    {
        var w = Env("MC_BACKEND=docker\n");
        var cf = Path.Combine(dir, "docker-compose.yml");
        File.WriteAllText(cf, "services: {}\n");
        File.WriteAllText(Path.Combine(dir, ".mcwod-own"), $"compose {Cksum(cf)}\ndata\n");
        Release("1.2.0");
        Assert.Equal("0.0.0", Run("version", "false", w).Out.Trim());
        var (code, o, e) = Run("self-update 1.2.0", "false", w);
        Assert.True(code == 0, e);
        Assert.Contains("compose replaced", o, StringComparison.Ordinal);
        Assert.Equal("1.2.0", Run("version", "false", w).Out.Trim());
        Assert.False(File.Exists(w + ".old"));
        Assert.Equal(NewCompose, File.ReadAllText(cf));
        Assert.Equal("services: {}\n", File.ReadAllText(cf + ".old"));
        Assert.Equal($"compose {Cksum(cf)}\ndata\n", File.ReadAllText(Path.Combine(dir, ".mcwod-own")));
        Assert.Equal(0, Run("self-update 1.2.0", "false", w).Code);
    }

    [Fact]
    public void SelfUpdateKeepsComposeFileChangedByHand()
    {
        var w = Env("MC_BACKEND=docker\n");
        var cf = Path.Combine(dir, "docker-compose.yml");
        File.WriteAllText(cf, "services: {}\n");
        File.WriteAllText(Path.Combine(dir, ".mcwod-own"), $"compose {Cksum(cf)}\n");
        File.AppendAllText(cf, "# mine\n");
        Release("1.2.0");
        var (code, o, _) = Run("self-update 1.2.0", "false", w);
        Assert.Equal(0, code);
        Assert.Contains("compose kept", o, StringComparison.Ordinal);
        Assert.Equal("services: {}\n# mine\n", File.ReadAllText(cf));
        Assert.Equal("1.2.0", Run("version", "false", w).Out.Trim());
    }

    [Fact]
    public void SelfUpdateLeavesTheScriptOldWhenComposeFails()
    {
        var w = Env("MC_BACKEND=docker\n");
        var cf = Path.Combine(dir, "docker-compose.yml");
        File.WriteAllText(cf, "services: {}\n");
        File.WriteAllText(Path.Combine(dir, ".mcwod-own"), $"compose {Cksum(cf)}\n");
        Directory.CreateDirectory(cf + ".new");
        Release("1.2.0");
        Assert.NotEqual(0, Run("self-update 1.2.0", "false", w).Code);
        Assert.Equal("0.0.0", Run("version", "false", w).Out.Trim());

        // the next wake retries and finishes both
        File.SetUnixFileMode(cf + ".new", UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Directory.Delete(cf + ".new", true);
        Assert.Equal(0, Run("self-update 1.2.0", "false", w).Code);
        Assert.Equal("1.2.0", Run("version", "false", w).Out.Trim());
        Assert.Equal(NewCompose, File.ReadAllText(cf));
        Assert.Equal($"compose {Cksum(cf)}\n", File.ReadAllText(Path.Combine(dir, ".mcwod-own")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelfUpdateCutAroundTheComposeSwapFinishesItNextTime(bool swapped)
    {
        var w = Env("MC_BACKEND=docker\n");
        var cf = Path.Combine(dir, "docker-compose.yml");
        File.WriteAllText(cf, "services: {}\n");
        Release("1.2.0");
        var rel = Path.Combine(dir, "rel", "posch-dev", "minecraft-wake-on-demand", "releases", "download", "v1.2.0", "server-docker-compose.yml");

        // killed after the new sum was written, the file still the old one
        File.WriteAllText(Path.Combine(dir, ".mcwod-own"), $"compose {Cksum(cf)}\ncompose {Cksum(rel)}\n");
        if (swapped)
        {
            File.Copy(rel, cf, true);
        }

        var (code, o, e) = Run("self-update 1.2.0", "false", w);
        Assert.True(code == 0, e);
        Assert.Equal(!swapped, o.Contains("compose replaced", StringComparison.Ordinal));
        Assert.Equal(NewCompose, File.ReadAllText(cf));
        Assert.Equal($"compose {Cksum(cf)}\n", File.ReadAllText(Path.Combine(dir, ".mcwod-own")));
    }

    [Theory]
    [InlineData("checksum")]
    [InlineData("silent")]
    [InlineData("backup")]
    public void SelfUpdateFailureKeepsOldScript(string trouble)
    {
        var w = Env("MC_BACKEND=docker\n");
        var old = File.ReadAllText(w);
        Release("1.2.0", badSum: trouble == "checksum", silent: trouble == "silent");
        var (code, _, e) = Run("self-update 1.2.0", trouble == "backup" ? "running" : "false", w);
        Assert.Equal(1, code);
        Assert.Contains(trouble switch { "checksum" => "checksum", "silent" => "did not answer", _ => "backup is running" }, e, StringComparison.Ordinal);
        Assert.Equal(old, File.ReadAllText(w));
        Assert.False(File.Exists(w + ".old"));
        Assert.Empty(Directory.GetDirectories(dir, ".update.*"));
    }

    [Theory]
    [InlineData("self-update 0.0.0")]
    [InlineData("self-update 1.2")]
    [InlineData("self-update 01.2.0")]
    [InlineData("self-update 1.2.0;id")]
    [InlineData("self-update ../1.2.0")]
    [InlineData("self-update")]
    public void SelfUpdateRejectsBadVersions(string cmd)
    {
        FakesFirst();
        Assert.Equal(2, Run(cmd, "false", Env("MC_BACKEND=docker\n")).Code);
    }

    [Fact]
    public void SelfUpdateNeverGoesBack()
    {
        var w = Env("MC_BACKEND=docker\n");
        File.WriteAllText(w, File.ReadAllText(w).Replace("\nversion=0.0.0\n", "\nversion=1.10.0\n", StringComparison.Ordinal));
        var (code, _, e) = Run("self-update 1.9.9", "false", w);
        Assert.Equal(2, code);
        Assert.Contains("older", e, StringComparison.Ordinal);
    }

    private static string Cksum(string path)
    {
        var psi = new System.Diagnostics.ProcessStartInfo("sh", ["-c", "cksum < \"$0\"", path]) { RedirectStandardOutput = true };
        using var p = System.Diagnostics.Process.Start(psi)!;
        var o = p.StandardOutput.ReadToEnd().Trim();
        p.WaitForExit();
        return o;
    }

    // never the real docker or systemctl
    private void FakesFirst()
    {
        var psi = new System.Diagnostics.ProcessStartInfo("sh", ["-c", "command -v docker; command -v systemctl"]) { RedirectStandardOutput = true };
        psi.Environment["PATH"] = dir + ":" + Environment.GetEnvironmentVariable("PATH");
        using var p = System.Diagnostics.Process.Start(psi)!;
        var found = p.StandardOutput.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        p.WaitForExit();
        Assert.Equal([Path.Combine(dir, "docker"), Path.Combine(dir, "systemctl")], found);
    }

    // release v<version> under a file:// base, what the wrapper downloads
    private void Release(string version, bool badSum = false, bool silent = false)
    {
        FakesFirst();
        var root = Path.Combine(dir, "rel");
        var r = Path.Combine(root, "posch-dev", "minecraft-wake-on-demand", "releases", "download", "v" + version);
        Directory.CreateDirectory(r);
        var script = File.ReadAllText(ScriptPath()).Replace("\nversion=0.0.0\n", $"\nversion={version}\n", StringComparison.Ordinal);
        if (silent)
        {
            script = script.Replace("\nset -eu\n", "\nset -eu\nexit 3\n", StringComparison.Ordinal);
        }

        File.WriteAllText(Path.Combine(r, "mcwod-wrapper.sh"), script);
        File.WriteAllText(Path.Combine(r, "server-docker-compose.yml"), NewCompose);
        string Sum(string f) => badSum && f == "mcwod-wrapper.sh" ? new string('0', 64) : Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(Path.Combine(r, f))));
        File.WriteAllText(Path.Combine(r, "checksums.txt"), $"{Sum("mcwod-wrapper.sh")}  mcwod-wrapper.sh\n{Sum("server-docker-compose.yml")}  server-docker-compose.yml\n");
        extraEnv["MCWOD_DOWNLOAD_BASE"] = "file://" + root;
    }
}
