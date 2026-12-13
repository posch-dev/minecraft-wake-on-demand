using System.Net;
using Microsoft.AspNetCore.Http;

namespace McWod.Web;

/// <summary>
/// Checks the Host header while no login is in force, which stops DNS rebinding (a foreign page reaching the API under its own name).
/// </summary>
internal static class HostGuard
{
    // names that only resolve inside a LAN, nobody can point a public domain at them
    private static readonly string[] LanSuffixes = [".local", ".lan", ".home", ".internal", ".localdomain", ".home.arpa", ".fritz.box"];

    /// <summary>
    /// Decides whether a host name is allowed: for localhost only loopback names, for LAN also IPs, single-label and LAN-only names.
    /// </summary>
    /// <param name="host">The Host header value without the port.</param>
    /// <param name="localOnly">True when web.reachable_from is localhost, so only loopback names are allowed; otherwise, false.</param>
    /// <returns>
    /// True when the host is allowed through; otherwise, false.
    /// </returns>
    public static bool Allowed(string host, bool localOnly)
    {
        var h = host.Trim('[', ']', '.').ToLowerInvariant();
        if (h is "localhost" or "127.0.0.1" or "::1")
        {
            return true;
        }

        // shortcut: any IPv4 counts as LAN, a public IP in the header means the attacker already reaches the port
        return !localOnly
            && (IPAddress.TryParse(h, out _) || !h.Contains('.', StringComparison.Ordinal) || LanSuffixes.Any(s => h.EndsWith(s, StringComparison.Ordinal)));
    }

    /// <summary>
    /// Answers 421 for a foreign Host while <paramref name="open"/> says no login.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="next">The next delegate of the request pipeline.</param>
    /// <param name="open">True when no login is in force right now; otherwise, false.</param>
    /// <param name="localOnly">True when web.reachable_from is localhost; otherwise, false.</param>
    /// <returns>
    /// A task that completes when the request is passed on or answered.
    /// </returns>
    public static Task GuardAsync(HttpContext c, RequestDelegate next, bool open, bool localOnly) =>
        open && !Allowed(c.Request.Host.Host, localOnly)
            ? Respond.Text(c, StatusCodes.Status421MisdirectedRequest, "Host not allowed while the web UI has no password.")
            : next(c);
}
