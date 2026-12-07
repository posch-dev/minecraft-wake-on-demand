using System.Buffers.Binary;
using McWod.Core.Config;
using McWod.Core.Look;
using McWod.Look;

namespace McWod.Core.Tests.Look;

public class IconImageTests
{
    [Fact]
    public void AnySizeBecomes64()
    {
        var icon = IconImage.TryLoad(TestPng.Solid(16));
        Assert.NotNull(icon);
        Assert.Equal(64 * 64 * 4, icon.Rgba.Length);
        Assert.Equal(200, icon.Rgba[1]);
    }

    [Fact]
    public void ShrinkingAveragesTheTwoByTwoBlock()
    {
        // left pixel of every pair black, right one white: nearest would give 0, the average 128
        var icon = IconImage.TryLoad(TestPng.Of(128, (x, _) => x % 2 == 0 ? ((byte)0, (byte)0, (byte)0, (byte)255) : ((byte)255, (byte)255, (byte)255, (byte)255)))!;
        Assert.Equal([128, 128, 128, 255], icon.Rgba[..4]);
    }

    [Fact]
    public void ShrinkingWeighsColourByAlpha()
    {
        // opaque red next to a clear pixel: stays red, alpha halves
        var icon = IconImage.TryLoad(TestPng.Of(128, (x, _) => x % 2 == 0 ? ((byte)255, (byte)0, (byte)0, (byte)255) : ((byte)0, (byte)0, (byte)255, (byte)0)))!;
        Assert.Equal([255, 0, 0, 128], icon.Rgba[..4]);
    }

    [Fact]
    public void GarbageAndTruncatedGiveNull()
    {
        Assert.Null(IconImage.TryLoad([1, 2, 3, 4]));
        Assert.Null(IconImage.TryLoad(TestPng.Solid(64)[..40]));
        Assert.Null(IconImage.TryLoadFile(Path.Combine(Path.GetTempPath(), "mcwod-no-such-icon.png")));
    }

    [Fact]
    public void ExactAcceptsPngAndJpg()
    {
        foreach (var bytes in new[] { TestPng.Solid(64), TestJpg.Solid(64) })
        {
            var icon = IconImage.TryLoadExact(bytes, out var error);
            Assert.True(icon is not null, error);
            Assert.InRange(icon.Rgba[1], 190, 210);
        }
    }

    [Fact]
    public void ExactBytesTakeA64PngAndExplainTheRest()
    {
        Assert.NotNull(IconImage.TryLoadExact(TestPng.Solid(64), out var none));
        Assert.Empty(none);
        Assert.Null(IconImage.TryLoadExact(TestPng.Solid(32), out var size));
        Assert.Equal("The image is 32x32, the icon must be 64x64.", size);
        Assert.Null(IconImage.TryLoadExact([1, 2, 3, 4, 5, 6, 7, 8], out var junk));
        Assert.Contains("not a readable", junk, StringComparison.Ordinal);
    }

    [Fact]
    public void ExactRefusesAHugeClaimedSizeBeforeDecoding()
    {
        var png = TestPng.Solid(64);
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(16), 16000);
        BinaryPrimitives.WriteInt32BigEndian(png.AsSpan(20), 16000);
        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Null(IconImage.TryLoadExact(png, out var error));
        Assert.Equal("The image is 16000x16000, the icon must be 64x64.", error);
        Assert.InRange(GC.GetAllocatedBytesForCurrentThread() - before, 0, 1024 * 1024);
    }

    [Theory]
    [InlineData("top-left", 13, 6)]
    [InlineData("top-right", 51, 6)]
    [InlineData("bottom-left", 13, 46)]
    [InlineData("bottom-right", 51, 46)]
    public void BadgeSitsInItsCorner(string corner, int x, int y)
    {
        var plain = IconImage.TryLoad(TestPng.Solid(64))!;
        var badged = plain.WithBadge(IconState.Asleep, Look(corner));
        var at = ((y * 64) + x) * 4;
        Assert.NotEqual(plain.Rgba[at], badged.Rgba[at]);

        Assert.Equal(10, plain.Rgba[at]);
    }

    [Fact]
    public void ZzzAndBangPixelsAndPlainOnline()
    {
        var plain = IconImage.TryLoad(TestPng.Solid(64))!;
        var z = plain.WithBadge(IconState.Asleep, Look("top-left")).Rgba;
        var bang = plain.WithBadge(IconState.Waking, Look("top-left")).Rgba;
        int R(byte[] p, int x, int y) => p[((y * 64) + x) * 4];
        Assert.Equal(60, R(z, 12, 9)); // Z bar, blue
        Assert.Equal(255, R(z, 13, 6));
        Assert.Equal(220, R(bang, 12, 7)); // bang stem, red
        Assert.Equal(0, R(bang, 10, 7));
        Assert.Equal(0, R(z, 12, 8));
        Assert.Equal(24, R(z, 13, 4));
        Assert.Equal(plain.Rgba, plain.WithBadge(IconState.Online, Look("top-left")).Rgba);
    }

    [Fact]
    public void StatesLookDifferent()
    {
        var plain = IconImage.TryLoad(TestPng.Solid(64))!;
        var all = Enum.GetValues<IconState>().Select(s => Convert.ToBase64String(plain.WithBadge(s, Look("top-left")).Rgba)).Distinct();
        Assert.Equal(3, all.Count());
    }

    [Theory]
    [InlineData(IconState.Asleep, 220)]
    [InlineData(IconState.Waking, 240)]
    [InlineData(IconState.Online, 50)]
    public void DotColourFollowsState(IconState state, int red)
    {
        var plain = IconImage.TryLoad(TestPng.Solid(64))!;
        var dot = plain.WithBadge(state, Look("top-left", "dots", true)).Rgba;
        Assert.Equal(red, dot[((12 * 64) + 13) * 4]);
        Assert.Equal(0, dot[((4 * 64) + 13) * 4]); // rim, black
    }

    [Fact]
    public void GreenDotNeedsItsSwitchAndNoneIsPlain()
    {
        var plain = IconImage.TryLoad(TestPng.Solid(64))!;
        Assert.Equal(plain.Rgba, plain.WithBadge(IconState.Online, Look("top-left", "dots")).Rgba);
        Assert.Equal(plain.Rgba, plain.WithBadge(IconState.Online, Look("top-left", "symbols", true)).Rgba);
        Assert.NotEqual(plain.Rgba, plain.WithBadge(IconState.Online, Look("top-left", "dots", true)).Rgba);
        foreach (var s in Enum.GetValues<IconState>())
        {
            Assert.Equal(plain.Rgba, plain.WithBadge(s, Look("top-left", "none", true)).Rgba);
        }
    }

    [Theory]
    [InlineData("top-left")]
    [InlineData("bottom-right")]
    public void DotStaysInsideTheImage(string corner)
    {
        var plain = IconImage.TryLoad(TestPng.Solid(64))!;
        Assert.NotEqual(plain.Rgba, plain.WithBadge(IconState.Asleep, Look(corner, "dots")).Rgba);
    }

    [Fact]
    public void PngRoundtrip()
    {
        var icon = IconImage.TryLoad(TestPng.Solid(64))!.WithBadge(IconState.Waking, Look("bottom-right"));
        Assert.Equal(icon.Rgba, IconImage.TryLoad(icon.ToPng())!.Rgba);
        Assert.StartsWith("data:image/png;base64,", icon.ToDataUri(), StringComparison.Ordinal);
    }

    private static LookConfig Look(string corner, string style = "symbols", bool online = false) =>
        new() { Badge = style, BadgeCorner = corner, BadgeOnlineDot = online };
}
