using McWod.Core.Config;
using McWod.Core.Logging;
using Microsoft.Extensions.Logging;

namespace McWod.App.Logging;

/// <summary>
/// Creates loggers that write to stdout in the format "yyyy-MM-dd HH:mm:ss [INFO] msg". The setting log.file switches them to a rotating file.
/// </summary>
internal sealed class ConsoleLoggerFactory : ILoggerFactory, ILoggerProvider
{
    /// <summary>
    /// Gets the rotating log file once the config is read, or null while logging goes to stdout.
    /// </summary>
    internal RotatingFile? File { get; private set; }

    /// <inheritdoc/>
    public ILogger CreateLogger(string categoryName) => new ConsoleLogger(this);

    /// <inheritdoc/>
    public void AddProvider(ILoggerProvider provider) => throw new NotSupportedException();

    /// <inheritdoc/>
    public void Dispose() => File?.Dispose();

    /// <summary>
    /// Switches logging to the file from now on if the config asks for one, and returns an error text if that fails.
    /// </summary>
    /// <param name="c">The log section of the configuration.</param>
    /// <returns>
    /// The reason log.file cannot be used (logging then stays on stdout), or null when the config is fine.
    /// </returns>
    internal string? UseConfig(LogConfig c)
    {
        if (c.File.Length == 0)
        {
            return null;
        }

        File = RotatingFile.TryCreate(c.File, c.MaxSizeMb * 1024L * 1024, c.Keep, out var error);
        return error is null ? null : $"log.file \"{c.File}\" can't be used, logging to stdout: {error}";
    }
}
