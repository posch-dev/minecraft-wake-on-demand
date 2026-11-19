using McWod.Minecraft.MinecraftProtocol;

namespace McWod.Core.Tests.Minecraft.MinecraftProtocol;

public class WireTests
{
    [Fact]
    public void FramePrefixesLength()
    {
        Assert.Equal([0x03, 1, 2, 3], Wire.Frame([1, 2, 3]));
    }

    [Fact]
    public async Task ReadFrameReturnsWholePacketAndKeepsRest()
    {
        var a = Handshake.Build(770, "h", 25565, 1);
        var b = Packets.StatusRequest();
        using var ms = new MemoryStream([.. a, .. b]);
        Assert.Equal(a, await Wire.ReadFrameAsync(ms, 2048));
        Assert.Equal(b, await Wire.ReadFrameAsync(ms, 2048));
        Assert.Null(await Wire.ReadFrameAsync(ms, 2048));
    }

    [Fact]
    public async Task ReadFrameRejectsOversizeAndBadLength()
    {
        using var big = new MemoryStream(VarInt.Encode(5000));
        await Assert.ThrowsAsync<InvalidDataException>(() => Wire.ReadFrameAsync(big, 2048));
        using var neg = new MemoryStream(VarInt.Encode(-1));
        await Assert.ThrowsAsync<InvalidDataException>(() => Wire.ReadFrameAsync(neg, 2048));
        using var bad = new MemoryStream([0x80, 0x80, 0x80, 0x80, 0x80, 0x80]);
        await Assert.ThrowsAsync<InvalidDataException>(() => Wire.ReadFrameAsync(bad, 2048));
    }

    [Fact]
    public async Task ReadFrameThrowsOnTruncation()
    {
        var raw = Handshake.Build(770, "host", 25565, 1);
        using var cut = new MemoryStream(raw[..^2]);
        await Assert.ThrowsAsync<EndOfStreamException>(() => Wire.ReadFrameAsync(cut, 2048));
        using var cutHead = new MemoryStream([0x80]);
        await Assert.ThrowsAsync<EndOfStreamException>(() => Wire.ReadFrameAsync(cutHead, 2048));
    }
}
