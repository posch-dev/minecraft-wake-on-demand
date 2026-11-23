using System.Globalization;
using System.Text.RegularExpressions;

namespace McWod.Players;

/// <summary>
/// Computes the default colour of a player in the locator bar (Minecraft 1.21.6 and later). The colour is derived from the UUID the same way the client does it.
/// </summary>
public static partial class LocatorColor
{
    private const float Brightness = 0.9f;
    private static readonly Version First = new(1, 21, 6);

    /// <summary>
    /// Determines whether the locator bar exists in the given server version.
    /// </summary>
    /// <param name="version">The server version name; null or a non-release name such as a snapshot counts as supported.</param>
    /// <returns>
    /// True unless the version is known and older than 1.21.6; otherwise, false.
    /// </returns>
    public static bool Supported(string? version) =>
        ReleaseRegex().Match(version ?? string.Empty) is not { Success: true } m
        || new Version(int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), m.Groups[3].Success ? int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture) : 0) >= First;

    /// <summary>
    /// Computes the locator bar colour of a player from the UUID.
    /// </summary>
    /// <remarks>
    /// The client uses ARGB.setBrightness(ARGB.color(255, uuid.hashCode()), 0.9F).
    /// </remarks>
    /// <param name="uuid">The player UUID, with or without dashes.</param>
    /// <returns>
    /// The colour as #rrggbb, or null when the text is not a UUID.
    /// </returns>
    public static string? FromUuid(string? uuid)
    {
        if (!Guid.TryParse(uuid, out var id))
        {
            return null;
        }

        // java UUID.hashCode: both halves xor-ed, then high xor low; Guid bytes are mixed-endian, so go over the hex text
        var hex = id.ToString("N", CultureInfo.InvariantCulture);
        var x = ulong.Parse(hex[..16], NumberStyles.HexNumber, CultureInfo.InvariantCulture) ^ ulong.Parse(hex[16..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        var hash = (uint)((x >> 32) ^ x);
        return "#" + SetBrightness((int)(hash & 0xFFFFFF)).ToString("x6", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Formats a 24-bit colour number as #rrggbb, the way the game stores a set colour.
    /// </summary>
    /// <param name="rgb">The colour as a 24-bit RGB number.</param>
    /// <returns>
    /// The colour as lowercase #rrggbb hex text.
    /// </returns>
    public static string FromRgb(int rgb) => "#" + (rgb & 0xFFFFFF).ToString("x6", CultureInfo.InvariantCulture);

    // java.awt style rgb to hsb, brightness fixed, then Mth.hsvToRgb; float on purpose, doubles drift by one
    private static int SetBrightness(int rgb)
    {
        int r = (rgb >> 16) & 0xFF, g = (rgb >> 8) & 0xFF, b = rgb & 0xFF;
        int max = Math.Max(Math.Max(r, g), b), min = Math.Min(Math.Min(r, g), b);
        float span = max - min;
        var sat = max == 0 ? 0f : span / max;
        var hue = 0f;
        if (sat != 0f)
        {
            float rc = (max - r) / span, gc = (max - g) / span, bc = (max - b) / span;
            hue = r == max ? bc - gc : g == max ? 2f + rc - bc : 4f + gc - rc;
            hue /= 6f;
            if (hue < 0f)
            {
                hue += 1f;
            }
        }

        return HsvToRgb(hue, sat, Brightness);
    }

    private static int HsvToRgb(float hue, float sat, float value)
    {
        var i = (int)(hue * 6f) % 6;
        var f = (hue * 6f) - i;
        float p = value * (1f - sat), q = value * (1f - (f * sat)), t = value * (1f - ((1f - f) * sat));
        var (r, g, b) = i switch
        {
            0 => (value, t, p),
            1 => (q, value, p),
            2 => (p, value, t),
            3 => (p, q, value),
            4 => (t, p, value),
            _ => (value, p, q),
        };
        return (Channel(r) << 16) | (Channel(g) << 8) | Channel(b);
    }

    private static int Channel(float v) => Math.Clamp((int)((v * 255f) + 0.5f), 0, 255);

    [GeneratedRegex(@"^(\d+)\.(\d+)(?:\.(\d+))?", RegexOptions.CultureInvariant)]
    private static partial Regex ReleaseRegex();
}
