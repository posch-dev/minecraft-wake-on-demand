using McWod.Core.Config;

namespace McWod.Web;

/// <summary>
/// Represents one target of the webhooks page.
/// </summary>
internal sealed class WebhookChange
{
    /// <summary>
    /// Gets or sets the index in the opened list. Null means the target is new.
    /// </summary>
    public int? Was { get; set; }

    /// <summary>
    /// Gets or sets the target as edited, with events and fields spelled out.
    /// </summary>
    public required WebhookConfig Now { get; set; }
}
