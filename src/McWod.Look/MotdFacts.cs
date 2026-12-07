using McWod.Core;
using McWod.Notify.History;

namespace McWod.Look;

/// <summary>
/// Holds everything the variables read, as it is at one ping.
/// </summary>
public sealed record MotdFacts
{
    /// <summary>
    /// Gets the current local time the values are computed against.
    /// </summary>
    public DateTimeOffset Now { get; init; }

    /// <summary>
    /// Gets the current server state (online, asleep, waking, ...).
    /// </summary>
    public ServerState State { get; init; }

    /// <summary>
    /// Gets the version name the server reported, or null when it was never seen.
    /// </summary>
    public string? Version { get; init; }

    /// <summary>
    /// Gets how long the server has been online (while asleep, the length of the last run), or null when unknown.
    /// </summary>
    public TimeSpan? Uptime { get; init; }

    /// <summary>
    /// Gets the values last read from the server PC, kept while it sleeps.
    /// </summary>
    public MotdMemory Memory { get; init; } = new();

    /// <summary>
    /// Gets the selected world, or null when the properties were never read.
    /// </summary>
    public string? World { get; init; }

    /// <summary>
    /// Gets the last known values of the selected world.
    /// </summary>
    public MotdWorld WorldValues { get; init; } = new();

    /// <summary>
    /// Gets the pvp value saved while asleep for the next start, or null when there is none.
    /// </summary>
    public string? SavedPvp { get; init; }

    /// <summary>
    /// Gets the names of the players online now.
    /// </summary>
    public IReadOnlyCollection<string> Players { get; init; } = [];

    /// <summary>
    /// Gets the player slot count from the config, used until the server reports the real one.
    /// </summary>
    public int MaxPlayers { get; init; }

    /// <summary>
    /// Gets the history figures: last player, play time totals, wakes and boot time.
    /// </summary>
    public MotdHistory Past { get; init; } = new();

    /// <summary>
    /// Gets the name of who started the newest wake, or null or empty when nobody is known.
    /// </summary>
    public string? WokenBy { get; init; }

    /// <summary>
    /// Gets the start of the next forced-on window, or null when none is planned.
    /// </summary>
    public DateTimeOffset? NextStart { get; init; }

    /// <summary>
    /// Gets the start of the next forced-off window, or null when none is planned.
    /// </summary>
    public DateTimeOffset? NextStop { get; init; }

    /// <summary>
    /// Gets the end (HH:mm) of the forced-off window or the wake suspension, or null when there is neither.
    /// </summary>
    public string? Until { get; init; }
}
