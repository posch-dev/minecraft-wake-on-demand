namespace McWod.Web;

/// <summary>
/// Represents the POST body of New world.
/// </summary>
/// <param name="Name">The world directory name.</param>
/// <param name="Seed">The world seed, or empty for a random one.</param>
/// <param name="Type">The level type, one of NewWorld.LevelTypes.</param>
/// <param name="Structures">True when structures are generated (generate-structures); otherwise, false.</param>
/// <param name="Hardcore">True when the world is hardcore, which cannot be changed later; otherwise, false.</param>
/// <param name="Item">The world's symbol, or null for a random free one.</param>
/// <param name="Settings">The world settings (Gameplay.WorldKeys, not hardcore) mapped to their values, or null for the game's defaults.</param>
/// <param name="Version">The Minecraft version, or null for the server's.</param>
/// <param name="ServerType">The server type (VANILLA, PAPER, FABRIC or FORGE), or null for the server's.</param>
internal sealed record NewWorldRequest(string Name, string Seed, string Type, bool Structures, bool Hardcore, string? Item = null, Dictionary<string, string>? Settings = null, string? Version = null, string? ServerType = null);
