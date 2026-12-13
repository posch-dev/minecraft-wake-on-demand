using McWod.App.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace McWod.Web;

/// <summary>
/// Serves the History page: the saved setting changes from the CLI and the web, newest first. A revert goes through the own check and save of the area.
/// </summary>
internal static class SettingsHistoryApi
{
    /// <summary>
    /// Adds /api/settings-history, behind the login gate like every /api path.
    /// </summary>
    /// <param name="app">The web application to map the routes on, before the fallback.</param>
    /// <param name="configPath">The path of config.yml; the history sits beside it.</param>
    public static void Map(WebApplication app, string configPath) =>
        app.MapGet("/api/settings-history", c => Respond.Json(c, SettingsHistory.Read(configPath).ToArray(), WebJsonContext.Default.SettingChangeArray));
}
