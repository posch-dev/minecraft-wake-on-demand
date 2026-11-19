using McWod.Minecraft.MinecraftProtocol;

namespace McWod.Core.Tests.Minecraft.MinecraftProtocol;

public class HandshakeTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ParsesFields(int next)
    {
        var raw = Handshake.Build(770, "mc.example.org", 25565, next);
        Assert.Equal(ParseResult.Ok, Handshake.TryParse(raw, out var hs));
        Assert.Equal(770, hs!.ProtocolVersion);
        Assert.Equal("mc.example.org", hs.ServerAddress);
        Assert.Equal(25565, hs.ServerPort);
        Assert.Equal(next, hs.NextState);
        Assert.Equal(raw.Length, hs.End);
    }

    [Fact]
    public void EndPointsAtTrailingData()
    {
        var raw = Handshake.Build(770, "host", 25565, 1);
        byte[] combined = [.. raw, .. Packets.StatusRequest()];
        Assert.Equal(ParseResult.Ok, Handshake.TryParse(combined, out var hs));
        Assert.Equal(raw.Length, hs!.End);
        Assert.Equal(Packets.StatusRequest(), combined[hs.End..]);
    }

    [Fact]
    public void SplitAtAnyByteIsIncompleteThenOk()
    {
        var raw = Handshake.Build(770, "mc.example.org", 25565, 2);
        for (var i = 0; i < raw.Length; i++)
        {
            Assert.Equal(ParseResult.Incomplete, Handshake.TryParse(raw.AsSpan(0, i), out _));
        }

        Assert.Equal(ParseResult.Ok, Handshake.TryParse(raw, out _));
    }

    [Fact]
    public void NegativeProtocolSurvives()
    {
        Assert.Equal(ParseResult.Ok, Handshake.TryParse(Handshake.Build(-1, "192.168.1.100", 25565, 1), out var hs));
        Assert.Equal(-1, hs!.ProtocolVersion);
        Assert.Equal("192.168.1.100", hs.ServerAddress);
    }

    [Fact]
    public void RejectsGarbage()
    {
        // body complete but wrong/short, so Invalid and not "wait for more"
        var cases = new Dictionary<string, byte[]>
        {
            ["wrong id"] = Wire.Frame([0x42, 0x01]),
            ["address lies"] = Wire.Frame([.. VarInt.Encode(0), .. VarInt.Encode(770), .. VarInt.Encode(200)]),
            ["address overflows int"] = Wire.Frame([0x00, .. VarInt.Encode(770), 0xFF, 0xFF, 0xFF, 0xFF, 0x07]),
            ["no next state"] = Wire.Frame([0x00, .. VarInt.Encode(770), 0x01, (byte)'h', 0x63, 0xDD]),
            ["empty body"] = Wire.Frame([]),
            ["negative length"] = [.. VarInt.Encode(-1), 0x00],
            ["huge length"] = VarInt.Encode(Wire.MaxClientPacket + 1),
            ["bad length varint"] = [0x80, 0x80, 0x80, 0x80, 0x80, 0x80],
        };
        foreach (var (name, raw) in cases)
        {
            Assert.True(Handshake.TryParse(raw, out _) == ParseResult.Invalid, name);
        }
    }

    [Fact]
    public void EmptyInputIsIncomplete()
    {
        Assert.Equal(ParseResult.Incomplete, Handshake.TryParse([], out _));
    }
}
