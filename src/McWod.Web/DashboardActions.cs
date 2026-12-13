using McWod.App.Control;
using McWod.App.Dashboard;
using McWod.App.Settings;

namespace McWod.Web;

/// <summary>
/// Defines what the dashboard buttons do: the control command and the reason an action is locked.
/// </summary>
internal static class DashboardActions
{
    /// <summary>
    /// Gets the actions the palette offers, in this order; wake-force and the timed holds are asked in the UI.
    /// </summary>
    public static readonly PaletteAction[] Palette =
    [
        new("wake", "Wake now"),
        new("stop", "Stop server"),
        new("sleep", "Put server to sleep"),
        new("restart", "Restart server"),
        new("backup-now", "Backup now"),
        new("wake-resume", "Resume wake"),
        new("restart-mcwod", "Restart McWOD"),
    ];

    private static readonly Dictionary<string, (string Cmd, string[] Args, Func<StatusReply?, string?> Lock)> Table = new()
    {
        ["wake"] = ("wake", [], Locks.Wake),
        ["wake-force"] = ("wake", ["force"], Locks.Wake),
        ["stop"] = ("stop", [], Locks.Stop),
        ["sleep"] = ("sleep", [], Locks.Online),
        ["restart"] = ("restart", [], Locks.Online),
        ["wake-resume"] = ("wake-resume", [], _ => null),
        ["restart-mcwod"] = ("restart-mcwod", [], Locks.Supervised),
        ["backup-now"] = ("backup-now", [], Locks.BackupNow),
        ["update-now"] = ("update-now", [], Locks.UpdateNow),
    };

    /// <summary>
    /// Returns the locked actions with the reason for each, for the dashboard frame.
    /// </summary>
    /// <param name="status">The latest status reply, or null when none was read yet.</param>
    /// <returns>
    /// A dictionary mapping each locked action to the reason it is locked.
    /// </returns>
    public static Dictionary<string, string> LockedFor(StatusReply? status) =>
        Table.Select(a => (a.Key, Reason: a.Value.Lock(status))).Append((Key: "console", Reason: Locks.Online(status))).Where(a => a.Reason is not null).ToDictionary(a => a.Key, a => a.Reason!);

    /// <summary>
    /// Returns the control command for an action name.
    /// </summary>
    /// <param name="name">The action name: wake, wake-force, stop, sleep, restart, wake-resume or backup-now.</param>
    /// <param name="status">The latest status reply, used for the lock check.</param>
    /// <returns>
    /// The control command and its arguments, or the reason the action is not possible; the command is null for an unknown name.
    /// </returns>
    public static (string? Cmd, string[] Args, string? Reason) Find(string name, StatusReply? status) =>
        Table.TryGetValue(name, out var a) ? (a.Cmd, a.Args, a.Lock(status)) : (null, [], null);

    /// <summary>
    /// Checks whether a wake hold of this many minutes is one of the allowed choices.
    /// </summary>
    /// <param name="minutes">The length of the wake hold in minutes, taken from the route.</param>
    /// <returns>
    /// True when the length is one of the allowed choices; otherwise, false.
    /// </returns>
    public static bool HoldAllowed(int minutes) => HoldLengths.Minutes.Contains(minutes);
}
