using System.Buffers.Binary;
using System.Text;

namespace McWod.Worlds.Admin;

/// <summary>
/// Reads big endian NBT data. The span checks the bounds and throws <see cref="ArgumentOutOfRangeException"/> when the data ends early.
/// </summary>
/// <param name="data">The raw NBT bytes.</param>
internal sealed class LevelDatReader(byte[] data)
{
    private int _pos;

    /// <summary>
    /// Reads one byte and moves on.
    /// </summary>
    /// <returns>
    /// The byte that was read.
    /// </returns>
    internal byte Byte() => data[_pos++];

    /// <summary>
    /// Reads two bytes as a big endian unsigned number and moves on.
    /// </summary>
    /// <returns>
    /// The unsigned value that was read.
    /// </returns>
    internal ushort UShort()
    {
        var v = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(_pos, 2));
        _pos += 2;
        return v;
    }

    /// <summary>
    /// Jumps over a number of bytes and throws when that goes past the end of the data.
    /// </summary>
    /// <param name="n">The number of bytes to skip.</param>
    internal void Skip(int n)
    {
        if (n < 0 || _pos + n > data.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(n));
        }

        _pos += n;
    }

    /// <summary>
    /// Reads one value of the given NBT type. Only compounds, lists and strings are kept, and everything else is skipped and returns null.
    /// </summary>
    /// <param name="type">The NBT tag id.</param>
    /// <returns>
    /// A map, list or string, or null when the value was skipped.
    /// </returns>
    internal object? Value(byte type)
    {
        switch (type)
        {
            case 1: Skip(1); return null;
            case 2: Skip(2); return null;
            case 3 or 5: Skip(4); return null;
            case 4 or 6: Skip(8); return null;
            case 7: Skip(Int()); return null;
            case 8:
                var n = UShort();
                var s = Encoding.UTF8.GetString(data.AsSpan(_pos, n));
                _pos += n;
                return s;
            case 9:
                var inner = Byte();
                var count = Int();
                var list = new List<object?>();
                for (var i = 0; i < count; i++)
                {
                    list.Add(Value(inner));
                }

                return list;
            case 10:
                var c = new Dictionary<string, object?>(StringComparer.Ordinal);
                for (var t = Byte(); t != 0; t = Byte())
                {
                    var name = (string)Value(8)!;
                    c[name] = Value(t);
                }

                return c;
            case 11: Skip(checked(Int() * 4)); return null;
            case 12: Skip(checked(Int() * 8)); return null;
            default: throw new InvalidDataException("bad nbt tag");
        }
    }

    private int Int()
    {
        var v = BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(_pos, 4));
        _pos += 4;
        return v;
    }
}
