using McWod.Minecraft.MinecraftProtocol;

namespace McWod.Core.Tests.Minecraft.MinecraftProtocol;

using System.Text.Json;

public class StatusTests
{
    [Fact]
    public void ResponseDecodes()
    {
        var root = Decode(Packets.StatusResponse("{\"text\":\"sleeping\",\"color\":\"yellow\"}", 10, 3, "data:image/png;base64,AAA", "1.21.4", 769));
        Assert.Equal("1.21.4", root.GetProperty("version").GetProperty("name").GetString());
        Assert.Equal(769, root.GetProperty("version").GetProperty("protocol").GetInt32());
        Assert.Equal(10, root.GetProperty("players").GetProperty("max").GetInt32());
        Assert.Equal(3, root.GetProperty("players").GetProperty("online").GetInt32());
        Assert.Equal("sleeping", root.GetProperty("description").GetProperty("text").GetString());
        Assert.Equal("data:image/png;base64,AAA", root.GetProperty("favicon").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void EmptyIconIsOmitted(string? icon)
    {
        var root = Decode(Packets.StatusResponse("{\"text\":\"x\"}", 10, 0, icon, "1.21.4", 769));
        Assert.False(root.TryGetProperty("favicon", out _));
    }

    [Fact]
    public void MotdCanBePlainStringAndKeepsUnicode()
    {
        var root = Decode(Packets.StatusResponse("\"§aschläft <&>\"", 1, 0, null, "x", 1));
        Assert.Equal("§aschläft <&>", root.GetProperty("description").GetString());
    }

    [Fact]
    public void BadMotdJsonThrows()
    {
        Assert.ThrowsAny<JsonException>(() => Packets.StatusResponse("{nope", 1, 0, null, "x", 1));
    }

    [Fact]
    public void StatusRequestIsIdZeroEmptyBody()
    {
        Assert.Equal([0x01, 0x00], Packets.StatusRequest());
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1234567890123L)]
    [InlineData(-1L)]
    public void PongEchoesPing(long payload)
    {
        var pong = Packets.Pong(payload);
        Assert.Equal(ParseResult.Ok, Packets.TryParsePing(pong, out var got));
        Assert.Equal(payload, got);
        Assert.Equal(10, pong.Length);
    }

    [Fact]
    public void PingParseRejectsShortOrWrongId()
    {
        Assert.Equal(ParseResult.Invalid, Packets.TryParsePing(Wire.Frame([0x01, 1, 2, 3]), out _));
        Assert.Equal(ParseResult.Invalid, Packets.TryParsePing(Packets.StatusRequest(), out _));
        Assert.Equal(ParseResult.Incomplete, Packets.TryParsePing(Packets.Pong(7).AsSpan(0, 5), out _));
    }

    private static JsonElement Decode(byte[] frame)
    {
        Assert.Equal(ParseResult.Ok, Packets.TryReadId(frame, out var id, out var off));
        Assert.Equal(0, id);
        Assert.Equal(ParseResult.Ok, VarInt.TryRead(frame.AsSpan(off), out var strLen, out var n));
        Assert.Equal(frame.Length, off + n + strLen);
        return JsonDocument.Parse(frame.AsMemory(off + n, strLen)).RootElement;
    }
}
