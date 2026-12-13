namespace McWod.Web;

/// <summary>
/// Represents the POST body that sets another symbol for a world.
/// </summary>
/// <param name="Name">The directory name of the world.</param>
/// <param name="Item">The identifier of the item.</param>
internal sealed record WorldItemRequest(string Name, string Item);
