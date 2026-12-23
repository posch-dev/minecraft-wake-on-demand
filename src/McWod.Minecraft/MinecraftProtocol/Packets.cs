using System.Buffers;
using System.Buffers.Binary;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace McWod.Minecraft.MinecraftProtocol;

/// <summary>
/// Status/ping/login packet builders and parsers, no I/O.
/// </summary>
public static class Packets
{
    /// <summary>
    /// Maximum length of a Minecraft user name in characters.
    /// </summary>
    public const int MaxUsernameLength = 16;

    /// <summary>
    /// Reads the packet id of a frame, <paramref name="bodyOffset"/> = start of the rest.
    /// </summary>
    /// <param name="frame">The whole packet including its length prefix.</param>
    /// <param name="id">The packet id.</param>
    /// <param name="bodyOffset">The offset where the body starts in the frame.</param>
    /// <returns>
    /// Ok when parsed; Incomplete when more bytes are needed; Invalid when the data is malformed.
    /// </returns>
    public static ParseResult TryReadId(ReadOnlySpan<byte> frame, out int id, out int bodyOffset)
    {
        id = 0;
        bodyOffset = 0;
        var r = VarInt.TryRead(frame, out var len, out var off);
        if (r != ParseResult.Ok)
        {
            return r;
        }

        if (len < 1 || len > Wire.MaxClientPacket)
        {
            return ParseResult.Invalid;
        }

        if (frame.Length < off + len)
        {
            return ParseResult.Incomplete;
        }

        r = VarInt.TryRead(frame[off..(off + len)], out id, out var idLen);
        bodyOffset = off + idLen;
        return r == ParseResult.Ok ? r : ParseResult.Invalid;
    }

    /// <summary>
    /// Builds the status request packet, which has an empty body.
    /// </summary>
    /// <returns>
    /// The complete packet frame, including the length prefix.
    /// </returns>
    public static byte[] StatusRequest() => Wire.Frame([PacketIds.Handshake]);

    /// <summary>
    /// Status response, <paramref name="motdJson"/> must be valid JSON (chat component).
    /// </summary>
    /// <param name="motdJson">The MOTD as chat JSON.</param>
    /// <param name="maxPlayers">The maximum number of player slots.</param>
    /// <param name="online">The number of players online.</param>
    /// <param name="icon">The icon as a data URI, or null or empty for none.</param>
    /// <param name="versionName">The version name shown to the client.</param>
    /// <param name="versionProtocol">The protocol version number.</param>
    /// <returns>
    /// The complete packet frame, including the length prefix.
    /// </returns>
    public static byte[] StatusResponse(
        string motdJson, int maxPlayers, int online, string? icon, string versionName, int versionProtocol)
    {
        using var motd = JsonDocument.Parse(motdJson);
        var payload = new StatusPayload
        {
            Version = new StatusVersion { Name = versionName, Protocol = versionProtocol },
            Players = new StatusPlayers { Max = maxPlayers, Online = online },
            Description = motd.RootElement,
            Favicon = string.IsNullOrEmpty(icon) ? null : icon,
        };
        return StatusFrame(JsonSerializer.Serialize(payload, StatusJsonContext.Default.StatusPayload));
    }

