using McWod.Core.Config;

namespace McWod.Core.Tests.Config;

public class ConfigMigratorTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-mig").FullName;

    public static IEnumerable<object[]> Released() =>
        Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Core", "Config", "Versions"), "v*.yml").Select(f => new object[] { f });

    public void Dispose()
    {
        Directory.Delete(_dir, true);
        GC.SuppressFinalize(this);
    }

    [Theory]
    [MemberData(nameof(Released))]
    public void EveryReleasedConfigLoads(string file)
    {
        var path = Write(File.ReadAllText(file));
        var cfg = ConfigLoader.Load(path, _ => null);
        Assert.Single(cfg.Servers);
        Assert.Equal(ConfigMigrator.Current, cfg.ConfigVersion);
        Assert.Equal(File.ReadAllText(file), File.ReadAllText(path));
    }

    [Fact]
    public void RootMigratesOnlyInMemory()
    {
        var path = Write("a: 1\n");
        var steps = new Dictionary<int, Func<string, string>> { [1] = t => t + "b: 2\n" };
        Assert.Equal("config_version: 2\na: 1\nb: 2\n", ConfigMigrator.Run(path, steps, 2, privileged: true));
        Assert.Equal("a: 1\n", File.ReadAllText(path));
        Assert.False(File.Exists(path + ".v1"));
    }

    [Fact]
    public void StepsRunInOrderWithCopy()
    {
        var path = Write("a: 1\n");
        var steps = new Dictionary<int, Func<string, string>>
        {
            [1] = t => t + "b: 2\n",
            [2] = t => t + "c: 3\n",
        };
        ConfigMigrator.Run(path, steps, 3);
        Assert.Equal("config_version: 3\na: 1\nb: 2\nc: 3\n", File.ReadAllText(path));
        Assert.Equal("a: 1\n", File.ReadAllText(path + ".v1"));
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path + ".v1"));
        }

        // a second old file never overwrites the first copy
        File.WriteAllText(path, "z: 1\n");
        ConfigMigrator.Run(path, steps, 3);
        Assert.Equal("a: 1\n", File.ReadAllText(path + ".v1"));
        Assert.Equal("z: 1\n", File.ReadAllText(path + ".v1.1"));
    }

    [Fact]
    public void FailingStepLeavesFile()
    {
        var path = Write("a: 1\n");
        var steps = new Dictionary<int, Func<string, string>>
        {
            [1] = t => t + "b: 2\n",
            [2] = _ => throw new InvalidOperationException("boom"),
        };
        var ex = Assert.Throws<ConfigException>(() => ConfigMigrator.Run(path, steps, 3));
        Assert.Contains("boom", ex.Message);
        Assert.Equal("a: 1\n", File.ReadAllText(path));
        Assert.False(File.Exists(path + ".v1"));
    }

    [Fact]
    public void NewerThanProgramIsRefusedUntouched()
    {
        var path = Write("config_version: 99\n");
        Assert.Throws<ConfigException>(() => ConfigLoader.Load(path, _ => null));
        Assert.Equal("config_version: 99\n", File.ReadAllText(path));
    }

    [Fact]
    public void UnknownKeyIsAnErrorNotDropped() =>
        Assert.Throws<ConfigException>(() => ConfigLoader.Parse("servers: []\nfuture_thing: 1\n", _ => null));

    private string Write(string text)
    {
        var p = Path.Combine(_dir, "config.yml");
        File.WriteAllText(p, text);
        return p;
    }
}
