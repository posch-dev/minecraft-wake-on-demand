using McWod.Core;
using McWod.Minecraft.Server;
using McWod.Worlds.Modrinth;

namespace McWod.Worlds.Admin;

/// <summary>
/// Tells what modrinth is asked for: the client, and the game version and server type of a world.
/// </summary>
internal sealed class ModrinthTarget
{
    private readonly ModrinthClient? _client;
    private readonly GameplayAdmin _gameplay;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModrinthTarget"/> class. It needs the shared wrapper access and the modrinth client, which is null when modrinth is not set up.
    /// </summary>
    /// <param name="shell">The shared access to the wrapper.</param>
    /// <param name="client">The Modrinth client, or null when every command should fail.</param>
    /// <param name="gameplay">The gameplay admin that knows the version and type of each world.</param>
    internal ModrinthTarget(AdminShell shell, ModrinthClient? client, GameplayAdmin gameplay)
    {
        Shell = shell;
        _client = client;
        _gameplay = gameplay;
    }

    /// <summary>
    /// Gets the shared wrapper access that tells the world's version and type.
    /// </summary>
    internal AdminShell Shell { get; }

    /// <summary>
    /// Returns the modrinth client, and throws when modrinth is not set up for this server.
    /// </summary>
    /// <returns>
    /// The Modrinth client.
    /// </returns>
    /// <exception cref="BackendException">Thrown when Modrinth is not set up for this server.</exception>
    internal ModrinthClient Client() => _client ?? throw new BackendException("modrinth is not set up");

    /// <summary>
    /// Returns the name modrinth uses for the server version.
    /// </summary>
    /// <param name="version">The server version name, or null to read it from the VERSION environment variable.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the game version text.
    /// </returns>
    internal async Task<string> GameVersionAsync(string? version, CancellationToken ct) => ModrinthNaming.GameVersion(await Shell.VersionAsync(version, ct).ConfigureAwait(false));

    /// <summary>
    /// Returns the game version and server type of a world as set for it. This works with the compose backend only, otherwise the running version and PAPER are returned.
    /// </summary>
    /// <param name="world">The directory name of the world.</param>
    /// <param name="version">The server version name, or null to read it from the VERSION environment variable.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the Modrinth game version and the server type.
    /// </returns>
    internal async Task<(string Gv, string Type)> BuildAsync(string world, string? version, CancellationToken ct)
    {
        var builds = await _gameplay.BuildsAsync(version, ct).ConfigureAwait(false);
        var has = builds.TryGetValue(world, out var b);
        return has && GameVersions.ParseVersion(b.Version) is { } v ? (ModrinthNaming.GameVersion(v), b.Type) : (await GameVersionAsync(version, ct).ConfigureAwait(false), has ? b.Type : "PAPER");
    }
}