    /// <summary>
    /// The real server's status with our MOTD and icon, players/version/mod fields untouched.
    /// </summary>
    /// <param name="serverJson">The status JSON as the server sent it.</param>
    /// <param name="motdJson">The MOTD as valid chat JSON.</param>
    /// <param name="icon">The icon as a data URI, or null or empty for no icon.</param>
    /// <returns>
    /// The frame, or null when serverJson is not a JSON object.
    /// </returns>
    public static byte[]? StatusResponseFrom(string serverJson, string motdJson, string? icon)
    {
        try
        {
            if (JsonNode.Parse(serverJson) is not JsonObject status)
            {
                return null;
            }

            status["description"] = JsonNode.Parse(motdJson);
            status.Remove("favicon");
            if (!string.IsNullOrEmpty(icon))
            {
                status["favicon"] = icon;
            }

            return StatusFrame(status.ToJsonString());
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Reads the 8 byte payload of a ping frame, to echo it back.
    /// </summary>
    /// <param name="frame">The whole packet including its length prefix.</param>
    /// <param name="payload">The ping payload.</param>
    /// <returns>
    /// Ok when parsed; Incomplete when more bytes are needed; Invalid when the data is malformed.
    /// </returns>
    public static ParseResult TryParsePing(ReadOnlySpan<byte> frame, out long payload)
    {
        payload = 0;
        var r = TryReadId(frame, out var id, out var off);
        if (r != ParseResult.Ok)
        {
            return r;
        }

        if (id != PacketIds.Ping)
        {
            return ParseResult.Invalid;
        }

        if (frame.Length - off < 8)
        {
            return ParseResult.Invalid; // frame itself was complete, so body is short
        }

        payload = BinaryPrimitives.ReadInt64BigEndian(frame[off..]);
        return ParseResult.Ok;
    }

    /// <summary>
    /// Builds the pong packet that answers a ping and echoes its payload.
    /// </summary>
    /// <param name="payload">The ping payload.</param>
    /// <returns>
    /// The complete packet frame, including the length prefix.
    /// </returns>
    public static byte[] Pong(long payload)
    {
        var w = new ArrayBufferWriter<byte>();
        VarInt.Write(w, PacketIds.Ping);
        BinaryPrimitives.WriteInt64BigEndian(w.GetSpan(8), payload);
        w.Advance(8);
        return Wire.Frame(w.WrittenSpan);
    }

    /// <summary>
    /// Reads the player name, and the UUID if the version sends one, from a login start frame. The layout depends on the protocol: name only up to 758, name and signature block at 759, optional UUID at 760 to 763, UUID from 764.
    /// </summary>
    /// <param name="frame">The whole packet including its length prefix.</param>
    /// <param name="protocol">The client protocol version from the handshake.</param>
    /// <param name="name">The username.</param>
    /// <param name="uuid">The player UUID as 16 bytes, empty when the client sent none.</param>
    /// <returns>
    /// Ok when parsed; Incomplete when more bytes are needed; Invalid when the data is malformed.
    /// </returns>
    public static ParseResult TryParseLoginStart(ReadOnlySpan<byte> frame, int protocol, out string name, out byte[] uuid)
    {
        name = string.Empty;
        uuid = [];
        var r = TryReadId(frame, out var id, out var off);
        if (r != ParseResult.Ok)
        {
            return r;
        }

        var body = frame[off..];
        if (id != PacketIds.Handshake
            || VarInt.TryRead(body, out var nameLen, out var n) != ParseResult.Ok
            || nameLen <= 0 || nameLen > MaxUsernameLength * 4 // utf-8 worst case
            || body.Length < n + nameLen)
        {
            return ParseResult.Invalid;
        }

        var raw = body.Slice(n, nameLen);
        if (!System.Text.Unicode.Utf8.IsValid(raw))
        {
            return ParseResult.Invalid;
        }

        var text = Encoding.UTF8.GetString(raw);
        if (text.EnumerateRunes().Count() > MaxUsernameLength || !TryReadLoginExtras(body[(n + nameLen)..], protocol, out uuid))
        {
            return ParseResult.Invalid;
        }

        name = text;
        return ParseResult.Ok;
    }

    /// <summary>
    /// Builds the login success packet. The strict-error byte exists only in protocols 766 to 767, the session ID from 776 and the connection options byte from 778, other versions reject them.
    /// </summary>
    /// <param name="uuid">The player UUID as 16 bytes.</param>
    /// <param name="username">The player name.</param>
    /// <param name="protocolVersion">The protocol version of the client.</param>
    /// <returns>
    /// The complete packet frame, including the length prefix.
    /// </returns>
    public static byte[] LoginSuccess(ReadOnlySpan<byte> uuid, string username, int protocolVersion)
    {
        ArgumentOutOfRangeException.ThrowIfNotEqual(uuid.Length, 16);
        var w = new ArrayBufferWriter<byte>();
        VarInt.Write(w, PacketIds.LoginSuccess);
        w.Write(uuid);
        Wire.WriteString(w, username);
        VarInt.Write(w, 0); // no properties
        if (protocolVersion is >= 766 and <= 767)
        {
            w.GetSpan(1)[0] = 0x01;
            w.Advance(1);
        }

        if (protocolVersion >= 776)
        {
            w.Write(uuid); // session id, any uuid does
        }

        if (protocolVersion >= 778)
        {
            w.Write([(byte)0]); // options: no encryption, no compression
        }

        return Wire.Frame(w.WrittenSpan);
    }

    /// <summary>
    /// Login-state disconnect, client shows the text instead of an error.
    /// </summary>
    /// <param name="reasonJson">The chat JSON shown to the player.</param>
    /// <returns>
    /// The complete packet frame, including the length prefix.
    /// </returns>
    public static byte[] LoginDisconnect(string reasonJson)
    {
        var w = new ArrayBufferWriter<byte>();
        VarInt.Write(w, PacketIds.Handshake);
        Wire.WriteString(w, reasonJson);
        return Wire.Frame(w.WrittenSpan);
    }

    /// <summary>
    /// Builds the transfer packet with host and port, plus an empty property list from protocol 778. Valid only in the configuration state, protocol 766 and later.
    /// </summary>
    /// <param name="host">The host the client reconnects to.</param>
    /// <param name="port">The port the client reconnects to.</param>
    /// <param name="protocolVersion">The client protocol version, which selects the packet id and layout.</param>
    /// <returns>
    /// The complete packet frame, including the length prefix.
    /// </returns>
    public static byte[] Transfer(string host, int port, int protocolVersion)
    {
        var w = new ArrayBufferWriter<byte>();
        VarInt.Write(w, PacketIds.TransferId(protocolVersion));
        Wire.WriteString(w, host);
        VarInt.Write(w, port);
        if (protocolVersion >= 778)
        {
            VarInt.Write(w, 0); // no properties
        }

        return Wire.Frame(w.WrittenSpan);
    }

    /// <summary>
    /// Is this the login acknowledged packet (client switched to configuration).
    /// </summary>
    /// <param name="frame">The whole packet including its length prefix.</param>
    /// <returns>
    /// True when the frame has packet id 0x03; otherwise, false.
    /// </returns>
    public static bool IsLoginAcknowledged(ReadOnlySpan<byte> frame) =>
        TryReadId(frame, out var id, out _) == ParseResult.Ok && id == PacketIds.LoginAcknowledged;

    private static byte[] StatusFrame(string json)
    {
        var w = new ArrayBufferWriter<byte>();
        VarInt.Write(w, PacketIds.Handshake);
        Wire.WriteString(w, json);
        return Wire.Frame(w.WrittenSpan);
    }

    // what follows the name; false = malformed/truncated for that version
    private static bool TryReadLoginExtras(ReadOnlySpan<byte> rest, int protocol, out byte[] uuid)
    {
        uuid = [];
        if (protocol < 759)
        {
            return true;
        }

        if (protocol is 759 or 760)
        {
            if (!TrySkipSignature(ref rest))
            {
                return false;
            }

            if (protocol == 759)
            {
                return true;
            }
        }

        if (protocol is >= 760 and < 764)
        {
            if (!TryReadFlag(ref rest, out var has))
            {
                return false;
            }

            if (!has)
            {
                return true;
            }
        }

        if (rest.Length < 16)
        {
            return false;
        }

        uuid = rest[..16].ToArray();
        return true;
    }

    // bool hasSig, then long + VarInt-prefixed key + VarInt-prefixed signature
    private static bool TrySkipSignature(ref ReadOnlySpan<byte> rest)
    {
        if (!TryReadFlag(ref rest, out var has))
        {
            return false;
        }

        if (!has)
        {
            return true;
        }

        if (rest.Length < 8)
        {
            return false;
        }

        rest = rest[8..];
        return TrySkipBytes(ref rest) && TrySkipBytes(ref rest);
    }

    // a bool byte other than 0 or 1 is malformed
    private static bool TryReadFlag(ref ReadOnlySpan<byte> rest, out bool has)
    {
        has = !rest.IsEmpty && rest[0] == 1;
        if (rest.IsEmpty || rest[0] > 1)
        {
            return false;
        }

        rest = rest[1..];
        return true;
    }

    private static bool TrySkipBytes(ref ReadOnlySpan<byte> rest)
    {
        if (VarInt.TryRead(rest, out var len, out var n) != ParseResult.Ok || len < 0 || rest.Length < n + len)
        {
            return false;
        }

        rest = rest[(n + len)..];
        return true;
    }
}
