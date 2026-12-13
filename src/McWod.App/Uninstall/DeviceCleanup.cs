using McWod.Core;
using McWod.Host.Install;

namespace McWod.App.Uninstall;

/// <summary>
/// Describes what goes from McWOD's own device and builds the request to the root helper that does it.
/// </summary>
/// <param name="dataDir">The folder that holds config.yml.</param>
/// <param name="env">The lookup for an environment variable by name, or null when it is not set.</param>
/// <param name="exists">The check whether a file exists at a path.</param>
/// <param name="read">The reader for the text of a file, or null when it cannot be read.</param>
public sealed class DeviceCleanup(string dataDir, Func<string, string?> env, Func<string, bool> exists, Func<string, string?>? read = null)
{
    private const string SudoUpdate = "run on the device: sudo mcwod update";

    private const string Image = "ghcr.io/posch-dev/minecraft-wake-on-demand";

    private readonly string _request = Path.Combine(dataDir, ".helper-request");

    /// <summary>
    /// Gets what the user has to do by hand because no helper is there. Null means the helper does it.
    /// </summary>
    public string? Manual =>
        Container ? env("MCWOD_HELPER") == "1" ? null : $"run on the device: docker rm -f mcwod && docker image rm $(docker image ls -q {Image}), then delete the data folder of the container"
        : !Service ? $"McWOD was started by hand: stop it and delete its files in {dataDir}"
        : exists(Installer.HelperUnit) ? null
        : "run on the device: sudo mcwod uninstall";

    /// <summary>
    /// Gets what the user has to do by hand to update because no helper is there. Null means the helper does it.
    /// </summary>
    public string? UpdateManual =>
        Manual is null ? OldHelper ? SudoUpdate : null
        : Container ? "run on the device: set the new version in docker-compose.yml, then docker compose pull && docker compose up -d"
        : !Service ? $"McWOD was started by hand: download the new release and replace the program, then start it again"
        : SudoUpdate;

    /// <summary>
    /// Gets the way out when the server PC is gone for good or its state is unclear, which cleans this device and leaves the server PC alone.
    /// </summary>
    public string OnlyHere
    {
        get
        {
            const string Run = $"sudo sh {Installer.HelperScript} uninstall";
            var way = Manual is null ? $"run on the device: {Run}"
                : !Container && Service ? $"run on the device: sudo {Installer.Binary} install && {Run}"
                : Manual;
            return $"To remove McWOD only from this device, {way}. The server PC is not touched by that: everything McWOD still has there stays, also its SSH key entry in ~/.ssh/authorized_keys";
        }
    }

    /// <summary>
    /// Gets what goes on this device, in the same wording as the plan of the server PC.
    /// </summary>
    public IReadOnlyList<string> Lines =>
        Container ? ["delete container mcwod", $"delete image {Image}", .. Manual is null ? new[] { $"delete folder {Installer.InstallDir}", $"delete user {Installer.User}" } : []]
        : Service ? ["delete service mcwod", $"delete folder {Installer.InstallDir}", $"delete folder {Installer.StateDir}", $"delete user {Installer.User}", $"delete link {Installer.PathLink}"]
        : [];

    // a helper from before Auto Update drops an update request without a result, sudo mcwod update renews it
    private bool OldHelper => !Container && read?.Invoke(Installer.HelperScript) is { } h && !h.Contains("\"update \"*)", StringComparison.Ordinal);

    private bool Container => exists("/.dockerenv") || exists("/run/.containerenv");

    // the binary alone: an earlier uninstall stopped half way
    private bool Service => dataDir == Installer.StateDir && (exists(Installer.ServiceFile) || exists(Installer.Binary));

    /// <summary>
    /// Creates the cleanup for this host.
    /// </summary>
    /// <param name="config">The path of config.yml, which may not exist.</param>
    /// <returns>
    /// The cleanup for this host.
    /// </returns>
    public static DeviceCleanup Real(string config) =>
        new(Path.GetDirectoryName(Path.GetFullPath(config))!, Environment.GetEnvironmentVariable, File.Exists, ReadOrNull);

    /// <summary>
    /// Asks the helper to swap in a release. It restarts McWOD or rolls back, and nothing comes back here.
    /// </summary>
    /// <param name="version">The release version to swap in, like 1.2.3.</param>
    public void RequestUpdate(string version) => OwnerOnlyFile.Replace(_request, "update " + version, durable: true);

    /// <summary>
    /// Asks the helper to end this process, and only returns when that did not work.
    /// </summary>
    /// <param name="time">The clock used for the waiting.</param>
    /// <returns>
    /// A task that never completes normally, because the process ends when the helper uninstalls; it only ends by throwing.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the helper failed or does not answer.</exception>
    public async Task RequestAsync(TimeProvider time)
    {
        OwnerOnlyFile.Replace(_request, "uninstall", durable: true);
        for (var i = 0; i < 120; i++)
        {
            await Task.Delay(TimeSpan.FromSeconds(1), time).ConfigureAwait(false);

            // the helper takes it away only when it failed, else McWOD is stopped first
            if (!File.Exists(_request))
            {
                throw new BackendException("could not remove McWOD from this device, see there: journalctl -u mcwod-helper");
            }
        }

        // must not fire at some later time
        File.Delete(_request);
        throw new BackendException("the helper on this device does not answer, see there: systemctl status mcwod-helper.path");
    }

    private static string? ReadOrNull(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
