namespace McWod.Notify.History;

/// <summary>
/// Calculates dashboard, chart and MOTD numbers from the history data without changing it.
/// </summary>
internal sealed class HistoryStats
{
    // range name to (bucket length, bucket count)
    private static readonly Dictionary<string, (TimeSpan Len, int Count)> Ranges = new(StringComparer.Ordinal)
    {
        ["day"] = (TimeSpan.FromHours(1), 24),
        ["week"] = (TimeSpan.FromDays(1), 7),
        ["month"] = (TimeSpan.FromDays(1), 30),
    };

    private readonly HistoryData _data;
    private readonly TimeZoneInfo _zone;

    /// <summary>
    /// Initializes a new instance of the <see cref="HistoryStats"/> class.
    /// </summary>
    /// <param name="data">History data to read, caller holds the lock.</param>
    /// <param name="zone">Time zone that defines weekday and hour of the heat map cells.</param>
    internal HistoryStats(HistoryData data, TimeZoneInfo zone)
    {
        _data = data;
        _zone = zone;
    }

    /// <summary>
    /// Returns the newest server session, the last day (hourly), the last 7 days (daily) and the all-time players.
    /// </summary>
    /// <param name="now">Current time, open sessions count up to it.</param>
    /// <returns>
    /// A summary with new objects, safe to hand out.
    /// </returns>
    internal HistorySummary Summary(DateTimeOffset now)
    {
        ServerSession? last = null;
        if (_data.Uptimes.LastOrDefault() is { } u)
        {
            var end = u.End ?? now;
            last = new ServerSession { Start = u.Start, End = u.End, By = u.By, BootSeconds = u.BootSeconds, Players = PlayerSeconds(u.Start, end, now) };
        }

        return new HistorySummary
        {
            LastSession = last,
            Day = Window(now, TimeSpan.FromHours(1), 24),
            Week = Window(now, TimeSpan.FromDays(1), 7),
            Players = [.. _data.Players.Values
                .Select(p => new PlayerTotal
                {
                    Name = p.Name,
                    FirstSeen = p.FirstSeen,
                    LastSeen = p.LastSeen,
                    Sessions = p.Sessions,
                    Seconds = PlayedSeconds(p, now),
                })
                .OrderByDescending(p => p.Seconds)],
        };
    }

    /// <summary>
    /// Returns the buckets, per-player play time and heat map for the web charts.
    /// </summary>
    /// <param name="range">Trend range: day, week or month.</param>
    /// <param name="watts">Server power draw in watts, 0 = unknown (no kWh).</param>
    /// <param name="now">Current time, end of the range.</param>
    /// <returns>
    /// The trend data, or null for an unknown range.
    /// </returns>
    internal HistoryTrend? Trend(string range, int watts, DateTimeOffset now)
    {
        if (!Ranges.TryGetValue(range, out var r))
        {
            return null;
        }

        var from = now - (r.Len * r.Count);
        var t = new HistoryTrend { Range = range, From = from, BucketSeconds = (long)r.Len.TotalSeconds, OnlineBuckets = new long[r.Count], WakeBuckets = new int[r.Count], Heat = new long[7 * 24] };
        for (var i = 0; i < r.Count; i++)
        {
            var a = from + (r.Len * i);
            t.OnlineBuckets[i] = _data.Uptimes.Sum(u => Overlap(u.Start, u.End ?? now, a, a + r.Len));
            t.WakeBuckets[i] = Wakes(a, a + r.Len);
        }

        t.OnlineSeconds = t.OnlineBuckets.Sum();
        t.Wakes = t.WakeBuckets.Sum();
        t.SavedSeconds = AsleepSeconds(from, now);
        t.SavedKwh = watts > 0 ? Math.Round(t.SavedSeconds / 3600.0 * watts / 1000, 2) : null;
        Players(t, from, now);
        return t;
    }

    /// <summary>
    /// Returns a light version of <see cref="Summary"/> that runs on every ping showing a variable.
    /// </summary>
    /// <param name="now">Current time, open sessions count up to it.</param>
    /// <returns>
    /// Values for the MOTD variables, copies that do not change later.
    /// </returns>
    internal MotdHistory ForMotd(DateTimeOffset now)
    {
        var ended = _data.Uptimes.LastOrDefault(u => u.End is not null);
        var seen = _data.Players.Values.MaxBy(p => p.LastSeen);
        return new MotdHistory
        {
            LastRun = ended?.End - ended?.Start,
            AsleepSince = ended?.End,
            WokenBy = _data.Uptimes.LastOrDefault()?.By,
            BootSeconds = _data.Uptimes.LastOrDefault(u => u.BootSeconds is not null)?.BootSeconds,
            LastPlayer = seen?.Name,
            LastSeen = seen?.LastSeen,
            TopPlayer = _data.Players.Values.MaxBy(p => PlayedSeconds(p, now))?.Name,
            WakesWeek = Wakes(now - TimeSpan.FromDays(7), now),
            SavedSeconds = AsleepSeconds(now - TimeSpan.FromDays(30), now),
        };
    }

