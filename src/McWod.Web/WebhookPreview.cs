namespace McWod.Web;

/// <summary>
/// Represents how a message looks for the picked event.
/// </summary>
/// <param name="Text">The message, or the JSON body for JSON targets.</param>
internal sealed record WebhookPreview(string Text);
