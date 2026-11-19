using System.Buffers;
using System.Buffers.Binary;
using System.Text;

namespace McWod.Minecraft.MinecraftProtocol;

/// <summary>
/// First packet of every connection, tells ping from login.
/// </summary>
public sealed class Handshake
{
    /// <summary>
    /// Gets the protocol number of the client's game version.
    /// </summary>
    public int ProtocolVersion { get; init; }

    /// <summary>
    /// Gets the server address the client typed, which may name a subdomain.
    /// </summary>
    public string ServerAddress { get; init; } = string.Empty;

    /// <summary>
    /// Gets the server port the client typed.
    /// </summary>
    public ushort ServerPort { get; init; }

    /// <summary>
    /// Gets what the client wants next: 1 status, 2 login, 3 transfer.
    /// </summary>
    public int NextState { get; init; }

    /// <summary>
    /// Gets offset just past this packet, client may have sent more.
    /// </summary>
    public int End { get; init; }

    /// <summary>
    /// Parses a handshake frame (length prefix included).
    /// </summary>
    /// <param name="data">The bytes to parse.</param>
    /// <param name="handshake">The parsed handshake, or null when parsing fails.</param>
    /// <returns>
    /// Ok when parsed; Incomplete when more bytes are needed; Invalid when the data is malformed.
    /// </returns>
    public static ParseResult TryParse(ReadOnlySpan<byte> data, out Handshake? handshake)
    {
        handshake = null;
        var r = VarInt.TryRead(data, out var pktLen, out var off);
        if (r != ParseResult.Ok)
        {
            return r;
        }

        if (pktLen < 0 || pktLen > Wire.MaxClientPacket)
        {
            return ParseResult.Invalid;
        }

        var end = off + pktLen;
        if (data.Length < end)
        {
            return ParseResult.Incomplete;
        }

        // body complete from here, running dry = invalid not incomplete
        var body = data[off..end];
        if (!Next(ref body, out var id) || id != PacketIds.Handshake
            || !Next(ref body, out var proto) || !Next(ref body, out var addrLen)
            || addrLen < 0 || addrLen > body.Length - 2)
        {
            return ParseResult.Invalid;
        }

        var addr = Encoding.UTF8.GetString(body[..addrLen]);
        var port = BinaryPrimitives.ReadUInt16BigEndian(body[addrLen..]);
        body = body[(addrLen + 2)..];
        if (!Next(ref body, out var next))
        {
            return ParseResult.Invalid;
        }

        handshake = new Handshake
        {
            ProtocolVersion = proto,
            ServerAddress = addr,
            ServerPort = port,
            NextState = next,
            End = end,
        };
        return ParseResult.Ok;
    }

    /// <summary>
    /// Builds a handshake frame (probe, tests).
    /// </summary>
    /// <param name="protocol">The protocol version number.</param>
    /// <param name="host">The server address.</param>
    /// <param name="port">The server port.</param>
    /// <param name="nextState">The next state: 1 for status, 2 for login, 3 for transfer.</param>
    /// <returns>
    /// The complete packet frame, including the length prefix.
    /// </returns>
    public static byte[] Build(int protocol, string host, ushort port, int nextState)
    {
        var w = new ArrayBufferWriter<byte>();
        VarInt.Write(w, PacketIds.Handshake);
        VarInt.Write(w, protocol);
        Wire.WriteString(w, host);
        BinaryPrimitives.WriteUInt16BigEndian(w.GetSpan(2), port);
        w.Advance(2);
        VarInt.Write(w, nextState);
        return Wire.Frame(w.WrittenSpan);
    }

    private static bool Next(ref ReadOnlySpan<byte> body, out int value)
    {
        var ok = VarInt.TryRead(body, out value, out var n) == ParseResult.Ok;
        body = body[n..];
        return ok;
    }
}
