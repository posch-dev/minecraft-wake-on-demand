using McWod.Core;
using Microsoft.Extensions.Logging;

namespace McWod.Power.Server;

/// <summary>
/// Holds the log messages of one server's parts.
/// </summary>
internal static partial class ServerLog
{
    [LoggerMessage(Level = LogLevel.Information, Message = "{Server}: {Previous} -> {Current}")]
    internal static partial void LogState(ILogger logger, string server, ServerState previous, ServerState current);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Server}: wake refused, {Seconds}s cooldown left ({Failures} failures in a row)")]
    internal static partial void LogCooldown(ILogger logger, string server, int seconds, int failures);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Server}: PC asleep, sending WoL")]
    internal static partial void LogSendingWol(ILogger logger, string server);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Server}: PC up, starting container")]
    internal static partial void LogStarting(ILogger logger, string server);

    [LoggerMessage(Level = LogLevel.Error, Message = "{Server}: {What} not ready within {Seconds}s")]
    internal static partial void LogTimeout(ILogger logger, string server, string what, int seconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Server}: Minecraft takes longer than {Seconds}s to start, still waiting")]
    internal static partial void LogSlowStart(ILogger logger, string server, int seconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "{Server}: wake failed: {Error}")]
    internal static partial void LogWakeError(ILogger logger, string server, string error);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Server}: wake failed ({Failures} in a row), next try in {Seconds}s")]
    internal static partial void LogBackoff(ILogger logger, string server, int failures, int seconds);

    [LoggerMessage(Level = LogLevel.Error, Message = "{Server}: stop failed: {Error}")]
    internal static partial void LogStopFailed(ILogger logger, string server, string error);

    [LoggerMessage(Level = LogLevel.Information, Message = "{Server}: learned version {Version} (protocol {Protocol})")]
    internal static partial void LogVersion(ILogger logger, string server, string version, int protocol);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Server}: version cache {Path}: {Error}")]
    internal static partial void LogVersionCache(ILogger logger, string server, string path, string error);
}
