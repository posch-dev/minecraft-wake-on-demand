using System.Runtime.Versioning;

namespace McWod.Core.Tests.Power.Server;

[UnsupportedOSPlatform("windows")]
public sealed partial class WrapperTests
{
    [Theory]
    [InlineData("26.3", "26", "java26")]
    [InlineData("26.3", "25", "java25")]
    [InlineData("1.20.4", "26", "java26")]
    [InlineData("1.20.4", "21", "java17")]
    [InlineData("1.20.4", "", "java17")]
    [InlineData("1.20.4", "x", "java17")]
    public void StartTakesTheJavaMcwodSaved(string version, string java, string tag)
    {
        Run("start", "true", Env($"MC_BACKEND=compose\nMC_VERSION={version}\nMC_JAVA={java}\n"));
        Assert.Equal(tag, File.ReadAllText(Path.Combine(dir, "log.java")).Trim());
    }

    [Theory]
    [InlineData("systemd")]
    [InlineData("custom")]
    public void OtherBackendsAreRefused(string backend)
    {
        var (code, _, err) = Run("status", "false", Env($"MC_BACKEND={backend}\n"));
        Assert.Equal(1, code);
        Assert.Contains("unknown MC_BACKEND", err, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("27", "java27")]
    [InlineData("21", "java25")]
    [InlineData("", "java25")]
    public void LatestAsksMojangAtStart(string mojang, string tag)
    {
        extraEnv["FAKE_JAVA"] = mojang;
        Run("start", "true", Env("MC_BACKEND=compose\nMC_VERSION=LATEST\nMC_JAVA=21\n"));
        Assert.Equal(tag, File.ReadAllText(Path.Combine(dir, "log.java")).Trim());
    }

    [Fact]
    public void SetVersionWritesItsJavaAndClearsTheOld()
    {
        var w = Env("MC_BACKEND=compose\nMC_JAVA=26\n");
        Assert.Equal(0, Run("set-version 26.3 27", "false", w).Code);
        Assert.Contains("MC_VERSION=26.3\n", File.ReadAllText(Path.Combine(dir, ".env")), StringComparison.Ordinal);
        Assert.Contains("MC_JAVA=27\n", File.ReadAllText(Path.Combine(dir, ".env")), StringComparison.Ordinal);
        Assert.Equal(0, Run("set-version 1.21.4", "false", w).Code);
        Assert.Contains("MC_VERSION=1.21.4\n", File.ReadAllText(Path.Combine(dir, ".env")), StringComparison.Ordinal);
        Assert.Contains("MC_JAVA=\n", File.ReadAllText(Path.Combine(dir, ".env")), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("set-version 26.3 2x")]
    [InlineData("set-version 26.3 123")]
    [InlineData("set-version 26.3 21 21")]
    [InlineData("world-select b mc-version=26.3 mc-java=2x")]
    public void JavaIsOnlyANumber(string cmd)
    {
        var (code, _, err) = Run(cmd, "false", Env("MC_BACKEND=compose\n"));
        Assert.Equal(2, code);
        Assert.StartsWith("mcwod:", err, StringComparison.Ordinal);
    }

    [Fact]
    public void WorldSelectSavesTheJavaOfItsVersion()
    {
        Directory.CreateDirectory(Path.Combine(Data, "b"));
        File.WriteAllText(Path.Combine(Data, "b", "level.dat"), "x");
        var w = Env("MC_BACKEND=compose\nMC_JAVA=26\n");
        Assert.Equal(0, Run("world-select b mc-version=26.3 mc-java=27", "false", w).Code);
        Assert.Contains("MC_JAVA=27", File.ReadAllText(Path.Combine(dir, ".env")), StringComparison.Ordinal);
        Assert.Equal(0, Run("world-select b mc-version=1.21.4", "false", w).Code);
        Assert.DoesNotContain("MC_JAVA=27", File.ReadAllText(Path.Combine(dir, ".env")), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("1.21.4", "21", "2026.11.0-java21")]
    [InlineData("26.3", "25", "2026.11.0-java25")]
    [InlineData("26.3", "26", "java26")]
    public void ImageIsPinnedUpToJava25ThenRolling(string version, string java, string image)
    {
        Run("start", "true", Env($"MC_BACKEND=compose\nMC_VERSION={version}\nMC_JAVA={java}\n"));
        Assert.Equal(image, File.ReadAllText(Path.Combine(dir, "log.image")).Trim());
    }

    [Fact]
    public void MissingImageStopsTheStartInPlainWords()
    {
        extraEnv["FAKE_NOIMAGE"] = "1";
        var (code, _, err) = Run("start", "true", Env("MC_BACKEND=compose\nMC_VERSION=26.3\nMC_JAVA=26\n"));
        Assert.Equal(1, code);
        Assert.Contains("Minecraft 26.3 needs Java 26, its server image is not there yet", err, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingImageLeavesTheSettingsAlone()
    {
        extraEnv["FAKE_NOIMAGE"] = "1";
        Directory.CreateDirectory(Path.Combine(Data, "b"));
        File.WriteAllText(Path.Combine(Data, "b", "level.dat"), "x");
        var env = "MC_BACKEND=compose\nMC_VERSION=1.21.4\nMC_JAVA=21\n";
        var w = Env(env);
        Assert.Equal(1, Run("set-version 26.3 26", "false", w).Code);
        Assert.Equal(1, Run("world-select b mc-version=26.3 mc-java=26", "false", w).Code);
        Assert.Equal(env, File.ReadAllText(Path.Combine(dir, ".env")));
        Assert.Equal(0, Run("set-version 26.3 25", "false", w).Code);
    }

    [Fact]
    public void LocalImageStartsWithoutTheRegistry()
    {
        extraEnv["FAKE_NOIMAGE"] = "net";
        extraEnv["FAKE_LOCAL"] = "1";
        Assert.Equal(0, Run("start", "true", Env("MC_BACKEND=compose\nMC_VERSION=26.3\nMC_JAVA=26\n")).Code);
        Assert.Equal("java26", File.ReadAllText(Path.Combine(dir, "log.image")).Trim());
    }

    [Fact]
    public void UnreachableRegistryIsNotCalledAMissingImage()
    {
        extraEnv["FAKE_NOIMAGE"] = "net";
        var (code, _, err) = Run("start", "true", Env("MC_BACKEND=compose\nMC_VERSION=26.3\nMC_JAVA=26\n"));
        Assert.Equal(1, code);
        Assert.Contains("registry cannot be reached", err, StringComparison.Ordinal);
    }

    [Fact]
    public void LatestWithoutMojangKeepsTheLastJavaAndAnswerIsSaved()
    {
        Run("start", "true", Env("MC_BACKEND=compose\nMC_VERSION=LATEST\nMC_JAVA=26\n"));
        Assert.Equal("java26", File.ReadAllText(Path.Combine(dir, "log.java")).Trim());
        extraEnv["FAKE_JAVA"] = "27";
        Run("start", "true", Env("MC_BACKEND=compose\nMC_VERSION=LATEST\nMC_JAVA=26\n"));
        Assert.Contains("MC_JAVA=27", File.ReadAllText(Path.Combine(dir, ".env")), StringComparison.Ordinal);
    }
}
