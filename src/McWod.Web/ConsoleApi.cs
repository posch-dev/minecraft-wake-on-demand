using System.Globalization;
using System.Text.Json;
using System.Threading.Channels;
using McWod.App.Control;
using McWod.App.Dashboard;
using McWod.App.Look;
using McWod.App.Players;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace McWod.Web;

/// <summary>
/// Serves the console tail (SSE), RCON commands and the log history; live log rows come on /api/events.
/// </summary>
internal static class ConsoleApi
{
    // the history keeps 5000 at most, the page filters and searches them all
    private const string Backlog = "5000";

    /// <summary>
    /// Adds /api/console, /api/rcon and /api/log, behind the login gate like every /api path.
    /// </summary>
    /// <param name="app">The web application the routes are added to, before the fallback route.</param>
    /// <param name="handle">The handler that runs control commands.</param>
    /// <param name="console">The factory of the console tail, ControlServer.ConsoleEventsAsync.</param>
    /// <param name="dashboard">The dashboard service, providing the version, online players and history for the completion.</param>
    public static void Map(WebApplication app, ControlHandler handle, Func<CancellationToken, IAsyncEnumerable<ControlEvent>> console, DashboardService dashboard)
    {
        app.MapGet("/api/console/complete", c => CompleteAsync(c, dashboard));
        app.MapPost("/api/console/format", FormatAsync);
        app.MapGet("/api/console", c => TailAsync(c, console));
        app.MapPost("/api/rcon", c => RconAsync(c, handle));
        app.MapGet("/api/log", c => LogAsync(c, handle));
    }

    // own SSH tail per tab; the stream ends with console_end and the client must not reconnect blindly
    private static async Task TailAsync(HttpContext c, Func<CancellationToken, IAsyncEnumerable<ControlEvent>> console)
    {
        using var ends = DashboardApi.Ends(c);
        var frames = Channel.CreateBounded<string>(new BoundedChannelOptions(1000) { FullMode = BoundedChannelFullMode.DropOldest });
        var pump = Task.Run(
            async () =>
            {
                try
                {
                    await foreach (var ev in console(ends.Token).ConfigureAwait(false))
                    {
                        frames.Writer.TryWrite(LiveEvents.Frame(ev.Event, JsonSerializer.Serialize(ev, ControlJsonContext.Default.ControlEvent)));
                    }
                }
                catch (OperationCanceledException)
                {
                    // tab closed
                }
                finally
                {
                    frames.Writer.TryComplete();
                }
            },
            CancellationToken.None);
        try
        {
            await DashboardApi.PumpAsync(c, frames.Reader, ends.Token).ConfigureAwait(false);
        }
        finally
        {
            await ends.CancelAsync().ConfigureAwait(false);
            await pump.ConfigureAwait(false);
        }
    }

    private static Task CompleteAsync(HttpContext c, DashboardService dashboard)
    {
        var snap = dashboard.Snapshot;
        var names = PlayerNames.Merge(snap.Status?.Players ?? [], snap.History?.Players ?? []).Select(e => e.Name);
        return Respond.Json(c, new ConsoleCompletion(ConsoleCommands.For(snap.Status?.Version), [.. names]), WebJsonContext.Default.ConsoleCompletion);
    }

    // colour is empty for "default", the page keeps its own text colour
    private static async Task FormatAsync(HttpContext c)
    {
        if (await Respond.Body(c, WebJsonContext.Default.ConsoleFormatRequest).ConfigureAwait(false) is not { } body)
        {
            return;
        }

        var runs = MotdRuns.Console(body.Lines).Select(l => l.Select(r => new MotdRun(r.Text, r.Color, r.Format)).ToArray()).ToArray();
        await Respond.Json(c, runs, WebJsonContext.Default.MotdRunArrayArray).ConfigureAwait(false);
    }

    private static async Task RconAsync(HttpContext c, ControlHandler handle)
    {
        var req = await Respond.Read(c, WebJsonContext.Default.RconRequest).ConfigureAwait(false);
        var command = req?.Command.Trim().TrimStart('/');
        if (string.IsNullOrEmpty(command))
        {
            await Respond.Text(c, StatusCodes.Status400BadRequest, "Command is empty.").ConfigureAwait(false);
            return;
        }

        await WebHost.Command(c, handle, "rcon", command).ConfigureAwait(false);
    }

    private static async Task LogAsync(HttpContext c, ControlHandler handle)
    {
        var reply = await handle("events", [Backlog], c.RequestAborted).ConfigureAwait(false);
        await Respond.Json(c, ((reply as EventsReply)?.Events ?? []).Select(LogLine.From).ToArray(), WebJsonContext.Default.LogLineArray).ConfigureAwait(false);
    }
}
