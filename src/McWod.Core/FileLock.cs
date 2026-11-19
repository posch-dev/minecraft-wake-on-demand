namespace McWod.Core;

/// <summary>
/// One writer at a time for the files next to config.yml, across threads and processes (service, cli).
/// </summary>
public static class FileLock
{
    private const string FileName = ".config-lock";
    private static readonly TimeSpan MaxWait = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Waits until the lock is free and returns a handle that releases it. The lock is not reentrant and the system frees it when the process dies.
    /// </summary>
    /// <param name="path">The file to change; the lock file sits beside it and stays.</param>
    /// <param name="wait">The longest time to wait for the lock, or null for the default of 5 seconds.</param>
    /// <returns>
    /// A disposable that frees the lock when disposed.
    /// </returns>
    /// <exception cref="IOException">The lock is still taken after the wait, or the folder is not usable.</exception>
    public static IDisposable Take(string path, TimeSpan? wait = null)
    {
        var file = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, FileName);
        var start = TimeProvider.System.GetTimestamp();
        while (true)
        {
            try
            {
                return Open(file);
            }
            catch (Exception e) when (e is UnauthorizedAccessException or (IOException and not DirectoryNotFoundException))
            {
                if (TimeProvider.System.GetElapsedTime(start) >= (wait ?? MaxWait))
                {
                    throw new IOException($"another save is still running or {file} is not usable, try again ({e.Message})", e);
                }

                Thread.Sleep(20);
            }
        }
    }

    // read access is enough to lock, so a file made by root works for the service user too
    private static FileStream Open(string file)
    {
        var f = new FileStream(file, FileMode.OpenOrCreate, FileAccess.Read, FileShare.None);
        try
        {
            if (!OperatingSystem.IsWindows() && !File.GetUnixFileMode(f.SafeFileHandle).HasFlag(UnixFileMode.OtherRead))
            {
                // set after creating, the umask would cut it
                File.SetUnixFileMode(f.SafeFileHandle, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.OtherRead);
            }

            return f;
        }
        catch
        {
            f.Dispose();
            throw;
        }
    }
}
