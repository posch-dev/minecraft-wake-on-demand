using McWod.App.Control;

namespace McWod.App.Dashboard;

/// <summary>
/// Reads the control API for the dashboard, calling cheap endpoints often and the SSH-backed ones (stats, props) rarely and only while online.
/// </summary>
public sealed class DashboardFeed
{
    /// <summary>
    /// Gets the number of tps and mspt readings kept for the sparklines.
    /// </summary>
    internal const int Keep = 12;

    private readonly Func<ControlRequest, CancellationToken, Task<ControlResponse>> _send;
    private readonly object _lock = new();
    private DashboardSnapshot _snap = new();
    private bool _wasOnline;

    /// <summary>
    /// Initializes a new instance of the <see cref="DashboardFeed"/> class. It needs the delegate that sends a control request and returns the response.
    /// </summary>
    /// <param name="send">The function that sends one control call; it throws IOException when McWOD is unreachable.</param>
    public DashboardFeed(Func<ControlRequest, CancellationToken, Task<ControlResponse>> send) => _send = send;

    /// <summary>
    /// Gets the latest data read from the control API.
    /// </summary>
    public DashboardSnapshot Snapshot
    {
        get
        {
            lock (_lock)
            {
                return _snap;
            }
        }
    }

    /// <summary>
    /// Reads state, history and events, which are all answered in-process on the McWOD side without SSH.
    /// </summary>
    /// <param name="ct">The token that cancels the refresh.</param>
    /// <returns>
    /// A task that completes when the refresh is done.
    /// </returns>
    public async Task RefreshAsync(CancellationToken ct)
    {
        try
        {
            var st = await _send(new ControlRequest { Cmd = "status" }, ct).ConfigureAwait(false);
            var h = await _send(new ControlRequest { Cmd = "history" }, ct).ConfigureAwait(false);
            var ev = await _send(new ControlRequest { Cmd = "events", Args = ["200"] }, ct).ConfigureAwait(false);
            Mod(s => s with { Connected = true, Error = null, Status = st as StatusReply, History = (h as HistoryReply)?.History ?? s.History, Events = (ev as EventsReply)?.Events ?? s.Events });
        }
        catch (IOException e)
        {
            Mod(s => s with { Connected = false, Error = e.Message });
        }
    }

    /// <summary>
    /// Reads stats and props, each of which opens an SSH connection to the server PC, so it only runs while online.
    /// </summary>
    /// <param name="force">True to read again even when the properties are known.</param>
    /// <param name="ct">The token that cancels the refresh.</param>
    /// <returns>
    /// A task that completes when the heavy refresh is done.
    /// </returns>
    public async Task RefreshHeavyAsync(bool force, CancellationToken ct)
    {
        var online = Snapshot.Status?.State == "online";
        var fresh = online && !_wasOnline;
        _wasOnline = online;
        if (!online)
        {
            Mod(s => s with { Stats = null });
            return;
        }

        try
        {
            var s = await _send(new ControlRequest { Cmd = "stats" }, ct).ConfigureAwait(false);
            if (s is StatsReply { Stats: { } st })
            {
                Mod(s => s with { Stats = st, TpsHistory = Push(s.TpsHistory, st.Tps), MsptHistory = Push(s.MsptHistory, st.Mspt) });
            }

            if (force || fresh || Snapshot.Props is null)
            {
                var p = await _send(new ControlRequest { Cmd = "props" }, ct).ConfigureAwait(false);
                if (p is PropsReply pr)
                {
                    Mod(s => s with { Props = pr.Props });
                }
            }
        }
        catch (IOException)
        {
            // light data still works, next round tries again
        }
    }

    private static IReadOnlyList<double> Push(IReadOnlyList<double> old, double? v) =>
        v is null ? old : [.. old.TakeLast(Keep - 1), v.Value];

    // light and heavy refresh run side by side
    private void Mod(Func<DashboardSnapshot, DashboardSnapshot> change)
    {
        lock (_lock)
        {
            _snap = change(_snap);
        }
    }
}
