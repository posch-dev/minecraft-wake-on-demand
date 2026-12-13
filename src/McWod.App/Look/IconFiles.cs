using McWod.Core.Config;
using McWod.Core.Look;
using McWod.Look;

namespace McWod.App.Look;

/// <summary>
/// Reads, checks and badges server icon files for the web.
/// </summary>
public static class IconFiles
{
    /// <summary>
    /// Gets the file name of the cached Minecraft default icon.
    /// </summary>
    public const string DefaultName = DefaultIcon.FileName;

    /// <summary>
    /// Returns whether a file holds a readable icon.
    /// </summary>
    /// <param name="file">The path of the icon file.</param>
    /// <returns>
    /// True when the file loads as an icon; otherwise, false.
    /// </returns>
    public static bool Loads(string file) => IconImage.TryLoadFile(file) is not null;

    /// <summary>
    /// Returns the PNG of an icon: a plain own icon as it is, otherwise the base icon with the state badge.
    /// </summary>
    /// <param name="own">The own icon of the state, or empty when there is none.</param>
    /// <param name="baseFile">The base icon file, or null when there is none.</param>
    /// <param name="state">The server state to badge.</param>
    /// <param name="look">The look settings for the badge.</param>
    /// <returns>
    /// The PNG bytes, or null when there is no readable icon.
    /// </returns>
    public static byte[]? Png(string own, string? baseFile, IconState state, LookConfig look)
    {
        if (own.Length > 0 && IconImage.TryLoadFile(own) is { } plain)
        {
            return plain.ToPng();
        }

        return baseFile is null ? null : IconImage.TryLoadFile(baseFile)?.WithBadge(state, look).ToPng();
    }

    /// <summary>
    /// Checks an uploaded picture by its content and writes it again as a clean PNG, or returns null with an error text.
    /// </summary>
    /// <param name="data">The uploaded bytes of the picture.</param>
    /// <param name="error">The reason for the refusal, set when null is returned.</param>
    /// <returns>
    /// The clean PNG bytes, or null when the picture was refused.
    /// </returns>
    public static byte[]? Clean(byte[] data, out string error) => IconImage.TryLoadExact(data, out error)?.ToPng();
}
