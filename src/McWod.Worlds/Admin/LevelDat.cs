using System.IO.Compression;

namespace McWod.Worlds.Admin;

/// <summary>
/// Reads the datapack lists out of a level.dat with a minimal NBT reader.
/// </summary>
internal static class LevelDat
{
    /// <summary>
    /// Reads which datapacks the world has switched on and off from the gzipped level.dat, and returns null when the file is unreadable.
    /// </summary>
    /// <param name="gzip">The gzipped NBT content of the level.dat file.</param>
    /// <returns>
    /// The enabled and the disabled datapack names, each empty when missing, or null when the file is not readable.
    /// </returns>
    internal static (string[] Enabled, string[] Disabled)? DataPacks(byte[] gzip)
    {
        try
        {
            using var ms = new MemoryStream();
            using (var z = new GZipStream(new MemoryStream(gzip), CompressionMode.Decompress))
            {
                z.CopyTo(ms);
            }

            var r = new LevelDatReader(ms.ToArray());
            if (r.Byte() != 10)
            {
                return null;
            }

            r.Skip(r.UShort());
            var root = (Dictionary<string, object?>)r.Value(10)!;
            var packs = root.GetValueOrDefault("Data") is Dictionary<string, object?> d ? d.GetValueOrDefault("DataPacks") as Dictionary<string, object?> : null;
            return (Strings(packs, "Enabled"), Strings(packs, "Disabled"));
        }
        catch (Exception e) when (e is InvalidDataException or InvalidCastException or ArgumentOutOfRangeException or IOException)
        {
            return null;
        }
    }

    private static string[] Strings(Dictionary<string, object?>? c, string key) =>
        c?.GetValueOrDefault(key) is List<object?> l ? [.. l.OfType<string>()] : [];
}
