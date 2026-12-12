using McWod.Core;
using McWod.Players;
using McWod.Remote.Backend;
using Microsoft.Extensions.Logging;

namespace McWod.Power.Server;

/// <summary>
/// Polls "minecraft:list" (else "list") via RCON while the server is online and raises join, leave, empty and full events.
/// </summary>
public sealed partial class PlayerTracker
{
    private const string PlainList = "list";

    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan FastInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan FastFor = TimeSpan.FromSeconds(60);

    private readonly ServerInstance _server;
    private readonly IServerBackend _backend;
    private readonly TimeProvider _time;
    private readonly ILogger<PlayerTracker> _log;
    private HashSet<string> _players = new(StringComparer.Ordinal);
    private bool _known;
    private bool _wasFull;
    private DateTimeOffset _fastUntil;
    private DateTimeOffset _nextPoll;
    private string _listCommand = "minecraft:list"; // plugins like Essentials override plain "list"

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayerTracker"/> class.
    /// </summary>
    /// <param name="server">The instance that is polled only while online and whose max players decide when it is full.</param>
    /// <param name="backend">The backend that runs the list command over RCON.</param>
    /// <param name="time">The clock, replaced by a fake in tests.</param>
    /// <param name="log">The logger for this part's state and failure messages.</param>
    public PlayerTracker(ServerInstance server, IServerBackend backend, TimeProvider time, ILogger<PlayerTracker> log)
    {
        _server = server;
        _backend = backend;
        _time = time;
        _log = log;
    }

    /// <summary>
    /// Raised when a name appeared in the player list.
    /// </summary>
    public event EventHandler<PlayerEventArgs>? PlayerJoined;

    /// <summary>
    /// Raised when a name left the player list.
    /// </summary>
    public event EventHandler<PlayerEventArgs>? PlayerLeft;

    /// <summary>
    /// Raised when the proxy passed a login on. The name is not known yet.
    /// </summary>
    public event EventHandler? LoginSeen;

    /// <summary>
    /// Raised when the player count hit 0, also on the first poll after going online.
    /// </summary>
    public event EventHandler? ServerEmpty;

    /// <summary>
    /// Raised when the player count reached max_players.
    /// </summary>
    public event EventHandler? ServerFull;

    /// <summary>
    /// Gets the player names from the last poll, empty while the server is not online.
    /// </summary>
    public IReadOnlyCollection<string> Players => _players;

    /// <summary>
    /// Notes a login forwarded by the proxy, which gives the idle timer a short grace and polls every 2 seconds for a minute so short visits show up.
    /// </summary>
    public void NoteLogin()
    {
        PollSoon();
        LoginSeen?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Polls at the next tick after a login came or its connection ended, then every 2 seconds for a minute because the list can lag behind.
    /// </summary>
    public void PollSoon()
    {
        _fastUntil = _time.GetUtcNow() + FastFor;
        _nextPoll = default;
    }

    /// <summary>
    /// Polls every 15 seconds, or every 2 seconds after a login or leave, until cancelled.
    /// </summary>
    /// <param name="ct">The token that stops the polling loop.</param>
    /// <returns>
    /// A task that completes when the token is cancelled.
    /// </returns>
    public Task RunAsync(CancellationToken ct) => BackgroundTask.EveryAsync(FastInterval, _time, () => TickAsync(ct), ct);

    /// <summary>
    /// Polls if it is time to.
    /// </summary>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task that completes after the poll, or at once when it is not time yet.
    /// </returns>
    internal Task TickAsync(CancellationToken ct)
    {
        var now = _time.GetUtcNow();
        if (now < _nextPoll)
        {
            return Task.CompletedTask;
        }

        _nextPoll = now + (now < _fastUntil ? FastInterval : Interval);
        return PollAsync(ct);
    }

    /// <summary>
    /// Runs one poll, which is skipped unless the server is Online.
    /// </summary>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task that completes after the poll and the events it raised.
    /// </returns>
    internal async Task PollAsync(CancellationToken ct)
    {
        if (_server.State != ServerState.Online)
        {
            // forget all, next online starts fresh
            _players = new(StringComparer.Ordinal);
            _known = false;
            _wasFull = false;
            return;
        }

        if (await ReadNamesAsync(ct).ConfigureAwait(false) is not { } names)
        {
            return;
        }

        var now = new HashSet<string>(names, StringComparer.Ordinal);

        // list is current while the events fire, listeners read the count
        var before = _players;
        _players = now;
        foreach (var n in now.Except(before).ToList())
        {
            LogJoined(_log, n);
            PlayerJoined?.Invoke(this, new PlayerEventArgs(n));
        }

        foreach (var n in before.Except(now).ToList())
        {
            LogLeft(_log, n);
            PlayerLeft?.Invoke(this, new PlayerEventArgs(n));
        }

        var wasEmpty = _known && before.Count == 0;
        _known = true;
        if (now.Count == 0 && !wasEmpty)
        {
            ServerEmpty?.Invoke(this, EventArgs.Empty);
        }

        var max = _server.MaxPlayers;
        var full = max > 0 && now.Count >= max;
        if (full && !_wasFull)
        {
            ServerFull?.Invoke(this, EventArgs.Empty);
        }

        _wasFull = full;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Player joined: {Name}")]
    private static partial void LogJoined(ILogger logger, string name);

    [LoggerMessage(Level = LogLevel.Information, Message = "Player left: {Name}")]
    private static partial void LogLeft(ILogger logger, string name);

    [LoggerMessage(Level = LogLevel.Warning, Message = "RCON list failed: {Reason}")]
    private static partial void LogFailed(ILogger logger, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "RCON list reply not understood, skipping")]
    private static partial void LogUnknown(ILogger logger);

    private async Task<IReadOnlyList<string>?> ReadNamesAsync(CancellationToken ct)
    {
        try
        {
            var names = await TryListAsync(_listCommand, ct).ConfigureAwait(false);
            if (names is null && _listCommand != PlainList)
            {
                // prefix is Bukkit/Paper only, vanilla/Fabric/Forge know just "list"
                names = await TryListAsync(PlainList, ct).ConfigureAwait(false);
                if (names is not null)
                {
                    _listCommand = PlainList;
                }
            }

            if (names is null)
            {
                LogUnknown(_log);
            }

            return names;
        }
        catch (BackendException e)
        {
            LogFailed(_log, e.Message);

            // container may be gone without us noticing; Refresh only acts on an unanswered ping
            await _server.RefreshAsync(ct).ConfigureAwait(false);
            return null;
        }
    }

    private async Task<IReadOnlyList<string>?> TryListAsync(string command, CancellationToken ct) =>
        PlayerListParser.Parse(await _backend.RconAsync(command, ct).ConfigureAwait(false));
}
