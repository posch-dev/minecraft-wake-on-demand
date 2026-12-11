namespace McWod.Worlds.Admin;

/// <summary>
/// Holds one read of the server, which is what a change of a world's settings has to know.
/// </summary>
/// <param name="Props">The server.properties values merged with the environment values.</param>
/// <param name="Version">The server version, or null when it is unknown.</param>
/// <param name="Current">The name of the selected world.</param>
/// <param name="Worlds">The names of every world, or null when an old wrapper does not tell.</param>
public sealed record WorldContext(Dictionary<string, string> Props, Version? Version, string Current, string[]? Worlds);
