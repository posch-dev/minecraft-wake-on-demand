using System.Net.Http;
using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Notify.Webhook;

namespace McWod.App.Webhook;

/// <summary>
/// Edits the webhook list and sends test messages. The page sees event lists spelled out, while the file keeps them short.
/// </summary>
public static class WebhookEditor
{
    /// <summary>
    /// Gets the answer text for a test URL that is not http(s).
    /// </summary>
    public const string BadUrl = WebhookNotifier.BadUrl;

    /// <summary>
    /// Gets the event groups shown on the page.
    /// </summary>
    public static IReadOnlyList<(string Name, IReadOnlyList<string> Events)> Groups => WebhookEvents.Groups;

    /// <summary>
    /// Spells out the event list of a hook.
    /// </summary>
    /// <param name="hook">The hook as the file keeps it.</param>
    /// <returns>
    /// The hook as the page shows it.
    /// </returns>
    public static WebhookConfig Expand(WebhookConfig hook) => WebhookEvents.Expand(hook);

    /// <summary>
    /// Shortens the event list of a hook again.
    /// </summary>
    /// <param name="hook">The hook as the page has it.</param>
    /// <returns>
    /// The hook as the file keeps it.
    /// </returns>
    public static WebhookConfig Collapse(WebhookConfig hook) => WebhookEvents.Collapse(hook);

    /// <summary>
    /// Returns what is wrong with the hooks about to be saved, or null if they are fine.
    /// </summary>
    /// <param name="hooks">The hooks after the edit.</param>
    /// <returns>
    /// The reason the hooks cannot be saved, or null when they are fine.
    /// </returns>
    public static string? SaveProblem(IReadOnlyList<WebhookConfig> hooks) => WebhookEvents.SaveProblem(hooks);

    /// <summary>
    /// Applies the edits from the page to what the file holds now and returns the merged list.
    /// </summary>
    /// <param name="current">The hooks in the file now.</param>
    /// <param name="opened">The hooks as the page loaded them.</param>
    /// <param name="edits">The edited hooks, with Was set to null for a new one.</param>
    /// <returns>
    /// The new list of hooks for the file.
    /// </returns>
    public static List<WebhookConfig> Merge(IReadOnlyList<WebhookConfig> current, IReadOnlyList<WebhookConfig> opened, IEnumerable<(WebhookConfig? Was, WebhookConfig Now)> edits) =>
        WebhookEvents.Merge(current, opened, [.. edits.Select(e => new WebhookEdit(e.Was, e.Now))]);

    /// <summary>
    /// Builds the request a hook would send, for the JSON preview.
    /// </summary>
    /// <param name="hook">The hook to build the request for.</param>
    /// <param name="fields">The fields to send.</param>
    /// <param name="e">The sample event.</param>
    /// <returns>
    /// The request, which is not sent.
    /// </returns>
    public static HttpRequestMessage Request(WebhookConfig hook, ISet<string> fields, WebhookEvent e) => WebhookPayload.Build(hook, fields, e);

    /// <summary>
    /// Returns the address of a test send, or null if the URL is not valid.
    /// </summary>
    /// <param name="url">The typed URL.</param>
    /// <returns>
    /// The address, or null when the URL is not http(s).
    /// </returns>
    public static Uri? TestTarget(string url) => WebhookNotifier.TestTarget(url);

    /// <summary>
    /// Sends a test message and returns an error text, or null if it worked.
    /// </summary>
    /// <param name="http">The HTTP client to send with.</param>
    /// <param name="hook">The hook to test.</param>
    /// <param name="version">The McWOD version to put in the message.</param>
    /// <param name="ct">The token that stops the send.</param>
    /// <returns>
    /// A task with the error text, or null when the message was sent.
    /// </returns>
    public static Task<string?> TestAsync(HttpClient http, WebhookConfig hook, string version, CancellationToken ct) => WebhookNotifier.TestAsync(http, hook, version, ct);
}
