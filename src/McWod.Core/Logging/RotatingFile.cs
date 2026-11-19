namespace McWod.Core.Logging;

/// <summary>
/// Append-only text file, rotates by size: path -> path.1 -> path.2 ...
/// </summary>
public sealed class RotatingFile : IDisposable
{
    private readonly string _path;
    private readonly long _max;
    private readonly int _keep;
    private readonly Lock _lock = new();
    private StreamWriter _w;
    private long _size;

    /// <summary>
    /// Initializes a new instance of the <see cref="RotatingFile"/> class. Takes the log file path, the size that triggers rotation and how many rotated files to keep, and opens or creates the file.
    /// </summary>
    /// <param name="path">The path of the log file.</param>
    /// <param name="maxBytes">The size in bytes that a write may not pass before the file is rotated.</param>
    /// <param name="keep">The number of rotated files to keep; 0 truncates the file instead.</param>
    public RotatingFile(string path, long maxBytes, int keep)
    {
        _path = path;
        _max = maxBytes;
        _keep = keep;
        _w = Open();
        _size = _w.BaseStream.Length;
    }

    /// <summary>
    /// Like the ctor, but a file that can't be opened gives an error text, not an exception.
    /// </summary>
    /// <param name="path">The path of the log file.</param>
    /// <param name="maxBytes">The size in bytes that a write may not pass before the file is rotated.</param>
    /// <param name="keep">The number of rotated files to keep; 0 truncates the file instead.</param>
    /// <param name="error">The reason for the failure, or null on success.</param>
    /// <returns>
    /// The rotating file, or null when it could not be created.
    /// </returns>
    public static RotatingFile? TryCreate(string path, long maxBytes, int keep, out string? error)
    {
        try
        {
            error = null;
            return new RotatingFile(path, maxBytes, keep);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            error = e.Message;
            return null;
        }
    }

    /// <summary>
    /// Writes one line, rotates first when full.
    /// </summary>
    /// <param name="line">The text of the line, without a newline.</param>
    public void WriteLine(string line)
    {
        lock (_lock)
        {
            var bytes = _w.Encoding.GetByteCount(line) + 1;
            if (_size > 0 && _size + bytes > _max)
            {
                Rotate();
            }

            _w.WriteLine(line);
            _size += bytes;
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        lock (_lock)
        {
            _w.Dispose();
        }
    }

    private StreamWriter Open() =>
        new(new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.Read)) { AutoFlush = true };

    private void Rotate()
    {
        _w.Dispose();
        if (_keep > 0)
        {
            // oldest first, so nothing gets overwritten
            for (var i = _keep; i > 1; i--)
            {
                if (File.Exists($"{_path}.{i - 1}"))
                {
                    File.Move($"{_path}.{i - 1}", $"{_path}.{i}", true);
                }
            }

            File.Move(_path, $"{_path}.1", true);
        }
        else
        {
            File.Delete(_path);
        }

        _w = Open();
        _size = 0;
    }
}
