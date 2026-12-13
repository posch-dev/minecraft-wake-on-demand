using System.Text.Json;
using System.Threading.Channels;
using McWod.App.Control;
using McWod.App.Dashboard;
using McWod.Core.Config;
using McWod.Players;

namespace McWod.Web;

/// <summary>
/// Keeps the dashboard data fresh while somebody watches and pushes it as SSE, reading over SSH only then.
/// </summary>
internal sealed class DashboardService
{
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ReloadWait = TimeSpan.FromMilliseconds(700);
    private static readonly TimeSpan Settle = TimeSpan.FromMilliseconds(200);

    private readonly DashboardFeed _feed;
    private readonly ServerConfig _server;
    private readonly TimeProvider _time;
    private readonly Channel<bool> _poke = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
    private readonly ControlHandler _handle;
    private string? _frame;
    private string? _detailsFor;
    private Dictionary<string, PlayerDetail>? _details;

    /// <summary>
    /// Initializes a new instance of the <see cref="DashboardService"/> class. It needs the control handler, the live server section, the stream hub and a clock.
    /// </summary>
    /// <param name="handle">The handler that runs control commands.</param>
    /// <param name="server">The live server section of the config.</param>
    /// <param name="live">The hub of the open event streams.</param>
    /// <param name="time">The clock.</param>
    public DashboardService(ControlHandler handle, ServerConfig server, LiveEvents live, TimeProvider time)
    {
        _handle = handle;
        _feed = new DashboardFeed((r, ct) => handle(r.Cmd, r.Args ?? [], ct));
        _server = server;
        Live = live;
        _time = time;
    }

    /// <summary>
    /// Gets the hub of open event streams.
    /// </summary>
    public LiveEvents Live { get; }

    /// <summary>
    /// Gets the latest dashboard data, used for the lock checks.
    /// </summary>
    public DashboardSnapshot Snapshot => _feed.Snapshot;

    /// <summary>
    /// Opens a stream that starts with the last dashboard frame and gets a fresh one right after.
    /// </summary>
    /// <returns>
    /// A channel that receives the SSE frames of the new stream.
    /// </returns>
    public Channel<string> Join()
    {
        var ch = Live.Join(_frame);
        Poke();
        return ch;
    }

    /// <summary>
    /// Requests another read of the data soon, for example after an action.
    /// </summary>
    public void Poke() => _poke.Writer.TryWrite(true);

    /// <summary>
    /// Requests a read once the config reloader (500 ms debounce) has taken a saved config.yml.
    /// </summary>
    public void PokeAfterReload() => _ = Task.Delay(ReloadWait).ContinueWith(_ => Poke(), TaskScheduler.Default);

    /// <summary>
    /// Forwards control events and refreshes on them until cancelled.
    /// </summary>
    /// <param name="events">The stream of control events to forward.</param>
    /// <param name="ct">The token that stops the loop.</param>
    /// <returns>
    /// A task that completes when the token is cancelled.
    /// </returns>
    public async Task RunAsync(IAsyncEnumerable<ControlEvent> events, CancellationToken ct)
    {
        var forward = ForwardAsync(events, ct);
        try
        {
            await RefreshLoopAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // shutdown
        }

        await forward.ConfigureAwait(false);
    }

    private async Task ForwardAsync(IAsyncEnumerable<ControlEvent> events, CancellationToken ct)
    {
        try
        {
            await foreach (var ev in events.WithCancellation(ct).ConfigureAwait(false))
            {
                Live.Publish(ev.Event, JsonSerializer.Serialize(ev, ControlJsonContext.Default.ControlEvent));
                if (ev.Log is { } entry)
                {
                    Live.Publish("log_line", JsonSerializer.Serialize(LogLine.From(entry), WebJsonContext.Default.LogLine));
                }

                Poke();
            }
        }
        catch (OperationCanceledException)
        {
            // shutdown
        }
    }

    // head and colour only change with who is on: one read when that set changes, a failed one is tried again next round
    private async Task RefreshDetailsAsync(CancellationToken ct)
    {
        var online = _feed.Snapshot.Status?.Players ?? [];
        var key = string.Join(',', online);
        if (key == _detailsFor)
        {
            return;
        }

        if (online.Length == 0)
        {
            (_detailsFor, _details) = (key, null);
        }
        else if (await _handle("player-details", ["online"], ct).ConfigureAwait(false) is PlayerDetailsReply reply)
        {
            (_detailsFor, _details) = (key, reply.Details.ToDictionary(d => d.Name, StringComparer.OrdinalIgnoreCase));
        }
    }

    // wakes on a poke or every 15 s, idle when nobody watches; shortcut: a slow SSH read holds the light refresh back, split if it hurts
    private async Task RefreshLoopAsync(CancellationToken ct)
    {
        var heavyAt = DateTimeOffset.MinValue;
        while (true)
        {
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
            wait.CancelAfter(Every);
            try
            {
                await _poke.Reader.ReadAsync(wait.Token).ConfigureAwait(false);
                await Task.Delay(Settle, ct).ConfigureAwait(false);
                _poke.Reader.TryRead(out _);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                // the 15 s timer
            }

            if (Live.Count == 0)
            {
                continue;
            }

            await _feed.RefreshAsync(ct).ConfigureAwait(false);
            if (_time.GetUtcNow() - heavyAt >= Every)
            {
                heavyAt = _time.GetUtcNow();
                await _feed.RefreshHeavyAsync(false, ct).ConfigureAwait(false);
            }

            await RefreshDetailsAsync(ct).ConfigureAwait(false);
            var json = JsonSerializer.Serialize(DashboardView.Build(_feed.Snapshot, _server, _time.GetLocalNow(), _details), WebJsonContext.Default.DashboardView);
            _frame = LiveEvents.Frame("dashboard", json);
            Live.Publish("dashboard", json);
        }
    }
}
