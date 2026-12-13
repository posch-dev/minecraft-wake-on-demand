using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using McWod.App.WebLogin;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace McWod.Web;

/// <summary>
/// Serves login, logout and password change, plus the gate: every /api path except the login ones needs a session, and a CSRF token is written.
/// </summary>
internal static partial class LoginApi
{
    /// <summary>
    /// Name of the session cookie.
    /// </summary>
    public const string Cookie = "mcwod_session";

    /// <summary>
    /// Name of the header with the session's CSRF token, needed on everything but GET.
    /// </summary>
    public const string CsrfHeader = "X-CSRF-Token";

    // key in HttpContext.Items, the gate's check for streams
    private static readonly object StillInKey = new();

    // PBKDF2 is slow on a Pi, parallel tries must not eat the CPU
    private static readonly SemaphoreSlim OneHash = new(1, 1);

    /// <summary>
    /// Adds the gate and the endpoints.
    /// </summary>
    /// <param name="app">The web application the routes are added to, before the fallback route.</param>
    /// <param name="store">The store of the password and sessions.</param>
    /// <param name="throttle">The throttle that backs off after wrong passwords.</param>
    /// <param name="open">A function returning the CSRF token while no login is in force (localhost, or LAN without a password), or null when a login is needed; it is asked per request, so the password switch is live.</param>
    public static void Map(WebApplication app, WebLoginStore store, LoginThrottle throttle, Func<string?> open)
    {
        app.Use((c, next) => GateAsync(c, next, store, open));
        app.MapGet("/api/auth", c => StateAsync(c, store, open));
        app.MapPost("/api/auth/login", c => LoginAsync(c, store, throttle, app.Logger));
        app.MapPost("/api/auth/logout", c => LogoutAsync(c, store));
        app.MapPost("/api/auth/password", c => ChangeAsync(c, store, throttle, app.Logger));
    }

    /// <summary>
    /// Checks whether the gate would still let this request in, which a running stream asks again.
    /// </summary>
    /// <param name="c">The HTTP context of a request that came through the gate.</param>
    /// <returns>
    /// True when the session is still allowed in; false when it was logged out, the password changed, it expired or the login was switched on.
    /// </returns>
    internal static bool StillIn(HttpContext c) => c.Items[StillInKey] is Func<bool> ask && ask();

    /// <summary>
    /// Checks the password, throttled to one try per IP at a time.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="store">The store of the password.</param>
    /// <param name="throttle">The throttle that backs off after wrong passwords.</param>
    /// <param name="password">The password that was entered.</param>
    /// <param name="log">The logger for failed tries.</param>
    /// <returns>
    /// True when the password is right; false when the answer (403 or 429) is already written.
    /// </returns>
    internal static async Task<bool> PasswordOkAsync(HttpContext c, WebLoginStore store, LoginThrottle throttle, string password, ILogger log)
    {
        var ip = Ip(c);
        if (!throttle.Enter(ip))
        {
            c.Response.Headers.RetryAfter = "1";
            await Respond.Text(c, StatusCodes.Status429TooManyRequests, "Another try from this address is still being checked. Try again in a moment.").ConfigureAwait(false);
            return false;
        }

        try
        {
            if (await SlowedAsync(c, throttle, "passwords").ConfigureAwait(false))
            {
                return false;
            }

            if (await HashOkAsync(store, password, c.RequestAborted).ConfigureAwait(false))
            {
                throttle.Succeeded(ip);
                return true;
            }

            throttle.Failed(ip);
        }
        finally
        {
            throttle.Leave(ip);
        }

        LogWrongPassword(log, ip);
        await Respond.Text(c, StatusCodes.Status403Forbidden, "Wrong password.").ConfigureAwait(false);
        return false;
    }

