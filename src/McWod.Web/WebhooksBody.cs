using McWod.Core.Config;

namespace McWod.Web;

/// <summary>
/// Represents the body of PUT /api/webhooks: the list the page loaded and what it has now. Both are required, so that half a body cannot look like everything was deleted.
/// </summary>
internal sealed class WebhooksBody
{
    /// <summary>
    /// Gets or sets the targets as the page got them.
    /// </summary>
    public required List<WebhookConfig> Opened { get; set; }

    /// <summary>
    /// Gets or sets the targets as edited. An opened target that is missing was deleted.
    /// </summary>
    public required List<WebhookChange> Edits { get; set; }
}
