namespace McWod.Worlds.Admin;

/// <summary>
/// Says where a gameplay setting lives, in server.properties or as a gamerule, which depends on the server version.
/// </summary>
/// <param name="IsRule">True when the setting is a gamerule set over rcon; otherwise, it is a server.properties key.</param>
/// <param name="Name">The exact property or gamerule name for this version.</param>
public readonly record struct GameplayTarget(bool IsRule, string Name);
