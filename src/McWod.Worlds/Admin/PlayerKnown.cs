using McWod.Players;

namespace McWod.Worlds.Admin;

/// <summary>
/// Holds the last read facts about a player name: UUID, colour and ban reason. They are kept in gameplay.json as one value per player.
/// </summary>
/// <remarks>
/// Saved in gameplay.json as player:name = uuid|colour|reason. A reason cannot contain a | sign.
/// </remarks>
/// <param name="Uuid">The UUID of the player, or null when the player was never seen.</param>
/// <param name="Custom">The colour set with /waypoint, or null for the default colour.</param>
/// <param name="Reason">The ban reason, or null when there is none.</param>
internal sealed record PlayerKnown(string? Uuid, string? Custom, string? Reason)
{
    /// <summary>
    /// Gets the colour in the locator bar, which is the one that was set, or else the one derived from the UUID.
    /// </summary>
    public string? Color => Custom ?? LocatorColor.FromUuid(Uuid);

    /// <summary>
    /// Reads the saved text of a player, and returns empty facts when it is broken.
    /// </summary>
    /// <param name="text">The saved text of the player, as uuid|colour|reason.</param>
    /// <returns>
    /// The facts read from the text, or empty facts when it is broken.
    /// </returns>
    public static PlayerKnown Parse(string text)
    {
        var p = text.Split('|', 3);
        return new(Part(p, 0), Part(p, 1), Part(p, 2));
    }

    /// <summary>
    /// Turns the facts into the text kept in gameplay.json.
    /// </summary>
    /// <returns>
    /// The text uuid|colour|reason.
    /// </returns>
    public string Pack() => $"{Uuid}|{Custom}|{Reason}";

    private static string? Part(string[] p, int i) => p.Length > i && p[i].Length > 0 ? p[i] : null;
}
