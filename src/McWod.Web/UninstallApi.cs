using McWod.App.WebLogin;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace McWod.Web;

/// <summary>
/// Serves the uninstall from the web: plan, start and progress. The flow itself is the control commands uninstall-plan, uninstall and uninstall-status.
/// </summary>
internal static class UninstallApi
{
    /// <summary>
    /// Adds /api/uninstall, behind the login gate and CSRF like every /api write.
    /// </summary>
    /// <param name="app">The web application to map the routes on, before the fallback.</param>
    /// <param name="handle">The handler for control commands.</param>
    /// <param name="store">The store holding the web password.</param>
    /// <param name="throttle">The wrong-password backoff of the login.</param>
    public static void Map(WebApplication app, ControlHandler handle, WebLoginStore store, LoginThrottle throttle)
    {
        app.MapGet("/api/uninstall", c => WebHost.Command(c, handle, "uninstall-plan"));
        app.MapGet("/api/uninstall/status", c => WebHost.Command(c, handle, "uninstall-status"));
        app.MapPost("/api/uninstall", async c =>
        {
            if (await Respond.Body(c, WebJsonContext.Default.UninstallRequest).ConfigureAwait(false) is not { } body)
            {
                return;
            }

            // a set password is asked again here, the same way and with the same backoff as the login
            if (store.HasPassword && !await LoginApi.PasswordOkAsync(c, store, throttle, body.Password, app.Logger).ConfigureAwait(false))
            {
                return;
            }

            await WebHost.Command(c, handle, "uninstall", body.Word).ConfigureAwait(false);
        });
    }
}
