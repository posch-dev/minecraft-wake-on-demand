using System.Globalization;
using McWod.Core.Config;

namespace McWod.App.Invite;

/// <summary>
/// Provides the two addresses friends can join with: one inside the home network and one outside it.
/// </summary>
public static class InviteAddresses
{
    private const int DefaultPort = 25565;

    /// <summary>
    /// Returns the LAN address, then the DuckDNS name or else the public IP.
    /// </summary>
    /// <param name="watcher">The watcher section with the listen port.</param>
    /// <param name="duck">The DuckDNS section; its name is the outside address when DuckDNS is on.</param>
    /// <param name="lan">The LAN IPv4 address of this device, or null when unknown.</param>
    /// <param name="publicIp">The public IP lookup, used only when DuckDNS is off.</param>
    /// <param name="ct">The token that cancels the lookup.</param>
    /// <returns>
    /// The inside and outside address, always both and in that order.
    /// </returns>
    public static async Task<IReadOnlyList<InviteAddress>> ForAsync(WatcherConfig watcher, DuckDnsConfig duck, string? lan, PublicIp publicIp, CancellationToken ct)
    {
        var port = watcher.ListenPort;
        var inside = lan is null ? new InviteAddress("Inside your network", null, false, "Could not find the address of this device") : new InviteAddress("Inside your network", With(lan, port));
        if (duck.Enabled && duck.Domain.Length > 0)
        {
            return [inside, new InviteAddress("Outside your network", With(duck.Domain + ".duckdns.org", port))];
        }

        var ip = await publicIp.GetAsync(ct);
        return [inside, ip is null ? new InviteAddress("Outside your network", null, false, "Could not find the public IP") : new InviteAddress("Outside your network", With(ip, port), true)];
    }

    private static string With(string host, int port) => port == DefaultPort ? host : host + ":" + port.ToString(CultureInfo.InvariantCulture);
}