    /// <summary>
    /// Answers 429 with Retry-After while the IP has to wait.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="throttle">The throttle that backs off after wrong passwords.</param>
    /// <param name="what">The plural name of what was wrong, used in the message.</param>
    /// <returns>
    /// True when the request was answered and the caller must stop; otherwise, false.
    /// </returns>
    internal static async Task<bool> SlowedAsync(HttpContext c, LoginThrottle throttle, string what)
    {
        var wait = throttle.Wait(Ip(c));
        if (wait <= TimeSpan.Zero)
        {
            return false;
        }

        var seconds = (int)Math.Ceiling(wait.TotalSeconds);
        c.Response.Headers.RetryAfter = seconds.ToString(System.Globalization.CultureInfo.InvariantCulture);
        await Respond.Text(c, StatusCodes.Status429TooManyRequests, $"Too many wrong {what}. Try again in {seconds} s.").ConfigureAwait(false);
        return true;
    }

    /// <summary>
    /// Builds the cookie options: HTTP only (LAN) so no Secure, and Strict keeps other sites' requests cookie-less.
    /// </summary>
    /// <param name="expires">The expiry time of the cookie, or null for a session cookie.</param>
    /// <returns>
    /// The cookie options.
    /// </returns>
    internal static CookieOptions CookieOptions(DateTimeOffset? expires) =>
        new() { HttpOnly = true, SameSite = SameSiteMode.Strict, Path = "/", Expires = expires, IsEssential = true };

    /// <summary>
    /// Checks that the Origin matches the host; browsers send it on every POST, and none means not a browser, where the CSRF token still applies.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <returns>
    /// True when the request is from the same site or has no Origin header; otherwise, false.
    /// </returns>
    internal static bool SameOrigin(HttpContext c)
    {
        var origin = c.Request.Headers.Origin.ToString();
        return origin.Length == 0
            || (Uri.TryCreate(origin, UriKind.Absolute, out var u) && string.Equals(u.Authority, c.Request.Host.Value, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Compares two strings in constant time.
    /// </summary>
    /// <param name="a">The first string.</param>
    /// <param name="b">The second string.</param>
    /// <returns>
    /// True when both strings are equal; otherwise, false.
    /// </returns>
    internal static bool Same(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a), Encoding.UTF8.GetBytes(b));

    /// <summary>
    /// Returns the client IP for logs and the throttle.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <returns>
    /// The client IP address as text, or unknown when there is none.
    /// </returns>
    internal static string Ip(HttpContext c) => c.Connection.RemoteIpAddress?.ToString() ?? "unknown";

    private static Task GateAsync(HttpContext c, RequestDelegate next, WebLoginStore store, Func<string?> open)
    {
        var path = c.Request.Path;
        if (!path.StartsWithSegments("/api"))
        {
            return next(c);
        }

        var write = !HttpMethods.IsGet(c.Request.Method) && !HttpMethods.IsHead(c.Request.Method);
        if (write && !SameOrigin(c))
        {
            return Respond.Text(c, StatusCodes.Status403Forbidden, "Request from another site refused.");
        }

        if (path == "/api/auth" || path == "/api/auth/login")
        {
            return next(c);
        }

        c.Items[StillInKey] = () => open() is not null || store.Find(c.Request.Cookies[Cookie]) is not null;

        // open: no session needed, the CSRF token still is
        if (open() is { } openCsrf)
        {
            var own = store.Find(c.Request.Cookies[Cookie])?.Csrf ?? openCsrf;
            return write && !Same(c.Request.Headers[CsrfHeader].ToString(), own)
                ? Respond.Text(c, StatusCodes.Status403Forbidden, "Missing or wrong CSRF token, reload the page.")
                : next(c);
        }

        if (store.Find(c.Request.Cookies[Cookie]) is not { } session)
        {
            return Respond.Text(c, StatusCodes.Status401Unauthorized, "Not logged in.");
        }

        if (write && !Same(c.Request.Headers[CsrfHeader].ToString(), session.Csrf))
        {
            return Respond.Text(c, StatusCodes.Status403Forbidden, "Missing or wrong CSRF token, reload the page.");
        }

        Slide(c, store);
        return next(c);
    }

    // sliding session: store renews at most daily, cookie follows
    private static void Slide(HttpContext c, WebLoginStore store)
    {
        if (c.Request.Cookies[Cookie] is { } token && store.Renew(token) is { } expires)
        {
            c.Response.Cookies.Append(Cookie, token, CookieOptions(expires));
        }
    }

    private static Task StateAsync(HttpContext c, WebLoginStore store, Func<string?> open)
    {
        var session = store.Find(c.Request.Cookies[Cookie]);
        if (session is not null)
        {
            Slide(c, store);
        }

        var openCsrf = open();
        return Respond.Json(c, new AuthState { HasPassword = store.HasPassword, LoggedIn = session is not null || openCsrf is not null, Open = openCsrf is not null, Csrf = session?.Csrf ?? openCsrf }, WebJsonContext.Default.AuthState);
    }

    private static async Task LoginAsync(HttpContext c, WebLoginStore store, LoginThrottle throttle, ILogger log)
    {
        if (await Respond.Body(c, WebJsonContext.Default.LoginRequest, "Bad request body.").ConfigureAwait(false) is not { } body)
        {
            return;
        }

        if (!store.HasPassword)
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, "No password set yet. Run mcwod web-password on the McWOD device.").ConfigureAwait(false);
            return;
        }

        if (!await PasswordOkAsync(c, store, throttle, body.Password, log).ConfigureAwait(false))
        {
            return;
        }

        var s = store.StartSession();
        c.Response.Cookies.Append(Cookie, s.Token, CookieOptions(s.Session.Expires));
        var ip = Ip(c);
        LogLoggedIn(log, ip);
        await Respond.Json(c, new AuthState { HasPassword = true, LoggedIn = true, Csrf = s.Session.Csrf }, WebJsonContext.Default.AuthState).ConfigureAwait(false);
    }

