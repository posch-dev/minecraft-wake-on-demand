using System.Text.Json;
using McWod.Core;
using Microsoft.Extensions.Logging;

namespace McWod.Notify.History;

/// <summary>
/// Reads and writes history.json on disk, I/O errors are logged and never thrown.
/// </summary>
internal sealed partial class HistoryFile
{
    private readonly string? _path;
    private readonly ILogger _log;

    /// <summary>
    /// Initializes a new instance of the <see cref="HistoryFile"/> class.
    /// </summary>
    /// <param name="path">History file, or null to keep the history in memory only.</param>
    /// <param name="log">Logger for read and write problems.</param>
    internal HistoryFile(string? path, ILogger log)
    {
        _path = path;
        _log = log;
    }

    /// <summary>
    /// Reads the file, and moves a broken one to .bad.
    /// </summary>
    /// <returns>
    /// The stored data, or null when there is no file or it could not be used.
    /// </returns>
    internal HistoryData? Load()
    {
        if (_path is null || !File.Exists(_path))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize(File.ReadAllText(_path), HistoryJsonContext.Default.HistoryData);
        }
        catch (JsonException e)
        {
            // keep the broken file for a look, the next save would overwrite it
            LogFile(_log, _path, e.Message + ", moved to .bad, starting empty");
            File.Move(_path, _path + ".bad", true);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            LogFile(_log, _path, e.Message);
            return null;
        }
    }

    /// <summary>
    /// Writes the data, and only logs errors.
    /// </summary>
    /// <param name="data">Data to store, caller holds the lock.</param>
    internal void Save(HistoryData data)
    {
        if (_path is null)
        {
            return;
        }

        try
        {
            // durable: sd card, power loss would leave an empty file
            OwnerOnlyFile.Replace(_path, JsonSerializer.SerializeToUtf8Bytes(data, HistoryJsonContext.Default.HistoryData), durable: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            LogFile(_log, _path, e.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "History file {Path}: {Error}")]
    private static partial void LogFile(ILogger logger, string path, string error);
}
