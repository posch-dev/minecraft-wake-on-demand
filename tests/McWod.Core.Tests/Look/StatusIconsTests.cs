using McWod.Core.Config;
using McWod.Core.Look;
using McWod.Look;

namespace McWod.Core.Tests.Look;

public sealed class StatusIconsTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"mcwod-icon-{Guid.NewGuid():N}.png");

    public void Dispose() => File.Delete(_file);

    [Fact]
    public void NoFileNoIcon()
    {
        var icons = new StatusIcons();
        Assert.Null(icons.Get(new LookConfig(), IconState.Asleep));
        Assert.Null(icons.Get(new LookConfig { Icon = _file }, IconState.Asleep));
    }

    [Fact]
    public void BadgeFollowsStateAndSwitch()
    {
        File.WriteAllBytes(_file, TestPng.Solid(64));
        var icons = new StatusIcons();
        var look = new LookConfig { Icon = _file };
        var asleep = icons.Get(look, IconState.Asleep);
        Assert.StartsWith("data:image/png;base64,", asleep, StringComparison.Ordinal);
        Assert.NotEqual(asleep, icons.Get(look, IconState.Waking));
        Assert.Equal(asleep, icons.Get(look, IconState.Asleep));

        look.Badge = "none";
        var plain = icons.Get(look, IconState.Asleep);
        Assert.NotEqual(asleep, plain);
        Assert.Equal(plain, icons.Get(look, IconState.Waking));
    }

    [Fact]
    public void StateImageHasNoBadgeAndMasterKeepsIt()
    {
        var own = _file + ".asleep.png";
        try
        {
            File.WriteAllBytes(_file, TestPng.Solid(64));
            File.WriteAllBytes(own, TestPng.Solid(64));
            var icons = new StatusIcons();
            var plain = icons.Get(new LookConfig { Icon = _file, Badge = "none" }, IconState.Asleep);
            var look = new LookConfig { Icon = _file, IconAsleep = own };
            Assert.Equal(plain, icons.Get(look, IconState.Asleep));
            Assert.NotEqual(plain, icons.Get(look, IconState.Waking));
            look.IconAsleep = _file + ".missing";
            Assert.NotEqual(plain, icons.Get(look, IconState.Asleep));
        }
        finally
        {
            File.Delete(own);
        }
    }

    [Fact]
    public void WorldSourceScalesTheItemAndFallsBackWhileMissing()
    {
        File.WriteAllBytes(_file, TestPng.Solid(16));
        string? item = null;
        var icons = new StatusIcons { WorldFile = () => item };
        var look = new LookConfig { IconSource = "world", Badge = "none" };
        Assert.Null(icons.Get(look, IconState.Asleep));
        item = _file;
        Assert.NotNull(icons.Get(look, IconState.Asleep));
        Assert.Equal("default", new LookConfig().EffectiveIconSource());
        Assert.Equal("custom", new LookConfig { Icon = "x.png" }.EffectiveIconSource());
    }

    [Fact]
    public void ChangedFileIsPickedUp()
    {
        File.WriteAllBytes(_file, TestPng.Solid(64));
        var icons = new StatusIcons();
        var look = new LookConfig { Icon = _file, Badge = "none" };
        var before = icons.Get(look, IconState.Asleep);
        File.WriteAllBytes(_file, TestPng.Solid(8)[..30]);
        File.SetLastWriteTimeUtc(_file, DateTime.UtcNow.AddMinutes(1));
        Assert.NotNull(before);
        Assert.Null(icons.Get(look, IconState.Asleep));
    }
}
