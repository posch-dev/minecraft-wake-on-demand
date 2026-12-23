namespace McWod.Web;

/// <summary>
/// Represents the POST body that gives a world another name.
/// </summary>
/// <param name="Name">The directory name of the world until now.</param>
/// <param name="To">The new directory name.</param>
internal sealed record WorldRenameRequest(string Name, string To);
