namespace McWod.Web;

/// <summary>
/// Represents the events of one group in the webhook editor.
/// </summary>
/// <param name="Name">The name of the group.</param>
/// <param name="Events">The names of the events in the group.</param>
internal sealed record WebhookGroup(string Name, string[] Events);
