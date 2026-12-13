using System.Diagnostics.CodeAnalysis;
using McWod.Core;
using McWod.Core.Sleep;
using McWod.Look;
using McWod.Notify.History;
using McWod.Power.Server;
using McWod.Worlds.Admin;
using Microsoft.Extensions.Logging;

namespace McWod.App.Look;

/// <summary>
/// Collects the values of the MOTD variables while the server runs and keeps the last ones. <see cref="Values"/> only reads memory, so a ping never waits for SSH or rcon.
/// </summary>
[SuppressMessage("Reliability", "CA1001", Justification = "SemaphoreSlim w/o wait handle, nothing to dispose")]
public sealed class MotdSource
{
    // every command is its own ssh login, too much for a pi every few seconds
    private static readonly TimeSpan Tick = TimeSpan.FromMinutes(5);

    // the wrapper runs du over the worlds
    private static readonly TimeSpan SlowEvery = TimeSpan.FromMinutes(15);
    private static readonly string[] UsedProps = ["level-name", "difficulty", "gamemode", "hardcore", "pvp", "max-players", "online-mode", "env.TYPE"];

    private readonly ServerInstance _server;
    private readonly PlayerTracker _players;
    private readonly ServerAdmin _admin;
    private readonly HistoryStore _history;
    private readonly TimeProvider _time;
    private readonly MotdFile _file;
    private readonly MotdGame _game;
    private readonly Lock _lock = new();

    // one read at a time, an old one can't overwrite a newer one
    private readonly SemaphoreSlim _gate = new(1, 1);
    private MotdMemory _memory;
    private DateTimeOffset _slowAt;
    private string? _wokenBy;
    private volatile bool _propsDue = true;
    private volatile bool _worldsDue = true;

    /// <summary>
    /// Initializes a new instance of the <see cref="MotdSource"/> class. It loads the last values and hooks the events.
    /// </summary>
    /// <param name="server">The server instance for state and version.</param>
    /// <param name="players">The tracker of who is online.</param>
    /// <param name="admin">The admin client for props, worlds and rcon; its changes are read again at once.</param>
    /// <param name="history">The store of past sessions.</param>
    /// <param name="path">The file for the last values, or null to keep them in memory only.</param>
    /// <param name="time">The clock, fake in tests.</param>
    /// <param name="log">The logger.</param>
    public MotdSource(ServerInstance server, PlayerTracker players, ServerAdmin admin, HistoryStore history, string? path, TimeProvider time, ILogger<MotdSource> log)
    {
        _server = server;
        _players = players;
        _admin = admin;
        _history = history;
        _time = time;
        _file = new MotdFile(path, log);
        _game = new MotdGame(admin);
        _memory = _file.Load() ?? new MotdMemory();
        KnownMax();
        server.StateChanged += (_, e) =>
        {
            if (e.Previous == ServerState.Online)
            {
                Save();
            }
            else if (e.Current == ServerState.Online)
            {
                _propsDue = _worldsDue = true;
                _ = PollAsync(CancellationToken.None);
            }
        };
        server.Notable += (_, e) =>
        {
            if (e.Name == "wake_started")
            {
                _wokenBy = e.Who ?? string.Empty;
            }
        };
        admin.Notable += (_, e) =>
        {
            if (e.Name == "backup_done")
            {
                Update(m => m with { LastBackup = e.Time });
                Save();
            }
        };
        admin.Changed += verb => _ = ChangedAsync(verb);
    }

    /// <summary>
    /// Gets the level-name as last known without SSH. Null means it was never seen.
    /// </summary>
    public string? KnownWorld => _memory.Props.GetValueOrDefault("level-name");

    /// <summary>
    /// Reads every 5 minutes until cancelled, and once when the server comes online.
    /// </summary>
    /// <param name="ct">The token that stops reading.</param>
    /// <returns>
    /// A task that completes when the token is cancelled.
    /// </returns>
    public Task RunAsync(CancellationToken ct) => BackgroundTask.EveryAsync(Tick, _time, () => PollAsync(ct), ct);

    /// <summary>
    /// Returns the MOTD variable names with their text as it is now.
    /// </summary>
    /// <returns>
    /// A dictionary with one entry per variable.
    /// </returns>
    public IReadOnlyDictionary<string, string> Values() => MotdVariables.Values(Facts());

    /// <summary>
    /// Returns online-mode from the saved values or one props read. Unknown stays true so the login is checked.
    /// </summary>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>
    /// False only when the server is known to be cracked; otherwise, true.
    /// </returns>
    public async Task<bool> OnlineModeAsync(CancellationToken ct)
    {
        if (!_memory.Props.ContainsKey("online-mode"))
        {
            _propsDue = true;
            await ReadDueAsync(ct).ConfigureAwait(false);
        }

        return _memory.Props.GetValueOrDefault("online-mode") != "false";
    }

