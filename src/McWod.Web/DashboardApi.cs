using System.Diagnostics;
using System.Text;
using System.Threading.Channels;
using McWod.App.Control;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace McWod.Web;

/// <summary>
/// Serves the live event stream (SSE) and the dashboard buttons.
/// </summary>
internal static class DashboardApi
{
    // keeps proxies and dead clients honest
    private static readonly TimeSpan Heartbeat = TimeSpan.FromSeconds(20);

    // how long a stream may outlive its login; asks the file, so mcwod web-password counts too
    private static readonly TimeSpan LoginCheck = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Adds /api/events and /api/actions, behind the login gate like every /api path.
    /// </summary>
    /// <param name="app">The web application the routes are added to, before the fallback route.</param>
    /// <param name="service">The dashboard service providing the data and the streams.</param>
    /// <param name="handle">The handler that runs control commands.</param>
    public static void Map(WebApplication app, DashboardService service, ControlHandler handle)
    {
        app.MapGet("/api/events", c => StreamAsync(c, service));
        app.MapPost("/api/actions/{name}", c => ActAsync(c, service, handle, (string)c.Request.RouteValues["name"]!, null));
        app.MapPost("/api/actions/wake-suspend/{minutes:int}", c => ActAsync(c, service, handle, "wake-suspend", Convert.ToInt32(c.Request.RouteValues["minutes"], System.Globalization.CultureInfo.InvariantCulture)));
    }

    /// <summary>
    /// Creates the cancellation source for a stream, cancelled when the client leaves or the app stops, so Kestrel does not wait for the stream on shutdown.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <returns>
    /// A cancellation source for the stream that the caller disposes.
    /// </returns>
    internal static CancellationTokenSource Ends(HttpContext c) =>
        CancellationTokenSource.CreateLinkedTokenSource(c.RequestAborted, c.RequestServices.GetRequiredService<IHostApplicationLifetime>().ApplicationStopping);

    /// <summary>
    /// Writes ready SSE frames with a heartbeat until the channel ends, the login is gone or the token is cancelled.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="frames">The channel reader that supplies the ready SSE frames.</param>
    /// <param name="ct">The token that is cancelled when the client leaves or the app stops.</param>
    /// <returns>
    /// A task that completes when the stream is over.
    /// </returns>
    internal static async Task PumpAsync(HttpContext c, ChannelReader<string> frames, CancellationToken ct)
    {
        c.Response.ContentType = "text/event-stream";
        c.Response.Headers.CacheControl = "no-store";
        c.Response.Headers["X-Accel-Buffering"] = "no";
        try
        {
            await WriteAsync(c, "retry: 3000\n\n", ct).ConfigureAwait(false);
            var quiet = Stopwatch.StartNew();
            while (LoginApi.StillIn(c))
            {
                using var tick = CancellationTokenSource.CreateLinkedTokenSource(ct);
                tick.CancelAfter(LoginCheck);
                try
                {
                    await foreach (var frame in frames.ReadAllAsync(tick.Token).ConfigureAwait(false))
                    {
                        await WriteAsync(c, frame, ct).ConfigureAwait(false);
                        quiet.Restart();
                        tick.Token.ThrowIfCancellationRequested();
                    }

                    return;
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    if (quiet.Elapsed >= Heartbeat)
                    {
                        await WriteAsync(c, ": ping\n\n", ct).ConfigureAwait(false);
                        quiet.Restart();
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // tab closed
        }
    }

    private static async Task StreamAsync(HttpContext c, DashboardService service)
    {
        using var ends = Ends(c);
        var ch = service.Join();
        try
        {
            await PumpAsync(c, ch.Reader, ends.Token).ConfigureAwait(false);
        }
        finally
        {
            service.Live.Leave(ch);
        }
    }

    private static async Task WriteAsync(HttpContext c, string text, CancellationToken ct)
    {
        await c.Response.Body.WriteAsync(Encoding.UTF8.GetBytes(text), ct).ConfigureAwait(false);
        await c.Response.Body.FlushAsync(ct).ConfigureAwait(false);
    }

    private static async Task WakeInBackgroundAsync(ControlHandler handle, string[] args, DashboardService service)
    {
        try
        {
            await handle("wake", args, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException)
        {
            // the failure shows in the events and status
        }

        service.Poke();
    }

    // minutes only for wake-suspend; 404 unknown, 409 locked or failed (the reason is the body), else the control reply
    private static async Task ActAsync(HttpContext c, DashboardService service, ControlHandler handle, string name, int? minutes)
    {
        // the snapshot is only fed while a browser watches, so ask the live state
        var status = await handle("status", [], c.RequestAborted).ConfigureAwait(false) as StatusReply;
        var (cmd, args, reason) = minutes is { } m
            ? (DashboardActions.HoldAllowed(m) ? "wake-suspend" : null, [m.ToString(System.Globalization.CultureInfo.InvariantCulture)], (string?)null)
            : DashboardActions.Find(name, status);
        if (cmd is null)
        {
            await Respond.Text(c, StatusCodes.Status404NotFound, "Unknown action.").ConfigureAwait(false);
            return;
        }

        if (reason is not null)
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, char.ToUpperInvariant(reason[0]) + reason[1..] + ".").ConfigureAwait(false);
            return;
        }

        if (cmd == "wake")
        {
            if (status?.ForcedOffUntil is { } until && args is not ["force"])
            {
                await Respond.Text(c, StatusCodes.Status409Conflict, "Forced off until " + until + ".").ConfigureAwait(false);
                return;
            }

            _ = WakeInBackgroundAsync(handle, args, service);
            c.Response.StatusCode = StatusCodes.Status202Accepted;
            await Respond.Json(c, new TextReply { Ok = true, Message = "Wake started." }, ControlJsonContext.Default.ControlResponse).ConfigureAwait(false);
            return;
        }

        await WorldsApi.RunAsync(c, handle, cmd, args).ConfigureAwait(false);
        service.Poke();
    }
}