    private static long Overlap(DateTimeOffset s, DateTimeOffset e, DateTimeOffset from, DateTimeOffset to)
    {
        var a = s > from ? s : from;
        var b = e < to ? e : to;
        return b > a ? (long)(b - a).TotalSeconds : 0;
    }

    // all-time, the open session included
    private long PlayedSeconds(PlayerTotal p, DateTimeOffset now) =>
        p.Seconds + (long)_data.Sessions.Where(s => s.End is null && string.Equals(s.Name, p.Name, StringComparison.OrdinalIgnoreCase)).Sum(s => (now - s.Start).TotalSeconds);

    private WindowStats Window(DateTimeOffset now, TimeSpan len, int n)
    {
        var from = now - (len * n);
        var w = new WindowStats { OnlineBuckets = new long[n], PeakBuckets = new int[n], PlayerSeconds = PlayerSeconds(from, now, now) };
        for (var i = 0; i < n; i++)
        {
            var a = from + (len * i);
            w.OnlineBuckets[i] = _data.Uptimes.Sum(u => Overlap(u.Start, u.End ?? now, a, a + len));
            w.PeakBuckets[i] = Peak(a, a + len, now);
        }

        w.OnlineSeconds = w.OnlineBuckets.Sum();
        w.Peak = w.PeakBuckets.Max();
        foreach (var e in _data.Events.Where(e => e.Time >= from))
        {
            switch (e.Event)
            {
                case "wake_started":
                    w.Wakes++;
                    break;
                case "wake_denied_list" or "wake_denied_schedule":
                    w.Denied++;
                    break;
                case "wake_failed":
                    w.Failed++;
                    break;
            }
        }

        return w;
    }

    // most sessions open at once: at the window start or at any join inside it
    private int Peak(DateTimeOffset from, DateTimeOffset to, DateTimeOffset now) =>
        _data.Sessions.Select(s => s.Start).Where(t => t >= from && t < to).Append(from)
            .Max(t => _data.Sessions.Count(s => s.Start <= t && (s.End ?? now) > t));

    private Dictionary<string, long> PlayerSeconds(DateTimeOffset from, DateTimeOffset to, DateTimeOffset now)
    {
        var d = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in _data.Sessions)
        {
            var sec = Overlap(s.Start, s.End ?? now, from, to);
            if (sec > 0)
            {
                d[s.Name] = d.GetValueOrDefault(s.Name) + sec;
            }
        }

        return d;
    }

    // asleep time since there is data; before the first record nobody knows
    private long AsleepSeconds(DateTimeOffset from, DateTimeOffset now)
    {
        var first = _data.Uptimes.Select(u => u.Start).Concat(_data.Sessions.Select(s => s.Start)).DefaultIfEmpty(now).Min();
        var start = first > from ? first : from;
        return Math.Max(0, (long)(now - start).TotalSeconds - _data.Uptimes.Sum(u => Overlap(u.Start, u.End ?? now, start, now)));
    }

    private int Wakes(DateTimeOffset from, DateTimeOffset to) =>
        _data.Uptimes.Count(u => u.BootSeconds is not null && u.Start >= from && u.Start < to);

    private void Players(HistoryTrend t, DateTimeOffset from, DateTimeOffset now)
    {
        var by = new Dictionary<string, PlayerTrend>(StringComparer.OrdinalIgnoreCase);
        foreach (var s in _data.Sessions.Where(s => (s.End ?? now) > from))
        {
            var (a, b) = (s.Start > from ? s.Start : from, s.End ?? now);
            if (!by.TryGetValue(s.Name, out var p))
            {
                by[s.Name] = p = new PlayerTrend { Name = s.Name };
            }

            p.Sessions++;
            p.Seconds += Overlap(s.Start, b, from, now);
            t.Sessions.Add(new PlayerSession { Name = s.Name, Start = a, End = s.End });
            Heat(t.Heat, a, b);
        }

        t.Players = [.. by.Values.OrderByDescending(p => p.Seconds)];
    }

    // spreads one stretch over the local weekday x hour cells
    private void Heat(long[] heat, DateTimeOffset a, DateTimeOffset b)
    {
        while (a < b)
        {
            var local = TimeZoneInfo.ConvertTime(a, _zone);
            var next = a.AddSeconds(3600 - ((local.Minute * 60) + local.Second));
            var end = next < b ? next : b;
            heat[((((int)local.DayOfWeek + 6) % 7) * 24) + local.Hour] += (long)(end - a).TotalSeconds;
            a = end;
        }
    }
}
