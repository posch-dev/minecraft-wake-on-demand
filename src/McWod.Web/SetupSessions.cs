using System.Collections.Concurrent;
using System.Security.Cryptography;
using McWod.App.WebLogin;

namespace McWod.Web;

/// <summary>
/// Tracks the browsers that entered the setup token. It lives in memory because the setup is short, and a new token ends all sessions.
/// </summary>
/// <param name="setup">The store holding the current setup token.</param>
internal sealed class SetupSessions(WebSetupStore setup)
{
    private readonly ConcurrentDictionary<string, (string SetupToken, string Csrf)> _all = new();

    /// <summary>
    /// Starts a new session after a good token and returns its cookie and CSRF token.
    /// </summary>
    /// <returns>
    /// The cookie value and the CSRF token.
    /// </returns>
    public (string Cookie, string Csrf) Start()
    {
        var s = (Cookie: RandomNumberGenerator.GetHexString(64), Csrf: RandomNumberGenerator.GetHexString(48));
        _all[s.Cookie] = (setup.Read()?.Token ?? string.Empty, s.Csrf);
        return s;
    }

    /// <summary>
    /// Returns the CSRF token of a live session.
    /// </summary>
    /// <param name="cookie">The session cookie value, or null when absent.</param>
    /// <returns>
    /// The CSRF token, or null when there is no session or the token changed since.
    /// </returns>
    public string? Csrf(string? cookie) =>
        cookie is not null && _all.TryGetValue(cookie, out var s) && setup.Read()?.Token == s.SetupToken ? s.Csrf : null;
}
