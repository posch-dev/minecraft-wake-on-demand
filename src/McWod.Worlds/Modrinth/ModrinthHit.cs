namespace McWod.Worlds.Modrinth;

/// <summary>
/// Describes one project in a search result, flattened for the web.
/// </summary>
public sealed class ModrinthHit
{
    /// <summary>
    /// Gets or sets the project slug, which is what an add call takes.
    /// </summary>
    public string Slug { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the project title shown in the result list.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets how often the project was downloaded, all versions together.
    /// </summary>
    public long Downloads { get; set; }

    /// <summary>
    /// Gets or sets the short description of the project.
    /// </summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the modrinth user name of the project's author.
    /// </summary>
    public string Author { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the address of the project icon. Empty means the project has none.
    /// </summary>
    public string IconUrl { get; set; } = string.Empty;
}
