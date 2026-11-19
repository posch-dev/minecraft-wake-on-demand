using System.Text;

namespace McWod.Core;

/// <summary>
/// Files written by McWOD: secrets are created 0600 on unix, tmp + rename keeps readers away from half files.
/// </summary>
public static class OwnerOnlyFile
{
    /// <summary>
    /// Opens for writing, a new file gets rw for the owner only.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="mode">Either Create or CreateNew.</param>
    /// <param name="shared">True to use the default rights of the umask, for files that other users read.</param>
    /// <returns>
    /// The stream; the caller disposes it.
    /// </returns>
    public static FileStream Create(string path, FileMode mode, bool shared = false)
    {
        var opts = new FileStreamOptions { Mode = mode, Access = FileAccess.Write };
        if (!shared && !OperatingSystem.IsWindows())
        {
            opts.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        }

        return new FileStream(path, opts);
    }

    /// <summary>
    /// Temp file + rename: readers see the old or the whole new file, never half.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="content">The new content of the file.</param>
    /// <param name="shared">True to use the default rights instead of 0600.</param>
    /// <param name="durable">True to flush the content to disk before the rename, which protects against power loss on an SD card.</param>
    public static void Replace(string path, ReadOnlySpan<byte> content, bool shared = false, bool durable = false)
    {
        var tmp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var f = Create(tmp, FileMode.Create, shared))
            {
                f.Write(content);
                if (durable)
                {
                    f.Flush(true);
                }
            }

            File.Move(tmp, path, overwrite: true);
        }
        finally
        {
            File.Delete(tmp);
        }
    }

    /// <summary>
    /// Writes UTF-8 text to the file like the byte overload does.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <param name="text">The new content of the file.</param>
    /// <param name="shared">True to use the default rights instead of 0600.</param>
    /// <param name="durable">True to flush the content to disk before the rename.</param>
    public static void Replace(string path, string text, bool shared = false, bool durable = false) =>
        Replace(path, Encoding.UTF8.GetBytes(text), shared, durable);
}
