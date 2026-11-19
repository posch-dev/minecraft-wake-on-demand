using McWod.Minecraft.MinecraftProtocol;

namespace McWod.Core.Tests.Minecraft.MinecraftProtocol;

public class VarIntTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(127)]
    [InlineData(128)]
    [InlineData(255)]
    [InlineData(int.MaxValue)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void Roundtrip(int value)
    {
        var enc = VarInt.Encode(value);
        Assert.Equal(ParseResult.Ok, VarInt.TryRead(enc, out var got, out var len));
        Assert.Equal(value, got);
        Assert.Equal(enc.Length, len);
    }

    [Fact]
    public void KnownEncodings()
    {
        Assert.Equal([0x00], VarInt.Encode(0));
        Assert.Equal([0x7F], VarInt.Encode(127));
        Assert.Equal([0x80, 0x01], VarInt.Encode(128));
        Assert.Equal([0xFF, 0x01], VarInt.Encode(255));
        Assert.Equal([0xDD, 0xC7, 0x01], VarInt.Encode(25565));
    }

    [Fact]
    public void NegativeTakesFiveBytesAndTerminates()
    {
        Assert.Equal([0xFF, 0xFF, 0xFF, 0xFF, 0x0F], VarInt.Encode(-1));
        Assert.Equal(5, VarInt.Encode(int.MinValue).Length);
    }

    [Fact]
    public void EmptyAndTruncatedAreIncomplete()
    {
        Assert.Equal(ParseResult.Incomplete, VarInt.TryRead([], out _, out _));
        Assert.Equal(ParseResult.Incomplete, VarInt.TryRead([0x80], out _, out _));
        Assert.Equal(ParseResult.Incomplete, VarInt.TryRead([0x80, 0x80, 0x80, 0x80], out _, out _));
    }

    [Fact]
    public void FiveContinuationBytesAreInvalid()
    {
        Assert.Equal(ParseResult.Invalid, VarInt.TryRead([0x80, 0x80, 0x80, 0x80, 0x80], out _, out _));
        Assert.Equal(ParseResult.Invalid, VarInt.TryRead([0x80, 0x80, 0x80, 0x80, 0x80, 0x80], out _, out _));
    }

    [Fact]
    public void StopsAtFirstEndByte()
    {
        Assert.Equal(ParseResult.Ok, VarInt.TryRead([0x05, 0xAA, 0xBB], out var v, out var len));
        Assert.Equal(5, v);
        Assert.Equal(1, len);
    }
}
