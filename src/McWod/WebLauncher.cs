using McWod.App.Control;
using McWod.App.Look;
using McWod.App.Watcher;
using McWod.App.WebLogin;
using McWod.Core.Config;
using McWod.Web;
using Microsoft.Extensions.Logging;

namespace McWod;

/// <summary>
/// Starts the web UI for the app, which cannot reference the web project itself.
/// </summary>
internal sealed class WebLauncher : IWebLauncher
{
    /// <inheritdoc/>
    public Task RunSetupAsync(int port, bool localOnly, string configPath, WebSetupStore setup, ILoggerProvider logs, CancellationToken ct) =>
        WebHost.RunSetupAsync(port, localOnly, configPath, setup, logs, ct);

    /// <inheritdoc/>
    public Task RunAsync(int port, Func<string?, string[], CancellationToken, Task<ControlResponse>> handle, Func<CancellationToken, IAsyncEnumerable<ControlEvent>> events, Func<CancellationToken, IAsyncEnumerable<ControlEvent>> console, McWodConfig config, string configPath, string version, ILoggerProvider logs, WebLoginStore login, Func<bool, string, Stream, CancellationToken, Task> download, CancellationToken ct, Func<string?>? worldIcon = null, LookStore? worldLook = null) =>
        WebHost.RunAsync(port, new ControlHandler(handle), events, console, config, configPath, version, logs, login, download, ct, worldIcon, worldLook);
}
