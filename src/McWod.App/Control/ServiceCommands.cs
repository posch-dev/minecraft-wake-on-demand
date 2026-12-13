using McWod.Core.Events;
using McWod.Look;
using McWod.Notify.History;

namespace McWod.App.Control;

/// <summary>
/// Handles the commands for McWOD itself: uninstall, motd variables, update and restart of McWOD.
/// </summary>
/// <param name="hooks">The control hooks for uninstall, update, restart and MOTD.</param>
/// <param name="history">The history store with the event log, used for the restart record.</param>
internal sealed class ServiceCommands(ControlHooks hooks, HistoryStore history)
{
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
            case "uninstall-plan" when hooks.Uninstall is { } u:
                return await u.PlanAsync(ct).ConfigureAwait(false);
            case "uninstall" when hooks.Uninstall is { } u && args.Length == 1:
                return u.Start(args[0]);
            case "uninstall-status" when hooks.Uninstall is { } u:
                return u.Status();
            case "motd-variables":
                return new MotdVariablesReply { Ok = true, Variables = MotdVariables.List(hooks.MotdValues()) };
            case "update-now":
                return hooks.Updates is not { } updates ? new ControlResponse { Error = "unknown command" } : TextReply.Of($"Updating McWOD to {updates.Request()}, it restarts in a moment");
            case "restart-mcwod" when hooks.RestartMcwod is null:
                return new ControlResponse { Error = "McWOD runs without a service manager or container, restart it by hand" };
            case "restart-mcwod":
                history.Record(new WebhookEvent { Name = "mcwod_restart" });
                hooks.RestartMcwod?.Invoke();
                return TextReply.Of("McWOD is restarting");
            default:
                return null;
        }
    }
}
