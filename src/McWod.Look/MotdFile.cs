using System.Text.Json;
using McWod.Core;
using Microsoft.Extensions.Logging;

namespace McWod.Look;

/// <summary>
/// Reads and writes the last MOTD values.
/// </summary>
public sealed partial class MotdFile
{
    private readonly string? _path;
    private readonly ILogger _log;

    /// <summary>
    /// Initializes a new instance of the <see cref="MotdFile"/> class, which persists the MOTD values as JSON.
    /// </summary>
    /// <param name="path">The path of the JSON file, or null to keep the values in memory only.</param>
    /// <param name="log">The logger for read and write problems.</param>
    public MotdFile(string? path, ILogger log)
    {
        _path = path;
        _log = log;
    }

    /// <summary>
    /// Reads the file.
    /// </summary>
    /// <returns>
    /// The stored MOTD values, or null when the file is missing or unusable.
    /// </returns>
    public MotdMemory? Load()
    {
        if (_path is null || !File.Exists(_path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(_path), MotdJsonContext.Default.MotdMemory) is { Props: not null, Worlds: not null } m ? m : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            LogFile(_log, _path, e.Message);
            return null;
        }
    }

    /// <summary>
    /// Writes the values atomically with owner-only access; I/O errors are logged, not thrown.
    /// </summary>
    /// <param name="memory">The MOTD values to write.</param>
    public void Save(MotdMemory memory)
    {
        if (_path is null)
        {
            return;
        }

        try
        {
            OwnerOnlyFile.Replace(_path, JsonSerializer.Serialize(memory, MotdJsonContext.Default.MotdMemory));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            LogFile(_log, _path, e.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "MOTD values file {Path}: {Error}")]
    private static partial void LogFile(ILogger logger, string path, string error);
}
