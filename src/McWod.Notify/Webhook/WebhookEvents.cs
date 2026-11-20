using McWod.Core.Config;
using McWod.Core.Events;

namespace McWod.Notify.Webhook;

/// <summary>
/// Decides which events a webhook target receives. Holds the editor groups and the rule that an empty list means the default set.
/// </summary>
public static class WebhookEvents
{
    /// <summary>
    /// Gets the marker that stands in for "nothing picked" while editing, because an empty config list would mean the default set.
    /// </summary>
    public const string None = "(none)";

    /// <summary>
    /// Gets the event groups of the editor as a group name and its events, with every event in exactly one group.
    /// </summary>
    public static readonly IReadOnlyList<(string Name, IReadOnlyList<string> Events)> Groups =
    [
        ("Server", ["wake_started", "server_online", "wake_failed", "sleep_soon", "server_sleeping", "server_stopped", "server_crashed", "wake_suspended", "wake_resumed", "backup_failed", "backup_done", "change_done", "change_failed", "disk_low"]),
        ("Players", ["player_join", "player_leave", "player_first_join", "server_empty", "server_full"]),
        ("Schedule", ["uptime_started", "downtime_soon", "downtime_started", "wake_denied_schedule"]),
        ("Security", ["wake_denied_list", "hostname_blocked", "ip_rate_limited"]),
        ("System", ["ip_changed", "dyndns_failed", "update_available", "updated", "update_failed", "update_rolled_back", "mcwod_started", "mcwod_stopped"]),
    ];

    /// <summary>
    /// Returns the reason a list of targets cannot be saved because one has no event left, or null when it can be saved.
    /// </summary>
    /// <param name="hooks">Targets as they would be saved, in list order.</param>
    /// <returns>
    /// A message naming the first offending target, or null when the list can be saved.
    /// </returns>
    public static string? SaveProblem(IReadOnlyList<WebhookConfig> hooks)
    {
        var empty = hooks.ToList().FindIndex(h => h.Events.Contains(None));
        return empty < 0 ? null : $"Webhook {empty + 1}: pick at least one event, or turn it off with Enabled.";
    }

    /// <summary>
    /// Applies only the edits to the list as it is in the file now, so targets saved elsewhere in the meantime stay.
    /// </summary>
    /// <param name="current">List fresh from the file.</param>
    /// <param name="opened">List the editor started with.</param>
    /// <param name="edits">What the editor has now, a missing target was deleted.</param>
    /// <returns>
    /// A new list: the current file content with only the edits applied, new targets appended.
    /// </returns>
    /// <exception cref="ConfigException">An edited or deleted target is not in the file like that anymore.</exception>
    public static List<WebhookConfig> Merge(IReadOnlyList<WebhookConfig> current, IReadOnlyList<WebhookConfig> opened, IReadOnlyList<WebhookEdit> edits)
    {
        List<WebhookConfig> result = [.. current];
        for (var i = 0; i < opened.Count; i++)
        {
            var was = opened[i];
            var now = edits.FirstOrDefault(e => ReferenceEquals(e.Was, was))?.Now;
            if (now is not null && now.SameAs(was))
            {
                continue;
            }

            var at = result.FindIndex(was.SameAs);
            if (at < 0)
            {
                throw new ConfigException($"Webhook {i + 1} was changed or deleted elsewhere meanwhile. Cancel and open the webhooks again.");
            }

            result.RemoveAt(at);
            if (now is not null)
            {
                result.Insert(at, now.Clone());
            }
        }

        return [.. result, .. edits.Where(e => e.Was is null).Select(e => e.Now.Clone())];
    }

    /// <summary>
    /// Returns the events an empty events list sends, which is all but backup_done (opt-in).
    /// </summary>
    /// <returns>
    /// A new set of event names, safe to change.
    /// </returns>
    public static HashSet<string> Defaults() => [.. WebhookText.EventNames.Where(n => n != "backup_done")];

    /// <summary>
    /// Returns the events a target receives.
    /// </summary>
    /// <param name="hook">The webhook target, an empty events list means the default set.</param>
    /// <returns>
    /// A new set of event names the target gets, the none marker removed.
    /// </returns>
    public static HashSet<string> Selected(WebhookConfig hook) => hook.Events.Count == 0 ? Defaults() : [.. hook.Events.Where(e => e != None)];

    /// <summary>
    /// Returns a copy with events and fields spelled out (defaults filled in), as an editor shows it.
    /// </summary>
    /// <param name="hook">The webhook target as stored in the config.</param>
    /// <returns>
    /// A copy of the target with its events normalized.
    /// </returns>
    public static WebhookConfig Expand(WebhookConfig hook)
    {
        var c = hook.Clone();
        var events = Selected(hook);
        c.Events = [.. WebhookText.EventNames.Where(events.Contains)];
        c.Fields = [.. WebhookText.AllFields.Where(WebhookText.FieldsOf(hook).Contains)];
        return c;
    }

    /// <summary>
    /// Returns the opposite of <see cref="Expand"/>, a copy that writes the empty-list defaults back.
    /// </summary>
    /// <param name="hook">The webhook target as edited, with event lists spelled out.</param>
    /// <returns>
    /// A new target for the config.
    /// </returns>
    public static WebhookConfig Collapse(WebhookConfig hook)
    {
        var c = hook.Clone();
        c.Events = ToList(new HashSet<string>(hook.Events.Where(WebhookText.IsEvent)));
        c.Fields = WebhookText.FieldsToList(new HashSet<string>(hook.Fields.Where(WebhookText.AllFields.Contains)));
        return c;
    }

    /// <summary>
    /// Returns the list to write into the config.
    /// </summary>
    /// <param name="selected">The events picked in the editor.</param>
    /// <returns>
    /// Empty when it is the default set, <see cref="None"/> alone when nothing is picked.
    /// </returns>
    public static List<string> ToList(ISet<string> selected) =>
        selected.Count == 0 ? [None] : selected.SetEquals(Defaults()) ? [] : [.. WebhookText.EventNames.Where(selected.Contains)];
}
