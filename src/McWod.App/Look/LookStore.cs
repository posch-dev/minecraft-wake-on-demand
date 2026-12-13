using McWod.Worlds.Admin;

namespace McWod.App.Look;

/// <summary>
/// Gives the web the per-world look (pictures, MOTDs) without reaching into McWod.Worlds.
/// </summary>
/// <param name="inner">The world look store behind this one.</param>
public sealed class LookStore(WorldLook inner)
{
    /// <summary>
    /// Gets the world look store behind this one, for App code.
    /// </summary>
    internal WorldLook Inner => inner;

    /// <summary>
    /// Creates a store that keeps nothing on disk.
    /// </summary>
    /// <returns>
    /// An empty store.
    /// </returns>
    public static LookStore InMemory() => new(new WorldLook(new PendingGameplay(null)));

    /// <summary>
    /// Returns the value a world has of its own for a look id, or null when it has none.
    /// </summary>
    /// <param name="world">The world name.</param>
    /// <param name="id">The look id.</param>
    /// <returns>
    /// The value of the world, or null when it has none.
    /// </returns>
    public string? Own(string world, string id) => inner.Own(world, id);

    /// <summary>
    /// Sets or clears a look value of a world.
    /// </summary>
    /// <param name="world">The world name.</param>
    /// <param name="id">The look id.</param>
    /// <param name="value">The new value, or null to remove it.</param>
    public void Set(string world, string id, string? value) => inner.Set(world, id, value);
}
