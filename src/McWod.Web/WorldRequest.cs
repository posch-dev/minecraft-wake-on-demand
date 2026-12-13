namespace McWod.Web;

/// <summary>
/// Represents the POST body that names one world, used for use and delete.
/// </summary>
/// <param name="Name">The directory name of the world.</param>
internal sealed record WorldRequest(string Name);
