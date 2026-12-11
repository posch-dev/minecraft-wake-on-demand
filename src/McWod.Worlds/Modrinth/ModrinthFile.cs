namespace McWod.Worlds.Modrinth;

/// <summary>
/// Describes the file of the version that was picked for a project.
/// </summary>
public sealed class ModrinthFile
{
    /// <summary>
    /// Gets or sets the slug of the modrinth project this file belongs to.
    /// </summary>
    public string Slug { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the display title of the project. Empty means it was not looked up, and the slug is shown instead.
    /// </summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the modrinth project id, or the slug when the answer has none.
    /// </summary>
    public string ProjectId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the modrinth version id, which an update compares.
    /// </summary>
    public string VersionId { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the version number, such as 1.3.6.
    /// </summary>
    public string VersionNumber { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the file name as modrinth has it.
    /// </summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the download address on modrinth's content server.
    /// </summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the project ids the version requires, which are installed first.
    /// </summary>
    public List<string> Requires { get; set; } = [];

    /// <summary>
    /// Gets or sets the lowercase hex SHA-512 the download is checked against.
    /// </summary>
    public string Sha512 { get; set; } = string.Empty;
}
