using McWod.Core.Logging;

namespace McWod.Core.Tests.Logging;

public sealed class RotatingFileTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-log").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void RotatesAndKeepsOnlyN()
    {
        var path = Path.Combine(_dir, "mcwod.log");
        using (var f = new RotatingFile(path, 20, 2))
        {
            foreach (var l in new[] { "aaaaaaaaaaaa", "bbbbbbbbbbbb", "cccccccccccc", "dddddddddddd" })
            {
                f.WriteLine(l);
            }
        }

        Assert.Equal("dddddddddddd", File.ReadAllText(path).Trim());
        Assert.Equal("cccccccccccc", File.ReadAllText(path + ".1").Trim());
        Assert.Equal("bbbbbbbbbbbb", File.ReadAllText(path + ".2").Trim());
        Assert.False(File.Exists(path + ".3"));
    }

    [Fact]
    public void TryCreateReportsUnopenablePath()
    {
        Assert.Null(RotatingFile.TryCreate(Path.Combine(_dir, "no", "such", "x.log"), 100, 1, out var error));
        Assert.False(string.IsNullOrEmpty(error));
        using var ok = RotatingFile.TryCreate(Path.Combine(_dir, "x.log"), 100, 1, out error);
        Assert.NotNull(ok);
        Assert.Null(error);
    }

    [Fact]
    public void KeepZeroTruncates()
    {
        var path = Path.Combine(_dir, "mcwod.log");
        using (var f = new RotatingFile(path, 20, 0))
        {
            f.WriteLine("aaaaaaaaaaaa");
            f.WriteLine("bbbbbbbbbbbb");
        }

        Assert.Equal("bbbbbbbbbbbb", File.ReadAllText(path).Trim());
        Assert.False(File.Exists(path + ".1"));
    }
}
