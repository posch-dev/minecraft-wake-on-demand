using System.Globalization;

namespace McWod.Core.Dashboard;

/// <summary>
/// Small text helpers durations, sizes, times.
/// </summary>
public static class Fmt
{
    /// <summary>
    /// Formats a time span compactly with its two largest units, for example 3h 41m, 12m, 41s or 2d 3h.
    /// </summary>
    /// <param name="t">The time span to format.</param>
    /// <returns>
    /// The short text of the duration.
    /// </returns>
    public static string Duration(TimeSpan t)
    {
        if (t < TimeSpan.Zero)
        {
            t = TimeSpan.Zero;
        }

        return t.TotalDays >= 2 ? Inv($"{(int)t.TotalDays}d {t.Hours}h")
            : t.TotalHours >= 1 ? Inv($"{(int)t.TotalHours}h {t.Minutes}m")
            : t.TotalMinutes >= 1 ? Inv($"{(int)t.TotalMinutes}m")
            : Inv($"{(int)t.TotalSeconds}s");
    }

    /// <summary>
    /// Formats a byte count with one binary unit letter, for example 1.5G, 512M or 40K.
    /// </summary>
    /// <param name="bytes">The size in bytes.</param>
    /// <returns>
    /// The short text of the size.
    /// </returns>
    public static string Bytes(long bytes) => bytes switch
    {
        >= 1L << 30 => Inv($"{bytes / (double)(1L << 30):0.#}G"),
        >= 1L << 20 => Inv($"{bytes / (double)(1L << 20):0}M"),
        _ => Inv($"{bytes / 1024.0:0}K"),
    };

    /// <summary>
    /// "19:02" today, "Thu 19:02" within a week, else "Oct 12".
    /// </summary>
    /// <param name="t">The time to format.</param>
    /// <param name="now">The current time, with the same offset as the time to format.</param>
    /// <returns>
    /// The short text of the time relative to now.
    /// </returns>
    public static string When(DateTimeOffset t, DateTimeOffset now)
    {
        t = t.ToLocalTime();
        now = now.ToLocalTime();
        return t.Date == now.Date ? Inv($"{t:HH:mm}")
            : now - t < TimeSpan.FromDays(6) ? Inv($"{t:ddd HH:mm}")
            : Inv($"{t:MMM d}");
    }

    private static string Inv(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);
}
