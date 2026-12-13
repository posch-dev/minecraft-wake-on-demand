using System.Text;

namespace McWod.App.Control;

/// <summary>
/// Builds the text that plain mcwod prints: service, server state, web addresses and the next step.
/// </summary>
public static class Overview
{
    /// <summary>
    /// Creates the overview config state for the case that no config could be read at the installed place, because it is not set up or not visible to this user.
    /// </summary>
    /// <param name="serviceInstalled">Whether the systemd unit exists.</param>
    /// <param name="isRoot">Whether the process runs as root, sees everything, and so treats a missing config as absent.</param>
    /// <returns>
    /// The config state, which is unreadable only for a non-root user with an installed service.
    /// </returns>
    public static OverviewConfig WhenNoConfigFound(bool serviceInstalled, bool isRoot) =>
        serviceInstalled && !isRoot ? OverviewConfig.Unreadable : OverviewConfig.Missing;

    /// <summary>
    /// Builds the status overview printed by the command line, covering config, service and web address.
    /// </summary>
    /// <param name="config">The result of looking for the config.</param>
    /// <param name="status">The reply of the running service, or null when it is not reachable.</param>
    /// <param name="port">The web port.</param>
    /// <param name="localOnly">Whether the web interface is reachable only on this device.</param>
    /// <param name="lanIps">The LAN addresses of this device.</param>
    /// <param name="configError">The reason the config is broken.</param>
    /// <param name="container">Whether the process runs in a container, where systemd is not available.</param>
    /// <returns>
    /// The lines to print.
    /// </returns>
    public static string Text(OverviewConfig config, StatusReply? status, int port, bool localOnly, IReadOnlyList<string> lanIps, string? configError = null, bool container = false)
    {
        var t = new StringBuilder();
        var setup = container ? "docker compose run --rm mcwod setup, then docker compose up -d" : "sudo mcwod setup";
        switch (config)
        {
            case OverviewConfig.Missing:
                t.AppendLine("McWOD is not set up yet (no config).").AppendLine("Set it up in the browser: " + setup);
                return t.ToString();
            case OverviewConfig.Broken:
                t.AppendLine("McWOD config is broken: " + configError).AppendLine("Fix the file, or set up again in the browser: " + setup);
                return t.ToString();
            case OverviewConfig.Unreadable:
                t.AppendLine("McWOD is installed, but this user cannot read its config or socket.").AppendLine("Run: sudo mcwod");
                return t.ToString();
        }

        if (status is null)
        {
            t.AppendLine("McWOD service: not running").AppendLine(container ? "Start it: docker compose up -d" : "Start it: sudo systemctl enable --now mcwod   (or in a terminal: mcwod run)");
            return t.ToString();
        }

        t.AppendLine("McWOD service: running");
        t.AppendLine($"{status.Server}: {status.State}{(status.Version is null ? string.Empty : ", " + status.Version)}");
        if (status.Players is { Length: > 0 })
        {
            t.AppendLine("players: " + string.Join(", ", status.Players));
        }

        t.AppendLine("Web:");
        t.AppendLine($"  http://localhost:{port}");
        foreach (var ip in localOnly ? [] : lanIps)
        {
            t.AppendLine($"  http://{ip}:{port}");
        }

        return t.ToString();
    }
}
