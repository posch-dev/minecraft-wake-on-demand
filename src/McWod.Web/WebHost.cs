using System.Net;
using System.Text.Json;
using McWod.App.Control;
using McWod.App.Look;
using McWod.App.WebLogin;
using McWod.App.Worlds;
using McWod.Core.Config;
using McWod.Core.History;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace McWod.Web;

/// <summary>
/// Hosts the web UI and the JSON API over plain HTTP for the LAN. Commands go to the same handler as the control socket.
/// </summary>
public static partial class WebHost
{
    /// <summary>
    /// Builds the web application without starting it.
    /// </summary>
    /// <param name="port">The web.port value, or 0 for any free port (tests).</param>
    /// <param name="handle">The handler for control commands. It is ControlServer.HandleAsync.</param>
    /// <param name="events">The control events for the live stream, ControlServer.EventsAsync.</param>
    /// <param name="console">The console tail events, ControlServer.ConsoleEventsAsync.</param>
    /// <param name="config">The live config; the dashboard reads schedule and sleep from it.</param>
    /// <param name="configPath">The path of config.yml, which the McWOD and Webhooks pages edit.</param>
    /// <param name="version">The McWOD version, used for the webhook test.</param>
    /// <param name="logs">The provider receiving the log lines; the framework's own only from Warning up.</param>
    /// <param name="login">The web password and sessions.</param>
    /// <param name="time">The clock for the login backoff.</param>
    /// <param name="download">The backup download function, ServerAdmin.Backups.DownloadAsync.</param>
    /// <param name="worldIcon">A function returning the picture file of the active world item from what is known now (no SSH), or null when there is none.</param>
    /// <param name="worldLook">The store of what each world has of its own in the look, or null for nothing.</param>
    /// <param name="mojang">The client for the Mojang files, a fake in tests, or null to create a real one.</param>
    /// <returns>
    /// The built web application.
    /// </returns>
    public static WebApplication Build(int port, ControlHandler handle, Func<CancellationToken, IAsyncEnumerable<ControlEvent>> events, Func<CancellationToken, IAsyncEnumerable<ControlEvent>> console, McWodConfig config, string configPath, string version, ILoggerProvider logs, WebLoginStore login, TimeProvider time, Func<bool, string, Stream, CancellationToken, Task> download, Func<string?>? worldIcon = null, LookStore? worldLook = null, HttpClient? mojang = null)
    {
        var app = Start(port, logs, config.Web.LocalOnly());

        // LocalOnly is the value at start, a reload leaves it alone until the restart
        var openCsrf = System.Security.Cryptography.RandomNumberGenerator.GetHexString(48);
        bool Open() => config.Web.LocalOnly() || !config.Web.RequirePassword;
        app.Use((c, next) => HostGuard.GuardAsync(c, next, Open(), config.Web.LocalOnly()));
        var throttle = new LoginThrottle(time);
        LoginApi.Map(app, login, throttle, () => Open() ? openCsrf : null);
        UninstallApi.Map(app, handle, login, throttle);
        app.MapGet("/api/status", c => Command(c, handle, "status"));
        app.MapGet("/api/trend/{range}", c => Command(c, handle, "trend", (string)c.Request.RouteValues["range"]!));
        var dashboard = new DashboardService(handle, config.Servers[0], new LiveEvents(), time);
        DashboardApi.Map(app, dashboard, handle);
        ConsoleApi.Map(app, handle, console, dashboard);
        ExportApi.Map(app, configPath, handle, version, time);
        InviteApi.Map(app, config.Watcher, config.DuckDns);
        PaletteApi.Map(app, configPath, handle);
        LookApi.Map(app, configPath, handle, worldIcon ?? (static () => null), worldLook ?? LookStore.InMemory());
        PlayersApi.Map(app, dashboard, handle, configPath);
        PlayerHeadsApi.Map(app, configPath, time);
        var versions = new VersionLists(new HttpClient(), time, Path.GetDirectoryName(Path.GetFullPath(configPath)));
        ServerApi.Map(app, handle, configPath, versions, time);
        McwodApi.Map(app, configPath, handle, dashboard, time.GetUtcNow());
        SettingsHistoryApi.Map(app, configPath);
        WebhooksApi.Map(app, configPath, version);
        var dataDir = Path.GetDirectoryName(Path.GetFullPath(configPath))!;
        WorldsApi.Map(app, handle, time, dataDir, versions);
        var textures = new ItemPictures(mojang ?? new HttpClient(), dataDir, app.Logger);
        textures.LoadMissing();
        textures.Fetched += () => dashboard.Live.Publish("world_items", "{}");
        WorldItemsApi.Map(app, handle, textures, dataDir);
        BackupsApi.Map(app, dashboard, handle, configPath, time, download);
        app.Lifetime.ApplicationStarted.Register(() => _ = dashboard.RunAsync(events(app.Lifetime.ApplicationStopping), app.Lifetime.ApplicationStopping));

        // default fallback skips paths with a dot, files need it too
        app.MapFallback("{**path}", EmbeddedUi.ServeAsync);
        return app;
    }

    /// <summary>
    /// Builds the setup mode application, which serves only the setup page and its API behind the setup token.
    /// </summary>
    /// <param name="port">The port from web-setup.json, or 0 for any free port (tests).</param>
    /// <param name="localOnly">True to listen on loopback only, as set by web.reachable_from in the config; otherwise, false.</param>
    /// <param name="configPath">The path of the config.yml the setup writes.</param>
    /// <param name="setup">The store holding the setup token.</param>
    /// <param name="logs">The log provider.</param>
    /// <param name="time">The clock for the token backoff and the web login.</param>
    /// <returns>
    /// The built setup web application.
    /// </returns>
    public static WebApplication BuildSetup(int port, bool localOnly, string configPath, WebSetupStore setup, ILoggerProvider logs, TimeProvider time)
    {
        var app = Start(port, logs, localOnly);
        SetupApi.Map(app, setup, new LoginThrottle(time));
        SetupWizardApi.Map(app, configPath, setup, time);
        app.MapFallback("{**path}", EmbeddedUi.ServeAsync);
        return app;
    }

