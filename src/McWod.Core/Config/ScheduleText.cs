using McWod.Core.Sleep;

namespace McWod.Core.Config;

/// <summary>
/// One forced window as a line of text: "mon,fri 18:00-23:00", empty = no window.
/// </summary>
public static class ScheduleText
{
    /// <summary>
    /// The window of this mode as text, empty when there is none.
    /// </summary>
    /// <param name="schedules">All schedule windows of the server.</param>
    /// <param name="mode">The schedule mode, on or off.</param>
    /// <returns>
    /// The schedule text, with the days first when it is not every day.
    /// </returns>
    public static string Format(IEnumerable<ScheduleConfig> schedules, string mode)
    {
        if (schedules.FirstOrDefault(s => s.Mode == mode) is not { } s)
        {
            return string.Empty;
        }

        var window = $"{s.From}-{s.To}";
        return s.Days.Count == 0 ? window : $"{string.Join(',', s.Days)} {window}";
    }

    /// <summary>
    /// Puts the text in place of the window of this mode, empty text removes it.
    /// </summary>
    /// <param name="schedules">The schedule windows of the server, which are edited in place.</param>
    /// <param name="mode">The schedule mode, on or off.</param>
    /// <param name="text">The text in the form that Format produces.</param>
    /// <exception cref="ConfigException">The text has no HH:mm-HH:mm part.</exception>
    public static void Set(List<ScheduleConfig> schedules, string mode, string text)
    {
        var i = schedules.FindIndex(s => s.Mode == mode);
        var next = Parse(mode, text);

        if (next is null)
        {
            if (i >= 0)
            {
                schedules.RemoveAt(i);
            }
        }
        else if (i >= 0)
        {
            schedules[i] = next;
        }
        else
        {
            schedules.Add(next);
        }
    }

    /// <summary>
    /// Throws when windows of both modes share time. Call it after both lists are set so the order of edits does not matter.
    /// </summary>
    /// <param name="schedules">The schedule windows of the server.</param>
    /// <exception cref="ConfigException">The on and off windows overlap.</exception>
    public static void CheckOverlap(IReadOnlyList<ScheduleConfig> schedules)
    {
        if (schedules.FirstOrDefault(s => s.Mode == "on") is { } on && schedules.FirstOrDefault(s => s.Mode == "off") is { } off && ScheduleWindows.Overlap(on, off))
        {
            throw new ConfigException($"off window {Format(schedules, "off")} overlaps the on window {Format(schedules, "on")}, forced on wins, so they cannot share time");
        }
    }

    private static ScheduleConfig? Parse(string mode, string text)
    {
        var parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return null;
        }

        var times = parts[^1].Split('-');
        if (parts.Length > 2 || times.Length != 2)
        {
            throw new ConfigException($"{mode} window \"{text}\" needs HH:mm-HH:mm, days first if not every day: mon,fri 18:00-23:00");
        }

        var days = parts.Length == 2
            ? parts[0].Split(',', StringSplitOptions.RemoveEmptyEntries).Select(d => d.ToLowerInvariant()).ToList()
            : new List<string>();
        return new ScheduleConfig { Mode = mode, Days = days, From = times[0], To = times[1] };
    }
}
