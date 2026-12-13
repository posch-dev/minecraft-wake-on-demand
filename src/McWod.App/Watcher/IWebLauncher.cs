using McWod.App.Control;
using McWod.App.Look;
using McWod.App.WebLogin;
using McWod.Core.Config;
using Microsoft.Extensions.Logging;

namespace McWod.App.Watcher;

/// <summary>
/// Starts the web UI, supplied by the entry point because the app cannot reference the web project.
/// </summary>
public interface IWebLauncher
{
    /// <summary>
    /// Serves the setup page until cancelled.
    /// </summary>
    /// <param name="port">The port of the setup page.</param>
    /// <param name="localOnly">True to listen on loopback only.</param>
    /// <param name="configPath">The path of the config.yml file.</param>
    /// <param name="setup">The setup state and token store.</param>
    /// <param name="logs">The log provider.</param>
    /// <param name="ct">The token that stops the web UI.</param>
    /// <returns>
    /// A task that completes when the page has been stopped.
    /// </returns>
    Task RunSetupAsync(int port, bool localOnly, string configPath, WebSetupStore setup, ILoggerProvider logs, CancellationToken ct);

    /// <summary>
    /// Serves the web UI until cancelled.
    /// </summary>
    /// <param name="port">The port of the setup page.</param>
    /// <param name="handle">The handler for control commands.</param>
    /// <param name="events">The control events for the live stream.</param>
    /// <param name="console">The console tail events.</param>
    /// <param name="config">The live configuration.</param>
    /// <param name="configPath">The path of the config.yml file.</param>
    /// <param name="version">The McWOD version string.</param>
    /// <param name="logs">The log provider.</param>
    /// <param name="login">The web login store.</param>
    /// <param name="download">The callback that streams a backup to the client.</param>
    /// <param name="ct">The token that stops the web UI.</param>
    /// <param name="worldIcon">The lookup of the world icon file, or null when there is none.</param>
    /// <param name="worldLook">The look store of the worlds, or null when there is none.</param>
    /// <returns>
    /// A task that completes when the web UI has been stopped.
    /// </returns>
    Task RunAsync(int port, Func<string?, string[], CancellationToken, Task<ControlResponse>> handle, Func<CancellationToken, IAsyncEnumerable<ControlEvent>> events, Func<CancellationToken, IAsyncEnumerable<ControlEvent>> console, McWodConfig config, string configPath, string version, ILoggerProvider logs, WebLoginStore login, Func<bool, string, Stream, CancellationToken, Task> download, CancellationToken ct, Func<string?>? worldIcon = null, LookStore? worldLook = null);
}
