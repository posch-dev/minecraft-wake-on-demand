using McWod.App.Control;
using McWod.Notify.History;
using McWod.Worlds.Admin;

namespace McWod.App.Dashboard;

/// <summary>
/// Holds everything the dashboard shows, as last read from the running McWOD.
/// </summary>
public sealed record DashboardSnapshot
{
    /// <summary>
    /// Gets a value indicating whether the last status call worked.
    /// </summary>
    public bool Connected { get; init; }

    /// <summary>
    /// Gets the reason the last call failed, set when Connected is false.
    /// </summary>
    public string? Error { get; init; }

    /// <summary>
    /// Gets the server state, players and failures.
    /// </summary>
    public StatusReply? Status { get; init; }

    /// <summary>
    /// Gets the play sessions and windows.
    /// </summary>
    public HistorySummary? History { get; init; }

    /// <summary>
    /// Gets the McWOD events, oldest first.
    /// </summary>
    public IReadOnlyList<LogEntry> Events { get; init; } = [];

    /// <summary>
    /// Gets the last load reading. Null means the server is asleep or nothing was read yet.
    /// </summary>
    public ServerStats? Stats { get; init; }

    /// <summary>
    /// Gets the last known tps readings, oldest first.
    /// </summary>
    public IReadOnlyList<double> TpsHistory { get; init; } = [];

    /// <summary>
    /// Gets the last known mspt readings, oldest first.
    /// </summary>
    public IReadOnlyList<double> MsptHistory { get; init; } = [];

    /// <summary>
    /// Gets the last known server.properties and environment values, kept while the server is asleep.
    /// </summary>
    public IReadOnlyDictionary<string, string>? Props { get; init; }
}
