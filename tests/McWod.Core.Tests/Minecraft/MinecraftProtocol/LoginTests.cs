using McWod.Minecraft.MinecraftProtocol;

namespace McWod.Core.Tests.Minecraft.MinecraftProtocol;

using System.Buffers;
using System.Text;

public class LoginTests
{
    private static readonly byte[] Uuid = [.. Enumerable.Repeat((byte)0xAB, 16)];

    private static readonly byte[] Sig = [1, .. new byte[8], 3, 1, 2, 3, 2, 9, 9];

    public static TheoryData<int, byte[], bool> LoginStartFormats => new()
    {
        { 5, [], false },
        { 47, [], false },
        { 758, [], false },
        { 759, [0], false },
        { 759, Sig, false },
        { 760, [0, 0], false },
        { 760, [.. Sig, 1, .. Uuid], true },
        { 760, [0, 1, .. Uuid], true },
        { 761, [0], false },
        { 761, [1, .. Uuid], true },
        { 763, [1, .. Uuid], true },
        { 764, Uuid, true },
        { 777, Uuid, true },
    };

    [Fact]
    public void ParsesNameAndUuid()
    {
        Assert.Equal(ParseResult.Ok, Packets.TryParseLoginStart(LoginStart("Notch", Uuid), 770, out var name, out var uuid));
        Assert.Equal("Notch", name);
        Assert.Equal(Uuid, uuid);
    }

    [Fact]
    public void SixteenMultiByteCharsPass()
    {
        var n = new string('ä', 16);
        Assert.Equal(ParseResult.Ok, Packets.TryParseLoginStart(LoginStart(n, Uuid), 770, out var name, out _));
        Assert.Equal(n, name);
    }

    [Fact]
    public void RejectsBadInput()
    {
        var cases = new Dictionary<string, byte[]>
        {
            ["too long"] = LoginStart("ThisNameIsWayTooLongForMinecraft", Uuid),
            ["17 chars"] = LoginStart(new string('a', 17), Uuid),
            ["17 multibyte"] = LoginStart(new string('ä', 17), Uuid),
            ["no uuid"] = LoginStart("Notch"),
            ["short uuid"] = LoginStart("Notch", Uuid[..10]),
            ["empty name"] = LoginStart(string.Empty, Uuid),
            ["wrong id"] = Wire.Frame([0x05, 0x05, .. "Notch"u8, .. Uuid]),
            ["invalid utf8"] = Wire.Frame([0x00, 0x02, 0xC3, 0x28, .. Uuid]),
        };
        foreach (var (what, raw) in cases)
        {
            Assert.True(Packets.TryParseLoginStart(raw, 770, out var name, out _) == ParseResult.Invalid, what);
            Assert.Equal(string.Empty, name);
        }
    }

    [Theory]
    [MemberData(nameof(LoginStartFormats))]
    public void LoginStartPerVersion(int protocol, byte[] after, bool hasUuid)
    {
        Assert.Equal(ParseResult.Ok, Packets.TryParseLoginStart(Frame(after), protocol, out var name, out var uuid));
        Assert.Equal("Gronkh", name);
        Assert.Equal(hasUuid ? Uuid : [], uuid);
    }

    [Theory]
    [InlineData(759, new byte[] { 1, 0, 0 })] // sig block cut
    [InlineData(760, new byte[] { 0 })] // no uuid flag
    [InlineData(760, new byte[] { 0, 2 })] // flag not a bool
    [InlineData(761, new byte[] { 1, 1, 2 })] // short uuid
    [InlineData(764, new byte[] { 1, 2, 3 })] // short uuid
    [InlineData(764, new byte[0])] // 1.20.2+ needs it
    public void LoginStartBrokenPerVersion(int protocol, byte[] after)
    {
        Assert.Equal(ParseResult.Invalid, Packets.TryParseLoginStart(Frame(after), protocol, out var name, out _));
        Assert.Equal(string.Empty, name);
    }

    [Fact]
    public void TruncatedFrameIsIncomplete()
    {
        var raw = LoginStart("Notch", Uuid);
        Assert.Equal(ParseResult.Incomplete, Packets.TryParseLoginStart(raw.AsSpan(0, raw.Length - 1), 770, out _, out _));
        Assert.Equal(ParseResult.Incomplete, Packets.TryParseLoginStart([], 770, out _, out _));
    }

