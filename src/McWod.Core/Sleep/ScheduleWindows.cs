using McWod.Core.Config;

namespace McWod.Core.Sleep;

/// <summary>
/// Which forced window is on, when the next one starts (max 1 per mode).
/// </summary>
public static class ScheduleWindows
{
    private static readonly string[] DayNames = ["sun", "mon", "tue", "wed", "thu", "fri", "sat"];

    /// <summary>
    /// Returns the time until the next window of the mode starts, or null when there is none. A forced on window wins, so off skips what on covers.
    /// </summary>
    /// <param name="schedules">The validated schedules.</param>
    /// <param name="mode">The schedule mode, "on" or "off".</param>
    /// <param name="now">The current local time.</param>
    /// <returns>
    /// The time until the next window starts, zero when inside a window now, or null when there is none within a week.
    /// </returns>
    public static TimeSpan? Until(IEnumerable<ScheduleConfig> schedules, string mode, DateTime now)
    {
        if (mode != "off")
        {
            return RawUntil(schedules, mode, now);
        }

        var t = now;
        for (var i = 0; i < 20; i++)
        {
            if (RawActiveEnd(schedules, "on", t) is { } onEnd)
            {
                t = onEnd;
                continue;
            }

            if (RawUntil(schedules, "off", t) is not { } u)
            {
                return null;
            }

            if (u == TimeSpan.Zero || RawActiveEnd(schedules, "on", t + u) is null)
            {
                return t + u - now;
            }

            t += u;
        }

        return null;
    }

    /// <summary>
    /// Start of the next window of that mode, the one running now does not count.
    /// </summary>
    /// <param name="schedules">The validated schedules.</param>
    /// <param name="mode">The schedule mode, "on" or "off".</param>
    /// <param name="now">The current local time.</param>
    /// <returns>
    /// The local start time of the next window, or null when there is none within a week.
    /// </returns>
    public static DateTime? NextStart(IReadOnlyCollection<ScheduleConfig> schedules, string mode, DateTime now)
    {
        var from = ActiveEnd(schedules, mode, now) ?? now;
        return from + Until(schedules, mode, from);
    }

    /// <summary>
    /// End of the window of that mode we are in now.
    /// </summary>
    /// <param name="schedules">The validated schedules.</param>
    /// <param name="mode">The schedule mode, "on" or "off".</param>
    /// <param name="now">The current local time.</param>
    /// <returns>
    /// The local end time of the current window, or null when not inside one.
    /// </returns>
    public static DateTime? ActiveEnd(IEnumerable<ScheduleConfig> schedules, string mode, DateTime now)
    {
        var end = RawActiveEnd(schedules, mode, now);
        if (mode != "off" || end is null)
        {
            return end;
        }

        // forced on wins: no forced off while "on" runs, and it ends where the next "on" starts
        if (RawActiveEnd(schedules, "on", now) is not null)
        {
            return null;
        }

        return RawUntil(schedules, "on", now) is { } on && now + on < end ? now + on : end;
    }

    /// <summary>
    /// Do the two windows share a minute of the week.
    /// </summary>
    /// <param name="a">The first window.</param>
    /// <param name="b">The second window.</param>
    /// <returns>
    /// True when the windows overlap; otherwise, false.
    /// </returns>
    public static bool Overlap(ScheduleConfig a, ScheduleConfig b)
    {
        // start is a sunday; a window of the sunday before reaches in, so scan a week plus a day on both
        var start = new DateTime(2026, 11, 15);
        for (var m = 0; m < 9 * 1440; m += 1)
        {
            var t = start.AddMinutes(m);
            if (RawActiveEnd([a], a.Mode, t) is not null && RawActiveEnd([b], b.Mode, t) is not null)
            {
                return true;
            }
        }

        return false;
    }

    private static TimeSpan? RawUntil(IEnumerable<ScheduleConfig> schedules, string mode, DateTime now)
    {
        var s = schedules.FirstOrDefault(x => x.Mode == mode);
        if (s is not null)
        {
            var (from, length) = Span(s);

            // -1: window started yesterday and crosses midnight. days = day the window starts
            for (var d = -1; d <= 7; d++)
            {
                var day = now.Date.AddDays(d);
                if (!Runs(s, day))
                {
                    continue;
                }

                var start = day + from;
                if (now >= start && now < start + length)
                {
                    return TimeSpan.Zero;
                }

                if (start > now)
                {
                    return start - now;
                }
            }
        }

        return null;
    }

    private static DateTime? RawActiveEnd(IEnumerable<ScheduleConfig> schedules, string mode, DateTime now)
    {
        var s = schedules.FirstOrDefault(x => x.Mode == mode);
        if (s is not null)
        {
            var (from, length) = Span(s);

            // only yesterday/today can still be running
            for (var d = -1; d <= 0; d++)
            {
                var day = now.Date.AddDays(d);
                var start = day + from;
                if (Runs(s, day) && now >= start && now < start + length)
                {
                    return start + length;
                }
            }
        }

        return null;
    }

    // start time of day and length, a window may cross midnight
    private static (TimeSpan From, TimeSpan Length) Span(ScheduleConfig s)
    {
        var from = TimeOnly.ParseExact(s.From, "HH:mm", null).ToTimeSpan();
        var to = TimeOnly.ParseExact(s.To, "HH:mm", null).ToTimeSpan();
        return (from, to > from ? to - from : TimeSpan.FromDays(1) - from + to);
    }

    // no days = every day
    private static bool Runs(ScheduleConfig s, DateTime day) => s.Days.Count == 0 || s.Days.Contains(DayNames[(int)day.DayOfWeek]);
}
