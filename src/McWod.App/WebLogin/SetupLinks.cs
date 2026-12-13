using System.Text;

namespace McWod.App.WebLogin;

/// <summary>
/// Formats what mcwod setup prints: three ways to reach the page (device, network, ssh -L), each with and without token, then the token alone.
/// </summary>
public static class SetupLinks
{
    /// <summary>
    /// Formats the setup page URLs for the console, one per reachable address.
    /// </summary>
    /// <param name="port">The port of the setup page.</param>
    /// <param name="token">The setup token.</param>
    /// <param name="lanIps">The LAN addresses of this device, which may be empty.</param>
    /// <param name="sshConnection">The value of SSH_CONNECTION, or null or empty when not connected over SSH.</param>
    /// <param name="user">The login user for the ssh command.</param>
    /// <param name="localOnly">True when web.reachable_from is localhost, so no LAN links are given.</param>
    /// <returns>
    /// The lines to print.
    /// </returns>
    public static string Text(int port, string token, IReadOnlyList<string> lanIps, string? sshConnection, string user, bool localOnly = false)
    {
        // localhost only: the LAN addresses stay out of the links, but serve as the ssh host
        IReadOnlyList<string> shown = localOnly ? [] : lanIps;
        var t = new StringBuilder();
        t.AppendLine("McWOD web setup is ready. Open it in a browser, three ways:").AppendLine();
        Way(t, "On this device", "localhost", port, token);
        foreach (var ip in shown)
        {
            Way(t, shown.Count > 1 ? $"In your network ({ip})" : "In your network", ip, port, token);
        }

        if (shown.Count > 0)
        {
            t.AppendLine($"If it does not open from another device, allow TCP port {port} in the firewall of this one.").AppendLine();
        }

        // field 3 = the address the client used to reach this device
        var parts = (sshConnection ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var host = parts.Length > 2 ? parts[2] : lanIps.Count > 0 ? lanIps[0] : "this-device";
        t.AppendLine("Over SSH, from your own device").AppendLine($"  1. run: ssh -L {port}:localhost:{port} {user}@{host}");
        t.AppendLine("  2. open one of:");
        Links(t, "     ", "localhost", port, token);
        t.AppendLine().AppendLine("The token, if you are asked for it:").AppendLine().AppendLine(token);
        return t.ToString();
    }

    private static void Way(StringBuilder t, string title, string host, int port, string token)
    {
        t.AppendLine(title);
        Links(t, "  ", host, port, token);
        t.AppendLine();
    }

    private static void Links(StringBuilder t, string pad, string host, int port, string token) =>
        t.AppendLine($"{pad}with token:    http://{host}:{port}/?token={token}").AppendLine($"{pad}without token: http://{host}:{port}");
}
