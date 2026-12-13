using McWod.Core.Config;

namespace McWod.Web;

/// <summary>
/// Answers GET /api/webhooks with the targets, events and fields spelled out, plus what can be picked.
/// </summary>
/// <param name="Hooks">The webhook targets as in config.yml.</param>
/// <param name="Groups">The events by group.</param>
/// <param name="Fields">The optional message parts.</param>
internal sealed record WebhooksView(WebhookConfig[] Hooks, WebhookGroup[] Groups, string[] Fields);
