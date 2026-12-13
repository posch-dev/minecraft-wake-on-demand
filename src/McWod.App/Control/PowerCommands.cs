using McWod.App.Settings;
using McWod.Core;
using McWod.Power.Server;
using McWod.Power.Sleep;

namespace McWod.App.Control;

/// <summary>
/// Handles the power commands: status, wake, suspend, stop, restart and sleep.
/// </summary>
/// <param name="server">The server instance.</param>
/// <param name="players">The tracker of online players, used for the restart countdown.</param>
/// <param name="sleep">The auto-sleep service, used for manual sleep and countdowns.</param>
/// <param name="status">The status report that builds the status replies.</param>
internal sealed class PowerCommands(ServerInstance server, PlayerTracker players, AutoSleep sleep, StatusReport status)
{
    private string? StillStarting => server.State == ServerState.Starting ? "still starting, it takes longer than usual" : null;

    /// <summary>
    /// Runs the command and returns its reply if it belongs to this group, otherwise null.
    /// </summary>
    /// <param name="cmd">The name of the command to handle.</param>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="ct">A token that cancels the operation.</param>
    /// <returns>
    /// The reply, or null when the command is not one of these.
    /// </returns>
    internal async Task<ControlResponse?> HandleAsync(string? cmd, string[] args, CancellationToken ct)
    {
        switch (cmd)
        {
            case "status":
                var reply = Status(true, null);

                // only on request, the dashboards poll status and a sleeping PC costs the probe timeout
                reply.PcAsleep = args is ["pc"] && await server.PcAsleepAsync(ct).ConfigureAwait(false) ? true : null;
                return reply;
            case "wake" when server.Restoring:
                return Status(false, "a restore is running, wait until it is done");
            case "wake" when server.NoWorld:
                return Status(false, Locks.NoWorld);
            case "wake" when server.ForcedOffUntil() is { } until && !Forced(args):
                return Status(false, "forced off until " + until);
            case "wake":
                if (Forced(args))
                {
                    server.ForceStart();
                }

                // waits for the result; only shutdown cancels, wake goes on if the client leaves
                return Status(await server.WakeAsync(ct: ct).ConfigureAwait(false), server.StartStopped ? "stopped while starting" : StillStarting ?? "wake refused or failed");
            case "wake-suspend":
                return SuspendWake(args);
            case "wake-resume":
                return Status(server.WakeSuspension.Resume(), "wake is not suspended");
            case "stop":
                return Status(await server.StopAsync(ct: ct).ConfigureAwait(false), "stop failed: " + server.StopError);
            case "restart":
                var wasOnline = server.State == ServerState.Online;
                return Status(await RestartAsync(ct).ConfigureAwait(false), StillStarting ?? (wasOnline && server.StopError is { } why ? "stop failed: " + why : "restart failed (not online?)"));
            case "sleep":
                return Status(await sleep.SleepAsync(StopCause.Idle, ct).ConfigureAwait(false), "sleep failed: " + server.StopError);
            default:
                return null;
        }
    }

    // wake force: start inside a forced-off window
    private static bool Forced(string[] args) => args is ["force"];

    // chat countdown when players are on, stays off in a forced-off window unless forced
    private async Task<bool> RestartAsync(CancellationToken ct)
    {
        if (server.State != ServerState.Online)
        {
            return false;
        }

        if (players.Players.Count > 0)
        {
            await sleep.CountdownAsync("restarts", ct).ConfigureAwait(false);
        }

        if (!await server.StopAsync(ct: ct).ConfigureAwait(false))
        {
            return false;
        }

        if (server.NoWorld || (server.ForcedOffUntil() is not null && !server.ForcedStartRunning()))
        {
            return true;
        }

        return await server.WakeAsync(ct: ct).ConfigureAwait(false);
    }

    // wake-suspend <minutes>
    private ControlResponse SuspendWake(string[] args)
    {
        if (args.Length != 1 || !int.TryParse(args[0], out var min) || min is < 1 or > WakeSuspension.MaxMinutes)
        {
            return new ControlResponse { Error = $"wake-suspend takes minutes, 1..{WakeSuspension.MaxMinutes}" };
        }

        server.WakeSuspension.Suspend(TimeSpan.FromMinutes(min));
        return Status(true, null);
    }

    private StatusReply Status(bool ok, string? error) => status.Build(ok, error);
}
