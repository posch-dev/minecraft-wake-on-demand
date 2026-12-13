using System.Globalization;
using Microsoft.Extensions.Logging;

namespace McWod.App.Logging;

/// <summary>
/// Writes one line per entry for Information and up, to stdout or the rotating file.
/// </summary>
internal sealed class ConsoleLogger(ConsoleLoggerFactory owner) : ILogger
{
    /// <inheritdoc/>
    public IDisposable? BeginScope<TState>(TState state)
        where TState : notnull => null;

    /// <inheritdoc/>
    public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Information;

    /// <inheritdoc/>
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel))
        {
            return;
        }

        var level = logLevel switch
        {
            LogLevel.Information => "INFO",
            LogLevel.Warning => "WARNING",
            _ => "ERROR",
        };
        var now = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        var line = $"{now} [{level}] {formatter(state, exception)}";
        if (owner.File is { } f)
        {
            try
            {
                f.WriteLine(line);
            }
            catch (IOException)
            {
                // disk full etc: don't take the caller down
                Console.Out.WriteLine(line);
            }
        }
        else
        {
            Console.Out.WriteLine(line);
        }
    }
}
