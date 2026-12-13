using McWod.Core;
using McWod.Power.Server;
using McWod.Worlds.Admin;

namespace McWod.App.Control;

/// <summary>
/// Builds the status reply from the server, players, wrapper and hooks.
/// </summary>
/// <param name="server">The server instance.</param>
/// <param name="players">The tracker of online players.</param>
/// <param name="admin">The wrapper admin, used for the backup, background change and wrapper state.</param>
/// <param name="hooks">The control hooks that provide the restart and update state.</param>
internal sealed class StatusReport(ServerInstance server, PlayerTracker players, ServerAdmin admin, ControlHooks hooks)
{
    /// <summary>
    /// Returns the lower-case state name, as used in events and replies.
    /// </summary>
    /// <param name="s">The server state.</param>
    /// <returns>
    /// The lowercase name of the state.
    /// </returns>
    internal static string Name(ServerState s) => s.ToString().ToLowerInvariant();

    /// <summary>
    /// Builds the current status reply, carrying ok and the error used when not ok.
    /// </summary>
    /// <param name="ok">Whether the command went through.</param>
    /// <param name="error">The error text when the command did not go through, or null otherwise.</param>
    /// <returns>
    /// The status reply.
    /// </returns>
    internal StatusReply Build(bool ok, string? error)
    {
        var updates = hooks.Updates;
        return new()
        {
            Ok = ok,
            Error = ok ? null : error,
            State = Name(server.State),
            Server = server.Name,
            Version = server.Version?.Name,
            Players = [.. players.Players],
            BackupProblem = admin.Backups.Health.Problem,
            Busy = admin.Background.Busy,
            BackupRunning = admin.Backups.IsRunning ? true : null,
            Restoring = server.Restoring ? true : null,
            Uninstalling = server.Uninstalling ? true : null,
            NoWorld = server.NoWorld ? true : null,
            CanRestartMcwod = hooks.RestartMcwod is null ? null : true,
            ChangeResult = admin.Background.Result,
            ChangeFailed = admin.Background.EndedAt is null ? null : admin.Background.Failed,
            ChangeDone = admin.Background.Done is { Count: > 0 } done ? [.. done] : null,
            ChangeAt = admin.Background.EndedAt,
            DiskProblem = admin.DiskProblem,
            WrapperProblem = admin.Wrapper?.Problem,
            McwodVersion = updates?.Current,
            UpdateVersion = updates?.Latest?.Version,
            UpdateUrl = updates?.Latest?.Url,
            UpdateMajor = updates?.Major == true ? true : null,
            UpdateManual = updates?.Manual,
            UpdateResult = updates?.Result is { } r ? r.Result == "updated" ? $"Updated from {r.From} to {r.Version}" : $"{r.Result switch { "rolled_back" => "Update to " + r.Version + " rolled back, the old version runs again", "rollback_failed" => "Update to " + r.Version + " failed and the old version could not be put back yet", _ => "Update to " + r.Version + " refused" }}{(r.Reason.Length > 0 ? ": " + r.Reason : string.Empty)}" : null,
            UpdateFailed = updates?.Result is { Result: not "updated" } ? true : null,
            Failures = server.Failures,
            WakeSuspendedUntil = server.WakeSuspension.Until,
            ForcedOffUntil = server.ForcedOffUntil(),
            CooldownSeconds = (int)Math.Ceiling(server.CooldownRemaining.TotalSeconds),
        };
    }
}
