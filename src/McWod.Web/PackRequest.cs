namespace McWod.Web;

/// <summary>
/// Represents the POST body of a datapack action, where each action reads what it needs.
/// </summary>
/// <param name="World">The world directory name.</param>
/// <param name="Name">The file name in datapacks/ for toggle, update and remove, or null for other actions.</param>
/// <param name="Enabled">For toggle, the new state; otherwise, false.</param>
/// <param name="Url">For add-url, the link to the .zip file, or null for other actions.</param>
/// <param name="Slug">For add-modrinth, the project slug, or null for other actions.</param>
internal sealed record PackRequest(string World, string? Name, bool Enabled, string? Url, string? Slug);
