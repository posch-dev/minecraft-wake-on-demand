using McWod.App.Check;
using McWod.App.Uninstall;
using McWod.App.WebLogin;
using McWod.Core.Config;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace McWod.Web;

/// <summary>
/// Serves the calls of the setup page, which sit behind the setup token.
/// </summary>
internal static partial class SetupWizardApi
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    /// <summary>
    /// Adds the endpoints.
    /// </summary>
    /// <param name="app">The web application to map the routes on, before the fallback.</param>
    /// <param name="configPath">The path of the config.yml written at the end.</param>
    /// <param name="setup">The store holding the setup token and port; the port becomes web.port.</param>
    /// <param name="time">The clock for the web login.</param>
    /// <param name="detect">A function resolving an IP address to a MAC address, faked in tests, or null to use ping and the ARP cache.</param>
    /// <param name="mojang">The client for the Mojang files, a fake handler in tests, or null to create a real one.</param>
    public static void Map(WebApplication app, string configPath, WebSetupStore setup, TimeProvider time, Func<string, Task<string?>>? detect = null, HttpClient? mojang = null)
    {
        var dataDir = Path.GetDirectoryName(Path.GetFullPath(configPath))!;
        var jobs = new SetupJobs(detect ?? HostLookup.DetectMacAsync, app.Lifetime.ApplicationStopping);
        app.MapPost("/api/setup/validate", c => WithBody(c, (r) => Respond.Json(c, r.Draft.Problems(), WebJsonContext.Default.IReadOnlyDictionaryStringString)));
        app.MapGet("/api/setup/job", c => Respond.Json(c, jobs.State, WebJsonContext.Default.SetupJobState));
        app.MapPost("/api/setup/scan", c => StartAsync(c, jobs.StartScan));
        app.MapPost("/api/setup/detect", c => WithBody(c, r => NeedsAsync(c, r.Draft, ["ip"]) ?? StartAsync(c, () => jobs.StartDetect(r.Draft.Ip.Trim()))));
        app.MapPost("/api/setup/ssh", c => WithBody(c, r => NeedsAsync(c, r.Draft, ["ip", "user", "port"]) ?? (r.Password.Length == 0
            ? Respond.Text(c, StatusCodes.Status400BadRequest, "Enter the password of the server PC user.")
            : StartAsync(c, () =>
            {
                UninstallMark.Forget(configPath);
                return jobs.StartSsh(r.Draft, r.Password);
            }))));
        app.MapPost("/api/setup/mojang", c => Respond.Json(c, jobs.StartMojang(dataDir, mojang ?? new HttpClient { Timeout = TimeSpan.FromMinutes(5) }), WebJsonContext.Default.SetupJobState));
        app.MapGet("/api/setup/mojang", c => Respond.Json(c, jobs.Mojang, WebJsonContext.Default.SetupJobState));
        app.MapPost("/api/setup/trust", async c =>
        {
            if (await Respond.Body(c, WebJsonContext.Default.SetupTrust, "Bad request body.").ConfigureAwait(false) is { } body)
            {
                jobs.Trust(body.Trust);
                c.Response.StatusCode = StatusCodes.Status204NoContent;
            }
        });
        app.MapPost("/api/setup/check", c => WithBody(c, r => CheckAsync(c, r.Draft, configPath, jobs.Access)));
        app.MapGet("/api/setup/progress", c => Respond.Json(c, setup.Read()?.Progress ?? new SetupProgress(), WebJsonContext.Default.SetupProgress));
        app.MapPost("/api/setup/progress", async c =>
        {
            if (await Respond.Body(c, WebJsonContext.Default.SetupProgress, "Bad request body.").ConfigureAwait(false) is { } body)
            {
                c.Response.StatusCode = setup.SaveProgress(configPath, body) ? StatusCodes.Status204NoContent : StatusCodes.Status409Conflict;
            }
        });
        app.MapGet("/api/setup/existing", c => Respond.Json(c, File.Exists(configPath) ? Path.GetFullPath(configPath) : null, WebJsonContext.Default.String!));
        app.MapPost("/api/setup/keep", c => KeepAsync(c, configPath, setup));
        app.MapPost("/api/setup/save", c => WithBody(c, r => SaveAsync(c, r, configPath, setup, time, app.Logger)));
    }

    private static async Task WithBody(HttpContext c, Func<SetupRequest, Task> run)
    {
        if (await Respond.Body(c, WebJsonContext.Default.SetupRequest, "Bad request body.").ConfigureAwait(false) is { } body)
        {
            await run(body).ConfigureAwait(false);
        }
    }

    // 400 when one of the fields the call needs is not valid yet, null = go on
    private static Task? NeedsAsync(HttpContext c, ConfigDraft d, string[] keys) =>
        d.Problems().Where(p => keys.Contains(p.Key)).Select(p => p.Value).FirstOrDefault() is { } why
            ? Respond.Text(c, StatusCodes.Status400BadRequest, $"Fix the form first ({why}).")
            : null;

    private static Task StartAsync(HttpContext c, Func<SetupJobState?> start) =>
        start() is { } job
            ? Respond.Json(c, job, WebJsonContext.Default.SetupJobState)
            : Respond.Text(c, StatusCodes.Status409Conflict, "Another step is still running.");

    // why the draft cannot be saved, null = fine
    private static string? Problem(ConfigDraft d) => d.Problems().Count > 0 ? "A step is incomplete, go back and fix it." : d.Check();

    private static async Task CheckAsync(HttpContext c, ConfigDraft d, string configPath, string? access)
    {
        var reply = new SetupCheckReply { Summary = SetupSummary.Lines(d, Path.GetFullPath(configPath), access) };
        reply.Problem = Problem(d);
        if (reply.Problem is null)
        {
            var lines = new List<CheckLine>();
            await SetupCheck.Real(d.ToConfig(), Http, NullLoggerFactory.Instance, false, lines.Add).RunAsync(c.RequestAborted).ConfigureAwait(false);
            reply.Lines = lines;
        }

        await Respond.Json(c, reply, WebJsonContext.Default.SetupCheckReply).ConfigureAwait(false);
    }

    // "keep it and quit": no token = setup mode ends, the old config runs again
    private static Task KeepAsync(HttpContext c, string configPath, WebSetupStore setup)
    {
        if (!File.Exists(configPath))
        {
            return Respond.Text(c, StatusCodes.Status409Conflict, "There is no config yet, finish the setup.");
        }

        setup.End();
        c.Response.StatusCode = StatusCodes.Status204NoContent;
        return Task.CompletedTask;
    }

    // password first, config last: the config ends the setup mode and the new login must be there by then
    private static async Task SaveAsync(HttpContext c, SetupRequest r, string configPath, WebSetupStore setup, TimeProvider time, ILogger log)
    {
        // another device was faster, setup mode ends within seconds
        if (!setup.Active(configPath))
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, "The setup is already done. Reload the page in a minute.").ConfigureAwait(false);
            return;
        }

        if (!r.Replace && File.Exists(configPath))
        {
            await Respond.Text(c, StatusCodes.Status409Conflict, $"{Path.GetFullPath(configPath)} already exists. Reload the page to replace it with a new one.").ConfigureAwait(false);
            return;
        }

        var d = r.Draft;
        d.WebPort = setup.Read()?.Port ?? d.WebPort;
        if ((WebLoginStore.PasswordProblem(r.Password) ?? Problem(d)) is { } problem)
        {
            await Respond.Text(c, StatusCodes.Status400BadRequest, problem).ConfigureAwait(false);
            return;
        }

        var login = new WebLoginStore(WebLoginStore.PathNextTo(configPath), time);
        await Task.Run(() => login.SetPassword(r.Password), c.RequestAborted).ConfigureAwait(false);
        var s = login.StartSession();
        c.Response.Cookies.Append(LoginApi.Cookie, s.Token, LoginApi.CookieOptions(s.Session.Expires));
        UninstallMark.Forget(configPath);
        var old = d.Save(configPath, r.Replace);

        var ip = LoginApi.Ip(c);
        LogSaved(log, ip, old ?? "none");
        await Respond.Json(c, old, WebJsonContext.Default.String!).ConfigureAwait(false);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Web setup: config saved from {Ip}, copy of the old one: {Old}")]
    private static partial void LogSaved(ILogger logger, string ip, string old);
}
