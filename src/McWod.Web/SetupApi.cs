using McWod.App.WebLogin;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace McWod.Web;

/// <summary>
/// Serves the setup mode: the token from the link or the field unlocks the setup, and every other /api path needs that.
/// </summary>
internal static partial class SetupApi
{
    /// <summary>
    /// The name of the setup session cookie.
    /// </summary>
    public const string Cookie = "mcwod_setup";

    /// <summary>
    /// Adds the gate and the endpoints.
    /// </summary>
    /// <param name="app">The web application to map the routes on, before the fallback.</param>
    /// <param name="setup">The store holding the setup token.</param>
    /// <param name="throttle">The wrong-token backoff, same as for the login.</param>
    public static void Map(WebApplication app, WebSetupStore setup, LoginThrottle throttle)
    {
        var sessions = new SetupSessions(setup);
        app.Use((c, next) => GateAsync(c, next, sessions));
        app.MapGet("/api/auth", c => StateAsync(c, sessions));
        app.MapPost("/api/setup/unlock", c => UnlockAsync(c, setup, sessions, throttle, app.Logger));
    }

    private static Task GateAsync(HttpContext c, RequestDelegate next, SetupSessions sessions)
    {
        var path = c.Request.Path;
        if (!path.StartsWithSegments("/api"))
        {
            return next(c);
        }

        var write = !HttpMethods.IsGet(c.Request.Method) && !HttpMethods.IsHead(c.Request.Method);
        if (write && !LoginApi.SameOrigin(c))
        {
            return Respond.Text(c, StatusCodes.Status403Forbidden, "Request from another site refused.");
        }

        if (path == "/api/auth" || path == "/api/setup/unlock")
        {
            return next(c);
        }

        if (sessions.Csrf(c.Request.Cookies[Cookie]) is not { } csrf)
        {
            return Respond.Text(c, StatusCodes.Status401Unauthorized, "Enter the setup token first.");
        }

        return write && !LoginApi.Same(c.Request.Headers[LoginApi.CsrfHeader].ToString(), csrf)
            ? Respond.Text(c, StatusCodes.Status403Forbidden, "Missing or wrong CSRF token, reload the page.")
            : next(c);
    }

    private static Task StateAsync(HttpContext c, SetupSessions sessions)
    {
        var csrf = sessions.Csrf(c.Request.Cookies[Cookie]);
        return Respond.Json(c, new AuthState { Setup = true, LoggedIn = csrf is not null, Csrf = csrf }, WebJsonContext.Default.AuthState);
    }

    private static async Task UnlockAsync(HttpContext c, WebSetupStore setup, SetupSessions sessions, LoginThrottle throttle, ILogger log)
    {
        if (await Respond.Body(c, WebJsonContext.Default.SetupUnlock, "Bad request body.").ConfigureAwait(false) is not { } body
            || await LoginApi.SlowedAsync(c, throttle, "tokens").ConfigureAwait(false))
        {
            return;
        }

        var ip = LoginApi.Ip(c);
        if (setup.Read() is null)
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, "No setup token yet. Run mcwod setup on the McWOD device.").ConfigureAwait(false);
            return;
        }

        if (!setup.Check(body.Token))
        {
            throttle.Failed(ip);
            LogWrongToken(log, ip);
            await Respond.Text(c, StatusCodes.Status403Forbidden, "Wrong setup token.").ConfigureAwait(false);
            return;
        }

        throttle.Succeeded(ip);
        var s = sessions.Start();
        c.Response.Cookies.Append(Cookie, s.Cookie, LoginApi.CookieOptions(null));
        LogUnlocked(log, ip);
        await Respond.Json(c, new AuthState { Setup = true, LoggedIn = true, Csrf = s.Csrf }, WebJsonContext.Default.AuthState).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Web setup: wrong token from {Ip}")]
    private static partial void LogWrongToken(ILogger logger, string ip);

    [LoggerMessage(Level = LogLevel.Information, Message = "Web setup opened from {Ip}")]
    private static partial void LogUnlocked(ILogger logger, string ip);
}
