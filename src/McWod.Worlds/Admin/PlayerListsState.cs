namespace McWod.Worlds.Admin;

/// <summary>
/// Holds whitelist, ops and bans of the server with the changes that still wait and the ban reasons.
/// </summary>
/// <param name="Names">The names on each list, by list name.</param>
/// <param name="Waiting">The changes that the server's file does not have yet, by list name, each written as +name or -name.</param>
/// <param name="Reasons">The ban reasons, by banned player name.</param>
public sealed record PlayerListsState(Dictionary<string, string[]> Names, Dictionary<string, string[]> Waiting, Dictionary<string, string> Reasons);
