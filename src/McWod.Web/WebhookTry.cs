using McWod.Core.Config;

namespace McWod.Web;

/// <summary>
/// Represents the POST body of preview and test: one target as edited, not saved yet.
/// </summary>
internal sealed class WebhookTry
{
    /// <summary>
    /// Gets or sets the target, with events and fields spelled out.
    /// </summary>
    public WebhookConfig Hook { get; set; } = new();

    /// <summary>
    /// Gets or sets the event to show. Only the preview uses it.
    /// </summary>
    public string Event { get; set; } = "player_join";
}
