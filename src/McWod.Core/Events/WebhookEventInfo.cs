namespace McWod.Core.Events;

/// <summary>
/// Look of one event: symbols, ntfy tag, title, color, priority.
/// </summary>
/// <param name="Unicode">The plain Unicode symbol.</param>
/// <param name="Emoji">The emoji symbol.</param>
/// <param name="Tag">The ntfy tag.</param>
/// <param name="Title">The notification title.</param>
/// <param name="Color">The embed color as an RGB integer.</param>
/// <param name="Priority">The ntfy priority.</param>
internal sealed record WebhookEventInfo(string Unicode, string Emoji, string Tag, string Title, int Color, int Priority);
