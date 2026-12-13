using McWod.App.Control;
using McWod.Power.Server;

namespace McWod.App.Settings;

/// <summary>
/// Collects the texts explaining why an action is not possible right now. A null reason means the action is possible.
/// </summary>
public static class Locks
{
    /// <summary>
    /// Gets the reason that nothing starts before the first world exists.
    /// </summary>
    public const string NoWorld = "no world yet, create one first";

    /// <summary>
    /// Gets the lock reason shown on every setting once an uninstall has begun.
    /// </summary>
    public const string Uninstalling = "McWOD is being uninstalled";

    /// <summary>
    /// Gets the reason that a world restore is running.
    /// </summary>
    public const string AfterRestore = ServerInstance.RestoreRuns;

    /// <summary>
    /// Gets the reason that type, RAM, version and chat reports need the compose backend.
    /// </summary>
    public const string NeedsCompose = "needs backend compose";

    /// <summary>
    /// Gets the reason that the End switch lives in the bukkit.yml of Paper.
    /// </summary>
    public const string OnlyPaper = "only on Paper";

    /// <summary>
    /// Gets the reason that property rows are not available below the supported version.
    /// </summary>
    public const string FromProps = "from 1.20.5";

    /// <summary>
    /// Gets the reason that pause-when-empty only exists since version 1.21.2.
    /// </summary>
    public const string FromPause = "from 1.21.2";

    /// <summary>
    /// Gets the reason that spawn-animals and spawn-npcs no longer exist since version 1.21.2.
    /// </summary>
    public const string SpawnRemoved = "removed in 1.21.2";

    /// <summary>
    /// Gets the reason that datapacks need the world folder, which a new world only gets once it has started.
    /// </summary>
    public const string AfterFirstStart = "after the first start";

    private const string NotIn = "not in ";

    /// <summary>
    /// Checks whether an action that needs the stopped server (world switch, delete, restore, datapack swap) is possible.
    /// </summary>
    /// <param name="status">The latest status, or null when not known yet.</param>
    /// <returns>
    /// The reason it is not possible, or null when it is.
    /// </returns>
    public static string? Asleep(StatusReply? status) => status?.State is null or "asleep" ? null : "only while the server is asleep";

    /// <summary>
    /// Checks whether an action that goes over RCON or needs the loaded world (op, kick, backup now) is possible.
    /// </summary>
    /// <param name="status">The latest status.</param>
    /// <returns>
    /// The reason it is not possible, or null when it is.
    /// </returns>
    public static string? Online(StatusReply? status) => status?.State == "online" ? null : "only while the server is running";

    /// <summary>
    /// Checks whether the server can be stopped, which needs it to be running or still starting.
    /// </summary>
    /// <param name="status">The latest status.</param>
    /// <returns>
    /// The reason it is not possible, or null when it is.
    /// </returns>
    public static string? Stop(StatusReply? status) => status?.State == "starting" ? null : Online(status);

    /// <summary>
    /// Checks whether the server can be started, which needs it to be stopped with no restore running.
    /// </summary>
    /// <param name="status">The latest status.</param>
    /// <returns>
    /// The reason it is not possible, or null when it is.
    /// </returns>
    public static string? Wake(StatusReply? status) => Asleep(status) ?? (status?.Uninstalling == true ? Uninstalling : status?.NoWorld == true ? NoWorld : status?.Restoring == true ? AfterRestore : null);

    /// <summary>
    /// Checks whether an action that must not overlap a backup, a restore or a background change is possible.
    /// </summary>
    /// <param name="status">The latest status.</param>
    /// <returns>
    /// The reason it is not possible, or null when it is.
    /// </returns>
    public static string? Idle(StatusReply? status) =>
        status?.Uninstalling == true ? Uninstalling
        : status?.BackupRunning == true ? "wait for the backup"
        : status?.Restoring == true ? AfterRestore
        : status?.Busy is not null ? "wait for the change"
        : null;

    /// <summary>
    /// Checks whether a world switch, new world, delete or restore is possible, which needs the server stopped and nothing else running.
    /// </summary>
    /// <param name="status">The latest status.</param>
    /// <returns>
    /// The reason it is not possible, or null when it is.
    /// </returns>
    public static string? StoppedAndIdle(StatusReply? status) => Asleep(status) is not null ? "stop the server first" : Idle(status);

    /// <summary>
    /// Checks whether Backup now is possible, which needs the server running and nothing else running.
    /// </summary>
    /// <param name="status">The latest status.</param>
    /// <returns>
    /// The reason it is not possible, or null when it is.
    /// </returns>
    public static string? BackupNow(StatusReply? status) => Online(status) ?? Idle(status);

    /// <summary>
    /// Checks whether Update now is possible, which needs a newer release, a helper to run it and no uninstall in progress.
    /// </summary>
    /// <param name="status">The latest status.</param>
    /// <returns>
    /// The reason it is not possible, or null when it is.
    /// </returns>
    public static string? UpdateNow(StatusReply? status) =>
        status?.Uninstalling == true ? Uninstalling : status?.UpdateVersion is null ? "no update available" : status.UpdateManual;

    /// <summary>
    /// Checks whether a datapack can be added, which needs a started world and nothing else running.
    /// </summary>
    /// <param name="isNew">True when the world has never been started; otherwise, false.</param>
    /// <param name="status">The latest status.</param>
    /// <returns>
    /// The reason it is not possible, or null when it is.
    /// </returns>
    public static string? PackAdd(bool isNew, StatusReply? status) => isNew ? AfterFirstStart : Idle(status);

    /// <summary>
    /// Checks whether a datapack can be updated or removed, which swaps files in the world and therefore also needs the server stopped.
    /// </summary>
    /// <param name="isNew">True when the world has never been started; otherwise, false.</param>
    /// <param name="status">The latest status.</param>
    /// <returns>
    /// The reason it is not possible, or null when it is.
    /// </returns>
    public static string? PackSwap(bool isNew, StatusReply? status) => PackAdd(isNew, status) ?? Asleep(status);

    /// <summary>
    /// Checks whether McWOD can be restarted, which needs something that starts it again.
    /// </summary>
    /// <param name="status">The latest status.</param>
    /// <returns>
    /// The reason it is not possible, or null when it is.
    /// </returns>
    public static string? Supervised(StatusReply? status) =>
        status is null ? "McWOD is not running"
        : status.CanRestartMcwod == true ? null
        : "needs systemd or a container";

    /// <summary>
    /// Checks whether an action that needs ssh to the server PC, such as the backup download, is possible. A suspended PC does not answer, a stopped server does.
    /// </summary>
    /// <param name="status">The reply to "status pc".</param>
    /// <returns>
    /// The reason it is not possible, or null when it is.
    /// </returns>
    public static string? PcAwake(StatusReply? status) => status?.PcAsleep == true ? "the server PC is asleep" : null;

    /// <summary>
    /// Builds the reason for a setting that the shown Minecraft version does not have.
    /// </summary>
    /// <param name="version">The version text as shown.</param>
    /// <returns>
    /// The reason text.
    /// </returns>
    public static string NotInVersion(string version) => NotIn + version;

    /// <summary>
    /// Checks whether a lock reason comes from the Minecraft version, which neither waiting nor a switch can fix.
    /// </summary>
    /// <param name="reason">The lock reason.</param>
    /// <returns>
    /// True when the version does not have the setting; otherwise, false.
    /// </returns>
    public static bool ByVersion(string? reason) => reason is FromProps or FromPause or SpawnRemoved || reason?.StartsWith(NotIn, StringComparison.Ordinal) == true;
}
