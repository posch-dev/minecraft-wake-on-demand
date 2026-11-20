using System.Threading.Channels;
using McWod.Core.Config;
using McWod.Core.Events;
using Microsoft.Extensions.Logging;

namespace McWod.Notify.Webhook;

/// <summary>
/// Queues events and posts them from a background loop. Failures are only logged, and the URL and token never are.
/// </summary>
public sealed partial class WebhookNotifier
{
    /// <summary>
    /// Gets the refusal text for a test without a usable URL.
    /// </summary>
    public const string BadUrl = "Enter a valid http(s) URL first.";
    private static readonly TimeSpan SecurityWindow = TimeSpan.FromHours(1);

    private readonly HttpClient _http;
    private readonly TimeProvider _time;
    private readonly ILogger<WebhookNotifier> _log;
    private readonly Channel<((WebhookConfig Cfg, HashSet<string> Fields) Hook, WebhookEvent Event)> _queue = Channel.CreateBounded<((WebhookConfig, HashSet<string>), WebhookEvent)>(
        new BoundedChannelOptions(200) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });

    private readonly Dictionary<string, DateTimeOffset> _seen = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();
    private volatile (WebhookConfig Cfg, HashSet<string> Fields)[] _hooks;

    /// <summary>
    /// Initializes a new instance of the <see cref="WebhookNotifier"/> class.
    /// </summary>
    /// <param name="hooks">Validated webhook configs, disabled ones are ignored.</param>
    /// <param name="http">HTTP client used for delivery, its timeout is set by the caller.</param>
    /// <param name="time">Clock for the spam filter window and event timestamps.</param>
    /// <param name="log">Logger for failed deliveries.</param>
    public WebhookNotifier(IEnumerable<WebhookConfig> hooks, HttpClient http, TimeProvider time, ILogger<WebhookNotifier> log)
    {
        _hooks = Build(hooks);
        _http = http;
        _time = time;
        _log = log;
    }

    /// <summary>
    /// Raised for every event that passed the spam filter, whether a target wants it or not, and for delivery results (history).
    /// </summary>
    public event EventHandler<WebhookEvent>? Raised;

    /// <summary>
    /// Gets a value indicating whether at least one enabled target is configured.
    /// </summary>
    public bool Any => _hooks.Length > 0;

    /// <summary>
    /// Returns the target of a test, or null when it is not an http(s) URL.
    /// </summary>
    /// <param name="url">The webhook URL as typed by the user.</param>
    /// <returns>
    /// A parsed URL, or null when it is not usable (say <see cref="BadUrl"/>).
    /// </returns>
    public static Uri? TestTarget(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" ? u : null;

    /// <summary>
    /// Sends one test message without queuing or logging anything.
    /// </summary>
    /// <param name="http">HTTP client used for delivery, its timeout is set by the caller.</param>
    /// <param name="hook">The webhook target as currently edited, possibly unsaved.</param>
    /// <param name="version">Version text shown in the test message.</param>
    /// <param name="ct">Token that cancels the request.</param>
    /// <returns>
    /// The failure reason, or null when the message was delivered.
    /// </returns>
    public static Task<string?> TestAsync(HttpClient http, WebhookConfig hook, string version, CancellationToken ct) =>
        PostAsync(http, hook, WebhookText.FieldsOf(hook), new WebhookEvent { Name = "mcwod_started", Time = DateTimeOffset.UtcNow, Version = version }, ct);

    /// <summary>
    /// Swaps the targets on a config reload, while what is queued already goes out as it was.
    /// </summary>
    /// <param name="hooks">Validated webhook configs.</param>
    public void Update(IEnumerable<WebhookConfig> hooks) => _hooks = Build(hooks);

    /// <summary>
    /// Queues the event for every target that wants it, and never blocks or throws.
    /// </summary>
    /// <param name="e">Event to queue, filtered per target by event list and player list.</param>
    public void Notify(WebhookEvent e)
    {
        if (e.Name is "hostname_blocked" or "ip_rate_limited" or "wake_denied_list" && !FirstThisHour(e))
        {
            return;
        }

        Raised?.Invoke(this, e);
        if (!WebhookText.IsEvent(e.Name))
        {
            return; // log-only event
        }

        foreach (var hook in _hooks)
        {
            var c = hook.Cfg;

            // backup_done is opt-in, only a target that lists it gets it
            if ((c.Events.Count > 0 ? !c.Events.Contains(e.Name) : e.Name == "backup_done")
                || (e.Name is "player_join" or "player_leave" && c.Players.Count > 0 && !c.Players.Contains(e.Player ?? string.Empty, StringComparer.OrdinalIgnoreCase)))
            {
                continue;
            }

            _queue.Writer.TryWrite((hook, e));
        }
    }

    /// <summary>
    /// Posts until <see cref="Complete"/> is called and the queue is empty.
    /// </summary>
    /// <param name="ct">Token that stops the loop and drops the remaining queue.</param>
    /// <returns>
    /// A task that completes when the queue is drained or cancelled.
    /// </returns>
    public async Task RunAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var (hook, e) in _queue.Reader.ReadAllAsync(ct).ConfigureAwait(false))
            {
                await SendAsync(hook, e, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // shutdown
        }
    }

    /// <summary>
    /// Signals that no more events come, so RunAsync ends after the queue is sent.
    /// </summary>
    public void Complete() => _queue.Writer.TryComplete();

    [LoggerMessage(Level = LogLevel.Warning, Message = "Webhook to {Host} failed: {Reason}")]
    private static partial void LogFailed(ILogger logger, string host, string reason);

    // disabled targets never get in
    private static (WebhookConfig, HashSet<string>)[] Build(IEnumerable<WebhookConfig> hooks) =>
        [.. hooks.Where(h => h.Enabled).Select(h => (h, WebhookText.FieldsOf(h)))];

    // null = delivered; the reason never carries the url (the exception message can)
    private static async Task<string?> PostAsync(HttpClient http, WebhookConfig cfg, ISet<string> fields, WebhookEvent e, CancellationToken ct)
    {
        try
        {
            using var req = WebhookPayload.Build(cfg, fields, e);
            using var resp = await http.SendAsync(req, ct).ConfigureAwait(false);
            return resp.IsSuccessStatusCode ? null : $"HTTP {(int)resp.StatusCode}";
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            return ex is HttpRequestException h ? h.HttpRequestError.ToString() : "timeout";
        }
    }

    // security spam: once per event + IP per hour
    private bool FirstThisHour(WebhookEvent e)
    {
        var now = _time.GetUtcNow();
        var key = $"{e.Name}|{e.Ip}";
        lock (_lock)
        {
            foreach (var old in _seen.Where(s => now - s.Value >= SecurityWindow).Select(s => s.Key).ToList())
            {
                _seen.Remove(old);
            }

            return _seen.TryAdd(key, now);
        }
    }

    private async Task SendAsync((WebhookConfig Cfg, HashSet<string> Fields) hook, WebhookEvent e, CancellationToken ct)
    {
        var host = Uri.TryCreate(hook.Cfg.Url, UriKind.Absolute, out var u) ? u.Host : "?";
        var reason = await PostAsync(_http, hook.Cfg, hook.Fields, e, ct).ConfigureAwait(false);
        if (reason is not null)
        {
            LogFailed(_log, host, reason);
        }

        // straight to the log, never back into the queue
        Raised?.Invoke(this, new WebhookEvent { Name = reason is null ? "webhook_sent" : "webhook_failed", Time = _time.GetUtcNow(), Host = host, Reason = reason is null ? e.Name : $"{reason} ({e.Name})" });
    }
}
