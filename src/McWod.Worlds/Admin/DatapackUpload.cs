using System.IO.Compression;

namespace McWod.Worlds.Admin;

/// <summary>
/// Checks an uploaded datapack zip for its size limit and content and names the temp folder in which the web hands uploaded files over.
/// </summary>
public static class DatapackUpload
{
    /// <summary>
    /// Gets the largest upload size in bytes, the same limit the wrapper takes.
    /// </summary>
    public const long Limit = 50 * 1024 * 1024;

    /// <summary>
    /// Gets the folder in which the web parks an uploaded file until the control command sends it on.
    /// </summary>
    public static string Dir { get; } = Path.Combine(Path.GetTempPath(), "mcwod-upload");

    /// <summary>
    /// Checks that a zip holds a pack.mcmeta in its root and returns an error text, or null when the zip is fine.
    /// </summary>
    /// <param name="zip">The seekable stream of the uploaded zip file.</param>
    /// <returns>
    /// The error text, or null when the zip is fine.
    /// </returns>
    public static string? Check(Stream zip)
    {
        if (zip.Length is 0 or > Limit)
        {
            return "The file has to be 1 byte to 50 MB.";
        }

        try
        {
            using var archive = new ZipArchive(zip, ZipArchiveMode.Read, true);
            return archive.GetEntry("pack.mcmeta") is null ? "No pack.mcmeta in the root of the zip." : null;
        }
        catch (InvalidDataException)
        {
            return "Not a zip file.";
        }
    }

    /// <summary>
    /// Tells whether a path lies straight in <see cref="Dir"/>. Only such files count, so that a control client cannot send other files off the PC.
    /// </summary>
    /// <param name="path">The file path taken from the command.</param>
    /// <returns>
    /// True when the path is a file parked in the upload folder; otherwise, false.
    /// </returns>
    public static bool IsParked(string path) => Path.GetFullPath(path) is var full && Path.GetDirectoryName(full) == Dir && File.Exists(full);
}