    [Fact]
    public void LoginSuccessLayout()
    {
        var raw = Packets.LoginSuccess(Uuid, "Notch", 770);
        Assert.Equal(ParseResult.Ok, Packets.TryReadId(raw, out var id, out var off));
        Assert.Equal(2, id);
        Assert.Equal(Uuid, raw.AsSpan(off, 16));
        Assert.Equal(5, raw[off + 16]);
        Assert.Equal("Notch", Encoding.UTF8.GetString(raw, off + 17, 5));
        Assert.Equal(0, raw[off + 22]); // no properties
        Assert.Equal(off + 23, raw.Length);
    }

    [Theory]
    [InlineData(766, 0x0B)]
    [InlineData(775, 0x0B)]
    [InlineData(776, 0x0B)]
    [InlineData(777, 0x0C)]
    [InlineData(779, 0x0C)]
    public void TransferIdPerProtocol(int protocol, int expect)
    {
        Assert.Equal(ParseResult.Ok, Packets.TryReadId(Packets.Transfer("x", 1, protocol), out var id, out _));
        Assert.Equal(expect, id);
    }

    [Theory]
    [InlineData(775, 0)]
    [InlineData(776, 16)]
    [InlineData(777, 16)]
    public void SessionIdFrom776(int protocol, int extra)
    {
        var raw = Packets.LoginSuccess(Uuid, "Notch", protocol);
        Assert.Equal(extra, raw.Length - Packets.LoginSuccess(Uuid, "Notch", 770).Length);
        Assert.Equal(extra == 0 ? [] : Uuid, raw[^extra..]);
    }

    [Theory]
    [InlineData(777, false)]
    [InlineData(778, true)]
    [InlineData(779, true)]
    public void OptionsAndPropertiesFrom778(int protocol, bool extra)
    {
        var login = Packets.LoginSuccess(Uuid, "Notch", protocol);
        Assert.Equal(extra ? [.. Uuid, 0] : Uuid, login[^(extra ? 17 : 16)..]);
        var transfer = Packets.Transfer("x", 1, protocol);
        Assert.Equal(extra ? [1, (byte)'x', 1, 0] : [1, (byte)'x', 1], transfer[2..]);
    }

    [Theory]
    [InlineData(765, false)]
    [InlineData(766, true)]
    [InlineData(767, true)]
    [InlineData(768, false)]
    public void StrictByteOnlyIn766To767(int protocol, bool strict)
    {
        var raw = Packets.LoginSuccess(Uuid, "Notch", protocol);
        Assert.Equal(strict ? 0x01 : 0x00, raw[^1]);
        Assert.Equal(strict ? 1 : 0, raw.Length - Packets.LoginSuccess(Uuid, "Notch", 770).Length);
    }

    [Fact]
    public void LoginSuccessNeedsSixteenByteUuid()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Packets.LoginSuccess(Uuid.AsSpan(0, 4).ToArray(), "Notch", 770));
    }

    [Fact]
    public void DisconnectCarriesReason()
    {
        var raw = Packets.LoginDisconnect("{\"text\":\"bye\"}");
        Assert.Equal(ParseResult.Ok, Packets.TryReadId(raw, out var id, out var off));
        Assert.Equal(0, id);
        Assert.Equal("{\"text\":\"bye\"}", Encoding.UTF8.GetString(raw, off + 1, raw.Length - off - 1));
        Assert.Equal(raw.Length - off - 1, raw[off]);
    }

    [Fact]
    public void TransferLayout()
    {
        var raw = Packets.Transfer("mc.example.org", 25566, 770);
        Assert.Equal(ParseResult.Ok, Packets.TryReadId(raw, out var id, out var off));
        Assert.Equal(0x0B, id);
        Assert.Equal([14, .. Encoding.UTF8.GetBytes("mc.example.org"), 0xDE, 0xC7, 0x01], raw[off..]); // 25566 = VarInt DE C7 01
    }

    [Fact]
    public void LoginAcknowledgedOnlyId3()
    {
        Assert.True(Packets.IsLoginAcknowledged([1, 3]));
        Assert.False(Packets.IsLoginAcknowledged([1, 0]));
        Assert.False(Packets.IsLoginAcknowledged([]));
    }

    private static byte[] LoginStart(string name, byte[]? uuid = null)
    {
        var w = new ArrayBufferWriter<byte>();
        VarInt.Write(w, 0);
        Wire.WriteString(w, name);
        if (uuid is not null)
        {
            w.Write(uuid);
        }

        return Wire.Frame(w.WrittenSpan);
    }

    // formats per minecraft.wiki / wiki.vg history snapshots (759, 760, 761, 1.20.2)
    private static byte[] Frame(byte[] after)
    {
        var w = new ArrayBufferWriter<byte>();
        VarInt.Write(w, 0);
        Wire.WriteString(w, "Gronkh");
        w.Write(after);
        return Wire.Frame(w.WrittenSpan);
    }
}