    /// <summary>
    /// Does one read, which is skipped unless the server is online.
    /// </summary>
    /// <param name="ct">The token that cancels the read.</param>
    /// <returns>
    /// A task that completes when the read is done.
    /// </returns>
    internal async Task PollAsync(CancellationToken ct)
    {
        if (_server.State != ServerState.Online)
        {
            // after a restart nobody knows if there is a world: one read once the PC answers, never a wake
            if (_admin.HasWorld is null && !await _server.PcAsleepAsync(ct).ConfigureAwait(false))
            {
                _worldsDue = true;
                await ReadDueAsync(ct).ConfigureAwait(false);
            }

            return;
        }

        if (_time.GetUtcNow() - _slowAt >= SlowEvery)
        {
            _slowAt = _time.GetUtcNow();
            _propsDue = _worldsDue = true;
        }

        await ReadDueAsync(ct).ConfigureAwait(false);
        await ReadGameAsync(ct).ConfigureAwait(false);
    }

    // no log line: the player poll already tells every 15 s when the server does not answer
    private static async Task TryAsync(Func<Task> read, Action failed)
    {
        try
        {
            await read().ConfigureAwait(false);
        }
        catch (BackendException)
        {
            failed();
        }
    }

    // the PC is up then, also with Minecraft stopped
    private Task ChangedAsync(string verb)
    {
        var world = verb.StartsWith("world-", StringComparison.Ordinal);
        if (!world && verb is not ("props-set" or "set-type"))
        {
            return Task.CompletedTask;
        }

        _propsDue = true;
        _worldsDue |= world;
        return ReadDueAsync(CancellationToken.None);
    }

    private async Task ReadDueAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_propsDue)
            {
                _propsDue = false;
                await TryAsync(() => ReadPropsAsync(ct), () => _propsDue = true).ConfigureAwait(false);
            }

            if (_worldsDue)
            {
                _worldsDue = false;
                await TryAsync(() => ReadWorldsAsync(ct), () => _worldsDue = true).ConfigureAwait(false);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task ReadPropsAsync(CancellationToken ct)
    {
        var props = await _admin.PropsAsync(ct).ConfigureAwait(false);
        var used = UsedProps.Where(props.ContainsKey).ToDictionary(k => k, k => props[k], StringComparer.Ordinal);
        used["level-name"] = AdminShell.CurrentWorld(props);
        Update(m => m with { Props = used });
        KnownMax();
        Save();
    }

    private void KnownMax() => _server.KnownMax = int.TryParse(_memory.Props.GetValueOrDefault("max-players"), out var n) && n >= 0 ? n : null;

    // worlds that are gone or brand new lose their values, the name may come back with another seed
    private async Task ReadWorldsAsync(CancellationToken ct)
    {
        await TryAsync(() => ReadBackupsAsync(ct), () => { }).ConfigureAwait(false);
        var list = await _admin.WorldsAsync(ct).ConfigureAwait(false);
        Update(m => m with
        {
            Worlds = list.Worlds.Where(w => !w.IsNew).ToDictionary(w => w.Name, w => (m.Worlds.GetValueOrDefault(w.Name) ?? new MotdWorld()) with { SizeBytes = w.SizeBytes }, StringComparer.Ordinal),
        });
        Save();
    }

    // compose only, the others refuse and keep nothing
    private async Task ReadBackupsAsync(CancellationToken ct)
    {
        var last = (await _admin.Backups.ListAsync(ct).ConfigureAwait(false)).Last;
        Update(m => m with { LastBackup = last ?? m.LastBackup });
    }

    // what only the running game knows; a command the server lacks changes nothing
    private async Task ReadGameAsync(CancellationToken ct)
    {
        if (_memory.Props.GetValueOrDefault("level-name") is not { } world)
        {
            return;
        }

        Update(await _game.ReadAsync(world, _memory.Worlds.GetValueOrDefault(world)?.Seed, _server.Version?.Name, ct).ConfigureAwait(false));
    }

    private MotdFacts Facts()
    {
        var now = _time.GetLocalNow();
        var state = _server.State;
        var past = _history.ForMotd();
        var memory = _memory;
        var world = memory.Props.GetValueOrDefault("level-name");
        return new MotdFacts
        {
            Now = now,
            State = state,
            Version = _server.Version?.Name,
            Uptime = now - _server.OnlineSince ?? past.LastRun,
            Memory = memory,
            World = world,
            WorldValues = world is null ? new MotdWorld() : memory.Worlds.GetValueOrDefault(world) ?? new MotdWorld(),
            SavedPvp = world is null ? null : _admin.Gameplay.Saved(world, "pvp"),
            Players = state == ServerState.Online ? _players.Players : [],
            MaxPlayers = _server.MaxPlayers,
            Past = past,
            WokenBy = _wokenBy,
            NextStart = Next("on"),
            NextStop = Next("off"),
            Until = _server.ForcedOffUntil() ?? _server.WakeSuspension.UntilText(),
        };

        DateTimeOffset? Next(string mode) =>
            ScheduleWindows.NextStart(_server.Config.Schedules, mode, now.DateTime) is { } t ? new DateTimeOffset(t, _time.LocalTimeZone.GetUtcOffset(t)) : null;
    }

    private void Update(Func<MotdMemory, MotdMemory> change)
    {
        lock (_lock)
        {
            _memory = change(_memory);
        }
    }

    // day and tps alone are not worth a write each time (sd card), they go along when the server stops
    private void Save()
    {
        lock (_lock)
        {
            _file.Save(_memory);
        }
    }
}