    private static Task LogoutAsync(HttpContext c, WebLoginStore store)
    {
        if (c.Request.Cookies[Cookie] is { } token)
        {
            store.EndSession(token);
        }

        c.Response.Cookies.Delete(Cookie, CookieOptions(null));
        c.Response.StatusCode = StatusCodes.Status204NoContent;
        return Task.CompletedTask;
    }

    private static async Task ChangeAsync(HttpContext c, WebLoginStore store, LoginThrottle throttle, ILogger log)
    {
        if (await Respond.Body(c, WebJsonContext.Default.PasswordChange, "Bad request body.").ConfigureAwait(false) is not { } body)
        {
            return;
        }

        if (WebLoginStore.PasswordProblem(body.NewPassword) is { } problem)
        {
            await Respond.Text(c, StatusCodes.Status400BadRequest, problem).ConfigureAwait(false);
            return;
        }

        if (!await PasswordOkAsync(c, store, throttle, body.Current, log).ConfigureAwait(false))
        {
            return;
        }

        var token = c.Request.Cookies[Cookie];
        await Task.Run(() => store.SetPassword(body.NewPassword, token), c.RequestAborted).ConfigureAwait(false);
        var ip = Ip(c);
        LogPasswordChanged(log, ip);
        c.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    // one hash at a time
    private static async Task<bool> HashOkAsync(WebLoginStore store, string password, CancellationToken ct)
    {
        await OneHash.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await Task.Run(() => store.CheckPassword(password), ct).ConfigureAwait(false);
        }
        finally
        {
            OneHash.Release();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Web login: wrong password from {Ip}")]
    private static partial void LogWrongPassword(ILogger logger, string ip);

    [LoggerMessage(Level = LogLevel.Information, Message = "Web login from {Ip}")]
    private static partial void LogLoggedIn(ILogger logger, string ip);

    [LoggerMessage(Level = LogLevel.Information, Message = "Web password changed from {Ip}, other web sessions ended")]
    private static partial void LogPasswordChanged(ILogger logger, string ip);
}
