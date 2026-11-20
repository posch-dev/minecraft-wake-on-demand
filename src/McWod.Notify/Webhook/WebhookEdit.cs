using McWod.Core.Config;

namespace McWod.Notify.Webhook;

/// <summary>
/// One target in the webhook editor, with its state when opened and as edited.
/// </summary>
/// <param name="Was">As it was in the file when the editor opened, or null when new.</param>
/// <param name="Now">The target as edited.</param>
public sealed record WebhookEdit(WebhookConfig? Was, WebhookConfig Now);
