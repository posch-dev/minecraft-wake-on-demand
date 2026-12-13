using McWod.App.Settings;
using McWod.App.Webhook;
using McWod.Core.Config;
using McWod.Core.Events;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace McWod.Web;

/// <summary>
/// Serves the Webhooks page: the list as in config.yml with defaults spelled out, save, preview and test send.
/// </summary>
internal static class WebhooksApi
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };

    /// <summary>
    /// Adds /api/webhooks, behind the login gate like every /api path.
    /// </summary>
    /// <param name="app">The web application to map the routes on, before the fallback.</param>
    /// <param name="path">The path of config.yml.</param>
    /// <param name="version">The McWOD version, used in the test message.</param>
    public static void Map(WebApplication app, string path, string version)
    {
        app.MapGet("/api/webhooks", c => ViewAsync(c, path));
        app.MapPut("/api/webhooks", c => SaveAsync(c, path));
        app.MapPost("/api/webhooks/preview", PreviewAsync);
        app.MapPost("/api/webhooks/test", c => TestAsync(c, version));
    }

    private static async Task ViewAsync(HttpContext c, string path)
    {
        var hooks = ConfigLoader.LoadFile(path).Webhooks.Select(WebhookEditor.Expand);
        var groups = WebhookEditor.Groups.Select(g => new WebhookGroup(g.Name, [.. g.Events]));
        await Respond.Json(c, new WebhooksView([.. hooks], [.. groups], [.. WebhookText.AllFields]), WebJsonContext.Default.WebhooksView).ConfigureAwait(false);
    }

    private static async Task SaveAsync(HttpContext c, string path)
    {
        if (await Respond.Body(c, WebJsonContext.Default.WebhooksBody).ConfigureAwait(false) is not { } body)
        {
            return;
        }

        if (body.Edits.Any(e => e.Was < 0 || e.Was >= body.Opened.Count))
        {
            await Respond.Text(c, StatusCodes.Status400BadRequest, "Bad request.").ConfigureAwait(false);
            return;
        }

        var opened = body.Opened.ConvertAll(WebhookEditor.Collapse);
        var edits = body.Edits.ConvertAll(e => (Was: e.Was is { } i ? opened[i] : null, Now: WebhookEditor.Collapse(e.Now)));
        if (WebhookEditor.SaveProblem([.. edits.Select(e => e.Now)]) is { } problem)
        {
            await Respond.Text(c, StatusCodes.Status400BadRequest, problem).ConfigureAwait(false);
            return;
        }

        // the page got the lists spelled out, so the file is compared in the same form
        SettingsHistory.UpdateWebhooks(path, current => WebhookEditor.Merge([.. current.Select(h => WebhookEditor.Collapse(WebhookEditor.Expand(h)))], opened, edits));
        c.Response.StatusCode = StatusCodes.Status204NoContent;
    }

    // sample data, so the look of a message can be judged without waiting for the event
    private static async Task PreviewAsync(HttpContext c)
    {
        if (await Respond.Body(c, WebJsonContext.Default.WebhookTry).ConfigureAwait(false) is not { } body)
        {
            return;
        }

        if (!WebhookText.IsEvent(body.Event))
        {
            await Respond.Text(c, StatusCodes.Status400BadRequest, "Unknown event.").ConfigureAwait(false);
            return;
        }

        var fields = new HashSet<string>(body.Hook.Fields);
        var e = Sample(body.Event);
        var text = WebhookText.Styled(e, fields, body.Hook.Style);
        if (body.Hook.Format == "json")
        {
            body.Hook.Url = "http://example.invalid/";
            using var req = WebhookEditor.Request(body.Hook, fields, e);
            text = await req.Content!.ReadAsStringAsync(c.RequestAborted).ConfigureAwait(false);
        }

        await Respond.Json(c, new WebhookPreview(text), WebJsonContext.Default.WebhookPreview).ConfigureAwait(false);
    }

    private static async Task TestAsync(HttpContext c, string version)
    {
        if (await Respond.Body(c, WebJsonContext.Default.WebhookTry).ConfigureAwait(false) is not { } body)
        {
            return;
        }

        if (WebhookEditor.TestTarget(body.Hook.Url) is not { } u)
        {
            await Respond.Text(c, StatusCodes.Status400BadRequest, WebhookEditor.BadUrl).ConfigureAwait(false);
            return;
        }

        var hook = WebhookEditor.Collapse(body.Hook);
        var reason = await WebhookEditor.TestAsync(Http, hook, version, c.RequestAborted).ConfigureAwait(false);
        await Respond.Json(c, new WebhookTestResult(u.Host, reason), WebJsonContext.Default.WebhookTestResult).ConfigureAwait(false);
    }

    private static WebhookEvent Sample(string name) => new()
    {
        Name = name,
        Time = DateTimeOffset.UtcNow,
        Player = "Gronkh",
        Who = "Notch",
        Duration = TimeSpan.FromMinutes(134),
        Online = 3,
        Max = 20,
        Until = "07:00",
        Retry = TimeSpan.FromMinutes(5),
        Reason = "example reason",
        Version = "1.2.0",
        CurrentVersion = "1.1.0",
        Ip = "192.168.1.50",
        Host = "example.duckdns.org",
    };
}
