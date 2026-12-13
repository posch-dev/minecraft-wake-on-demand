using McWod.Core;
using McWod.Core.Events;
using McWod.Core.Sleep;
using McWod.Notify.Webhook;
using McWod.Power.Server;
using Microsoft.Extensions.Logging;

namespace McWod.App.Webhook;

/// <summary>
/// Turns watcher events into webhook events: player events, schedule polling and known players.
/// </summary>
public sealed partial class WebhookHooks
{
    private static readonly TimeSpan Tick = TimeSpan.FromSeconds(20);
    private static readonly TimeSpan SoonLead = TimeSpan.FromMinutes(3);

    private readonly WebhookNotifier _notifier;
    private readonly ServerInstance _server;
    private readonly PlayerTracker _players;
    private readonly TimeProvider _time;
    private readonly ILogger<WebhookHooks> _log;
    private readonly string? _knownPath;
    private readonly HashSet<string> _known = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, DateTimeOffset> _joined = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();
    private bool _hadPlayers;
    private bool _scheduleInit;
    private bool _inOff;
    private bool _inOn;
    private bool _soon;

    /// <summary>
    /// Initializes a new instance of the <see cref="WebhookHooks"/> class. It hooks the server and the player tracker.
    /// </summary>
    /// <param name="notifier">The notifier that receives the events.</param>
    /// <param name="server">The server instance to watch.</param>
    /// <param name="players">The player tracker for join, leave, empty and full.</param>
    /// <param name="time">The clock, fake in tests.</param>
    /// <param name="log">The logger.</param>
    /// <param name="knownPlayersPath">The file with names seen before (for first join), or null to keep them in memory only.</param>
    public WebhookHooks(
        WebhookNotifier notifier, ServerInstance server, PlayerTracker players, TimeProvider time, ILogger<WebhookHooks> log, string? knownPlayersPath = null)
    {
        _notifier = notifier;
        _server = server;
        _players = players;
        _time = time;
        _log = log;
        _knownPath = knownPlayersPath;
        LoadKnown();
        server.Notable += (_, e) => notifier.Notify(e);
        server.StateChanged += (_, e) =>
        {
            if (e.Current == ServerState.Asleep)
            {
                lock (_lock)
                {
                    _joined.Clear();
                    _hadPlayers = false;
                }
            }
        };
        players.PlayerJoined += (_, e) => Joined(e.Name);
        players.PlayerLeft += (_, e) => Left(e.Name);
        players.ServerEmpty += (_, _) => Empty();
        players.ServerFull += (_, _) => Emit("server_full");
    }

    /// <summary>
    /// Passes on events of the handler and the DuckDNS updater to the notifier.
    /// </summary>
    /// <param name="source">The handler or updater that raised the event.</param>
    /// <param name="e">The webhook event to pass on.</param>
    public void Forward(object? source, WebhookEvent e) => _notifier.Notify(e);

    /// <summary>
    /// Checks the schedule every 20 seconds until cancelled.
    /// </summary>
    /// <param name="ct">The token that stops the schedule check.</param>
    /// <returns>
    /// A task that completes when the token is cancelled.
    /// </returns>
    public Task RunScheduleAsync(CancellationToken ct) => BackgroundTask.EveryAsync(
        Tick,
        _time,
        () =>
        {
            PollSchedule();
            return Task.CompletedTask;
        },
        ct);

    /// <summary>
    /// Runs one schedule check, where the first one only learns the current time slot.
    /// </summary>
    internal void PollSchedule()
    {
        var local = _time.GetLocalNow().DateTime;
        var s = _server.Config.Schedules;
        var offEnd = ScheduleWindows.ActiveEnd(s, "off", local);
        var onEnd = ScheduleWindows.ActiveEnd(s, "on", local);
        var toOff = ScheduleWindows.Until(s, "off", local);
        var soon = toOff is { } u && u > TimeSpan.Zero && u <= SoonLead;
        if (_scheduleInit)
        {
            if (offEnd is not null && !_inOff)
            {
                Emit("downtime_started", until: Hm(offEnd.Value));
            }

            if (onEnd is not null && !_inOn)
            {
                Emit("uptime_started", until: Hm(onEnd.Value));
            }

            if (soon && !_soon)
            {
                Emit("downtime_soon", until: Hm(local + toOff!.Value));
            }
        }

        (_scheduleInit, _inOff, _inOn, _soon) = (true, offEnd is not null, onEnd is not null, soon);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Known players file {Path}: {Error}")]
    private static partial void LogKnown(ILogger logger, string path, string error);

    private static string Hm(DateTime t) => t.ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture);

    private void Emit(string name, string? player = null, TimeSpan? duration = null, string? until = null) =>
        _notifier.Notify(new WebhookEvent
        {
            Name = name,
            Time = _time.GetUtcNow(),
            Player = player,
            Duration = duration,
            Until = until,
            Online = name.StartsWith("player_", StringComparison.Ordinal) || name == "server_full" ? _players.Players.Count : null,
            Max = _server.MaxPlayers,
        });

    private void Joined(string name)
    {
        bool first;
        lock (_lock)
        {
            _joined[name] = _time.GetUtcNow();
            _hadPlayers = true;
            first = _known.Add(name);
        }

        if (first)
        {
            SaveKnown(name);
        }

        Emit(first ? "player_first_join" : "player_join", name);
    }

    private void Left(string name)
    {
        TimeSpan? played = null;
        lock (_lock)
        {
            if (_joined.Remove(name, out var at))
            {
                played = _time.GetUtcNow() - at;
            }
        }

        Emit("player_leave", name, played);
    }

    private void Empty()
    {
        bool had;
        lock (_lock)
        {
            had = _hadPlayers;
            _hadPlayers = false;
        }

        // first poll with nobody on is no news, but the sleep timer runs
        if (had)
        {
            Emit("server_empty");
        }

        if (_server.Config.Sleep.Enabled)
        {
            Emit("sleep_soon", duration: TimeSpan.FromMinutes(_server.Config.Sleep.IdleMinutes));
        }
    }

    private void LoadKnown()
    {
        if (_knownPath is null || !File.Exists(_knownPath))
        {
            return;
        }

        try
        {
            _known.UnionWith(File.ReadAllLines(_knownPath).Where(l => l.Length > 0));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            LogKnown(_log, _knownPath, e.Message);
        }
    }

    private void SaveKnown(string name)
    {
        if (_knownPath is null)
        {
            return;
        }

        try
        {
            File.AppendAllText(_knownPath, name + "\n");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            LogKnown(_log, _knownPath, e.Message);
        }
    }
}
