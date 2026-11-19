using System.Buffers;

namespace McWod.Minecraft.MinecraftProtocol;

/// <summary>
/// Minecraft VarInt, 1-5 bytes, negatives take all 5.
/// </summary>
public static class VarInt
{
    /// <summary>
    /// Reads one VarInt, <paramref name="length"/> = bytes consumed.
    /// </summary>
    /// <param name="data">The bytes to parse.</param>
    /// <param name="value">The integer value.</param>
    /// <param name="length">The number of bytes consumed.</param>
    /// <returns>
    /// Ok when parsed; Incomplete when more bytes are needed; Invalid when the data is malformed.
    /// </returns>
    public static ParseResult TryRead(ReadOnlySpan<byte> data, out int value, out int length)
    {
        uint result = 0;
        for (var i = 0; i < data.Length; i++)
        {
            var b = data[i];
            result |= (uint)(b & 0x7F) << (7 * i);
            if ((b & 0x80) == 0)
            {
                value = (int)result;
                length = i + 1;
                return ParseResult.Ok;
            }

            if (i == 4)
            {
                break; // 5th byte still says "more"
            }
        }

        value = 0;
        length = 0;
        return data.Length >= 5 ? ParseResult.Invalid : ParseResult.Incomplete;
    }

    /// <summary>
    /// Appends the VarInt encoding of the value to the writer.
    /// </summary>
    /// <param name="writer">The buffer to write to.</param>
    /// <param name="value">The integer value.</param>
    public static void Write(IBufferWriter<byte> writer, int value)
    {
        var v = (uint)value; // unsigned shift, else negatives never end
        do
        {
            var b = (byte)(v & 0x7F);
            v >>= 7;
            writer.GetSpan(1)[0] = (byte)(v != 0 ? b | 0x80 : b);
            writer.Advance(1);
        }
        while (v != 0);
    }

    /// <summary>
    /// Returns the VarInt encoding of the value as a new array.
    /// </summary>
    /// <param name="value">The integer value.</param>
    /// <returns>
    /// The VarInt-encoded bytes.
    /// </returns>
    public static byte[] Encode(int value)
    {
        var w = new ArrayBufferWriter<byte>(5);
        Write(w, value);
        return w.WrittenSpan.ToArray();
    }
}
