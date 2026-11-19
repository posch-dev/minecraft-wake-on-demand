using System.Buffers;
using System.Text;

namespace McWod.Minecraft.MinecraftProtocol;

/// <summary>
/// Packet framing + string helpers, reading from streams.
/// </summary>
public static class Wire
{
    /// <summary>
    /// Cap for client packets we parse, handshake/login are tiny.
    /// </summary>
    public const int MaxClientPacket = 2048;

    /// <summary>
    /// Appends a string as VarInt byte length followed by its UTF-8 bytes.
    /// </summary>
    /// <param name="writer">The buffer to write to.</param>
    /// <param name="value">The string to write.</param>
    public static void WriteString(IBufferWriter<byte> writer, string value)
    {
        VarInt.Write(writer, Encoding.UTF8.GetByteCount(value));
        var span = writer.GetSpan(Encoding.UTF8.GetByteCount(value));
        var n = Encoding.UTF8.GetBytes(value, span);
        writer.Advance(n);
    }

    /// <summary>
    /// Length prefix + body = packet on the wire.
    /// </summary>
    /// <param name="body">The packet body to wrap.</param>
    /// <returns>
    /// The complete packet frame, including the length prefix.
    /// </returns>
    public static byte[] Frame(ReadOnlySpan<byte> body)
    {
        var w = new ArrayBufferWriter<byte>(body.Length + 5);
        VarInt.Write(w, body.Length);
        w.Write(body);
        return w.WrittenSpan.ToArray();
    }

    /// <summary>
    /// Reads one whole packet including its length prefix, so it can be forwarded unchanged. Returns null on a clean end of stream before the first byte and throws InvalidDataException on an invalid or oversized length.
    /// </summary>
    /// <param name="stream">The stream to read from.</param>
    /// <param name="maxLength">The maximum accepted body length in bytes.</param>
    /// <param name="ct">The token to cancel the operation.</param>
    /// <returns>
    /// The frame, or null at end of stream.
    /// </returns>
    public static Task<byte[]?> ReadFrameAsync(Stream stream, int maxLength, CancellationToken ct = default)
        => ReadCoreAsync(stream, maxLength, false, ct);

    /// <summary>
    /// Like <see cref="ReadFrameAsync"/> for a connection's 1st packet: FE 01 (pre-1.7 ping) = null at once.
    /// </summary>
    /// <param name="stream">The stream to read from.</param>
    /// <param name="maxLength">The maximum accepted body length in bytes.</param>
    /// <param name="ct">The token to cancel the operation.</param>
    /// <returns>
    /// The frame, or null at end of stream or on a legacy ping.
    /// </returns>
    public static Task<byte[]?> ReadFirstFrameAsync(Stream stream, int maxLength, CancellationToken ct = default)
        => ReadCoreAsync(stream, maxLength, true, ct);

    private static async Task<byte[]?> ReadCoreAsync(Stream stream, int maxLength, bool nullOnLegacyPing, CancellationToken ct)
    {
        var head = new byte[5];
        var have = 0;
        int len, prefix;
        while (true)
        {
            var one = await stream.ReadAsync(head.AsMemory(have, 1), ct).ConfigureAwait(false);
            if (one == 0)
            {
                return have == 0 ? null : throw new EndOfStreamException();
            }

            have++;
            var r = VarInt.TryRead(head.AsSpan(0, have), out len, out prefix);
            if (r == ParseResult.Ok)
            {
                break;
            }

            if (r == ParseResult.Invalid)
            {
                throw new InvalidDataException("bad length VarInt");
            }
        }

        // shortcut: a real 254-byte handshake (host ~245 chars) would hit this too, can't be a valid host
        if (nullOnLegacyPing && prefix == 2 && head[0] == 0xFE && head[1] == 0x01)
        {
            return null;
        }

        if (len < 0 || len > maxLength)
        {
            throw new InvalidDataException("packet length out of range");
        }

        var frame = new byte[prefix + len];
        head.AsSpan(0, prefix).CopyTo(frame);
        await stream.ReadExactlyAsync(frame.AsMemory(prefix), ct).ConfigureAwait(false);
        return frame;
    }
}