    /// <summary>
    /// Serves the setup page until cancelled. It throws when the port is taken.
    /// </summary>
    /// <param name="port">The port from web-setup.json.</param>
    /// <param name="localOnly">True to listen on loopback only, as set by web.reachable_from in the config; otherwise, false.</param>
    /// <param name="configPath">The path of the config.yml the setup writes.</param>
    /// <param name="setup">The store holding the setup token.</param>
    /// <param name="logs">The log provider.</param>
    /// <param name="ct">The token that stops the host when cancelled.</param>
    /// <returns>
    /// A task that completes when the host stops on cancellation.
    /// </returns>
    public static async Task RunSetupAsync(int port, bool localOnly, string configPath, WebSetupStore setup, ILoggerProvider logs, CancellationToken ct)
    {
        await using var app = BuildSetup(port, localOnly, configPath, setup, logs, TimeProvider.System);
        await ServeAsync(app, port, localOnly, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Serves the web UI until cancelled. It throws when the port is taken or similar, and the proxy goes on without web.
    /// </summary>
    /// <param name="port">The web.port value.</param>
    /// <param name="handle">The handler for control commands.</param>
    /// <param name="events">The control events for the live stream.</param>
    /// <param name="console">The console tail events.</param>
    /// <param name="config">The live config.</param>
    /// <param name="configPath">The path of config.yml.</param>
    /// <param name="version">The McWOD version.</param>
    /// <param name="logs">The log provider.</param>
    /// <param name="login">The web password and sessions.</param>
    /// <param name="download">The backup download function.</param>
    /// <param name="ct">The token that stops the host when cancelled.</param>
    /// <param name="worldIcon">A function returning the picture file of the active world item from what is known now (no SSH), or null when there is none.</param>
    /// <param name="worldLook">The store of what each world has of its own in the look, or null for nothing.</param>
    /// <returns>
    /// A task that completes when the host stops on cancellation.
    /// </returns>
    public static async Task RunAsync(int port, ControlHandler handle, Func<CancellationToken, IAsyncEnumerable<ControlEvent>> events, Func<CancellationToken, IAsyncEnumerable<ControlEvent>> console, McWodConfig config, string configPath, string version, ILoggerProvider logs, WebLoginStore login, Func<bool, string, Stream, CancellationToken, Task> download, CancellationToken ct, Func<string?>? worldIcon = null, LookStore? worldLook = null)
    {
        await using var app = Build(port, handle, events, console, config, configPath, version, logs, login, TimeProvider.System, download, worldIcon, worldLook);
        await ServeAsync(app, port, config.Web.LocalOnly(), ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs one control command and writes the JSON reply of the control socket.
    /// </summary>
    /// <param name="c">The HTTP context of the request.</param>
    /// <param name="handle">The handler for control commands.</param>
    /// <param name="cmd">The control command to run.</param>
    /// <param name="args">The arguments of the command.</param>
    /// <returns>
    /// A task that completes when the response is written.
    /// </returns>
    internal static async Task Command(HttpContext c, ControlHandler handle, string cmd, params string[] args)
    {
        var reply = await handle(cmd, args, c.RequestAborted).ConfigureAwait(false);
        await Respond.Json(c, reply, ControlJsonContext.Default.ControlResponse).ConfigureAwait(false);
    }

    // a broken or locked config file is a 409 everywhere; handlers that answer differently catch it themselves
    private static async Task ConfigErrors(HttpContext c, RequestDelegate next)
    {
        try
        {
            await next(c).ConfigureAwait(false);
        }
        catch (ConfigException e) when (!c.Response.HasStarted)
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, e.Message).ConfigureAwait(false);
        }
    }

    private static WebApplication Start(int port, ILoggerProvider logs, bool localOnly)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(logs);
        builder.Logging.AddFilter("Microsoft", LogLevel.Warning);
        builder.WebHost.ConfigureKestrel(k =>
        {
            if (localOnly)
            {
                k.ListenLocalhost(port);
            }
            else
            {
                k.Listen(IPAddress.Any, port);
            }

            // uploads raise it per endpoint
            k.Limits.MaxRequestBodySize = 1024 * 1024;
        });
        var app = builder.Build();
        app.Use(SecurityHeaders.Add);
        app.Use(ConfigErrors);

        // tab gone: a change still runs to its end like over the socket, only shutdown cancels; reads, streams, downloads stop
        app.Use((c, next) =>
        {
            if (!HttpMethods.IsGet(c.Request.Method))
            {
                c.RequestAborted = app.Lifetime.ApplicationStopping;
            }

            return next(c);
        });
        app.Use(async (c, next) =>
        {
            using var origin = EventOrigin.Enter("web");
            await next(c).ConfigureAwait(false);
        });
        return app;
    }

    private static async Task ServeAsync(WebApplication app, int port, bool localOnly, CancellationToken ct)
    {
        await app.StartAsync(ct).ConfigureAwait(false);
        LogListening(app.Logger, localOnly ? "localhost" : "0.0.0.0", port);
        await app.WaitForShutdownAsync(ct).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Web UI on http://{Host}:{Port}")]
    private static partial void LogListening(ILogger logger, string host, int port);
}
