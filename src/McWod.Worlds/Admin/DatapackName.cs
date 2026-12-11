namespace McWod.Worlds.Admin;

/// <summary>
/// Derives the file name a datapack gets from its download link.
/// </summary>
public static class DatapackName
{
    /// <summary>
    /// Gets the refusal text shown when <see cref="FromUrl"/> finds no file name in a link.
    /// </summary>
    public const string LinkRule = "The link has to end in the file name, like pack.zip.";

    /// <summary>
    /// Takes the last path part of an http or https link, decoded, and returns it when it ends in .zip as the wrapper wants, otherwise null.
    /// </summary>
    /// <param name="url">The download link.</param>
    /// <returns>
    /// The file name, or null when the link does not end in one.
    /// </returns>
    public static string? FromUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https"))
        {
            return null;
        }

        var name = Uri.UnescapeDataString(u.Segments[^1]);
        return name.EndsWith(".zip", StringComparison.Ordinal) && name.Length > 4 ? name : null;
    }
}
