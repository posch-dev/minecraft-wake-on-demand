namespace McWod.Worlds.Admin;

/// <summary>
/// Turns saved world values into the form callers see, limited to what the game version has.
/// </summary>
internal static class GameplayView
{
    /// <summary>
    /// Builds the gameplay settings of one world from what was last seen or saved.
    /// </summary>
    /// <param name="values">The saved, own and seen values of the worlds.</param>
    /// <param name="w">The loaded state of the world.</param>
    /// <param name="world">The directory name of the world.</param>
    /// <returns>
    /// The values by key, where "unavailable" means the version lacks the key and unknown keys are left out, and the gamerules that wait for the world to run.
    /// </returns>
    internal static (Dictionary<string, string> Values, string[] Pending) Of(WorldValues values, WorldContext w, string world)
    {
        var shown = new Dictionary<string, string>(StringComparer.Ordinal);
        var waiting = new List<string>();
        foreach (var key in Gameplay.Keys)
        {
            var saved = Gameplay.SavedKey(key, w.Version);
            if (Gameplay.Resolve(key, w.Version) is not { } t)
            {
                shown[key] = "unavailable";
            }
            else if (!t.IsRule)
            {
                shown[key] = values.Effective(world, key);
            }
            else if (values.Seen(world, saved) is not null || values.Own(world, saved) is not null)
            {
                shown[key] = Gameplay.FromServer(key, values.Effective(world, saved), w.Version!);
                if (values.Waits(world, saved))
                {
                    waiting.Add(key);
                }
            }
        }

        return (shown, [.. waiting]);
    }

    /// <summary>
    /// Returns the world keys that have a value, with gamerules in the form callers use.
    /// </summary>
    /// <param name="w">The loaded state of the world.</param>
    /// <param name="get">The function that returns the value of a saved key, or null when there is none.</param>
    /// <returns>
    /// The values by key.
    /// </returns>
    internal static Dictionary<string, string> Shown(WorldContext w, Func<string, string?> get)
    {
        var shown = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var key in Gameplay.WorldKeys)
        {
            var saved = Gameplay.SavedKey(key, w.Version);
            if (Gameplay.Resolve(key, w.Version) is { } t && get(saved) is { } value)
            {
                shown[key] = t.IsRule ? Gameplay.FromServer(key, value, w.Version!) : value;
            }
        }

        return shown;
    }
}
