using McWod.Worlds.Admin;

namespace McWod.App.Worlds;

/// <summary>
/// Provides datapack rules for the web, so that it does not reach into McWod.Worlds.
/// </summary>
public static class PackFacts
{
    /// <summary>
    /// Gets the rule text that says what a datapack link has to look like.
    /// </summary>
    public const string LinkRule = DatapackName.LinkRule;

    /// <summary>
    /// Gets the biggest allowed upload in bytes.
    /// </summary>
    public const long UploadLimit = DatapackUpload.Limit;

    /// <summary>
    /// Gets the folder where uploads wait for the server.
    /// </summary>
    public static string UploadDir => DatapackUpload.Dir;

    /// <summary>
    /// Returns the pack file name taken from a link, or null if there is none.
    /// </summary>
    /// <param name="url">The link to the zip file.</param>
    /// <returns>
    /// The file name, or null when the link does not end in one.
    /// </returns>
    public static string? NameFromUrl(string url) => DatapackName.FromUrl(url);

    /// <summary>
    /// Inspects an uploaded world zip and names the first problem that blocks importing it.
    /// </summary>
    /// <param name="zip">The uploaded zip stream.</param>
    /// <returns>
    /// The problem found, or null when the upload is fine.
    /// </returns>
    public static string? CheckUpload(Stream zip) => DatapackUpload.Check(zip);

    /// <summary>
    /// Returns the row text of a datapack, taking available updates into account.
    /// </summary>
    /// <param name="p">The datapack.</param>
    /// <param name="updates">The known updates.</param>
    /// <returns>
    /// The note about the pack, or an empty string when there is nothing to say.
    /// </returns>
    public static string Note(DatapackInfo p, IEnumerable<DatapackUpdate> updates) => DatapackNote.Describe(p, updates);
}
