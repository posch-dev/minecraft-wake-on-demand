namespace McWod.Worlds.Admin;

/// <summary>
/// Keeps what each world has of its own in gameplay.json, together with the gamerule values the world had when it last ran. Without an own value the game's default counts.
/// </summary>
/// <remarks>
/// Keys: own:world/key holds the own value and seen:world/key the gamerule as the world had it last.
/// </remarks>
/// <param name="store">The store backed by gameplay.json.</param>
public sealed class WorldValues(PendingGameplay store)
{
    /// <summary>
    /// Gets the key of the world's Minecraft version, which is kept like the settings.
    /// </summary>
    public const string Version = "version";

    /// <summary>
    /// Gets the key of the world's server type.
    /// </summary>
    public const string Type = "type";

    /// <summary>
    /// Gets what is saved for this world alone, or null when nothing is saved and the game's default counts.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="key">The name of the setting.</param>
    /// <returns>
    /// The saved value, or null when the game's default counts.
    /// </returns>
    public string? Own(string world, string key) => Get(OwnKey(world, key));

    /// <summary>
    /// Returns the gamerule value the world had when it last ran, or null when it was never seen.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="key">The name of the gamerule.</param>
    /// <returns>
    /// The last seen value, or null when the gamerule was never seen.
    /// </returns>
    public string? Seen(string world, string key) => Get(SeenKey(world, key));

    /// <summary>
    /// Returns the value that counts for a world, which is its own value or else the game's default.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="key">The name of the setting.</param>
    /// <returns>
    /// The own value of the world, otherwise the game's default.
    /// </returns>
    public string Effective(string world, string key) => Own(world, key) ?? Gameplay.Default(key);

    /// <summary>
    /// Tells whether a gamerule differs from what the world had last, so that it has to be set.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="key">The name of the gamerule.</param>
    /// <returns>
    /// True when the gamerule waits for the world to run; otherwise, false, which also holds for a never-seen world without an own value.
    /// </returns>
    public bool Waits(string world, string key) => Seen(world, key) is { } seen ? seen != Effective(world, key) : Own(world, key) is not null;

    /// <summary>
    /// Sets the own value of a world for a setting, and drops it when the value is null.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="key">The name of the setting.</param>
    /// <param name="value">The new own value, or null to fall back to the default.</param>
    public void SetOwn(string world, string key, string? value) => store.Set(OwnKey(world, key), value);

    /// <summary>
    /// Notes a gamerule as the running world has it now.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="key">The name of the gamerule.</param>
    /// <param name="value">The value the running world has for the gamerule.</param>
    public void See(string world, string key, string value) => store.Set(SeenKey(world, key), value);

    /// <summary>
    /// Tells whether a world was seen before, which is the case when it has a marker or any value of its own.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <returns>
    /// True when the world was seen before; otherwise, false, which means McWOD meets it for the first time.
    /// </returns>
    public bool Known(string world) => store.All.ContainsKey(Mark(world)) || store.All.Keys.Any(k => k.StartsWith(OwnKey(world, string.Empty), StringComparison.Ordinal) || k.StartsWith(SeenKey(world, string.Empty), StringComparison.Ordinal));

    /// <summary>
    /// Lets a world that was there before McWOD take what server.properties and .env have now as its own, so that a switch does not fall back to the game's defaults.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="props">The server.properties values merged with the environment values.</param>
    /// <param name="keys">The names of the settings that exist in this server version.</param>
    public void Meet(string world, IReadOnlyDictionary<string, string> props, IEnumerable<string> keys)
    {
        foreach (var key in keys.Where(k => props.ContainsKey(k) && props[k] != Gameplay.Default(k)))
        {
            SetOwn(world, key, props[key]);
        }

        TakeBuild(world, props);
        store.Set(Mark(world), "1");
    }

    /// <summary>
    /// Takes the version and type of the world that runs. Whether set by hand or by McWOD, they stay with the world.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="props">The server.properties values merged with the environment values, of which only the compose values count.</param>
    public void TakeBuild(string world, IReadOnlyDictionary<string, string> props)
    {
        foreach (var (key, env) in new[] { (Version, "env.VERSION"), (Type, "env.TYPE") })
        {
            if (props.TryGetValue(env, out var value) && Own(world, key) != value)
            {
                SetOwn(world, key, value);
            }
        }
    }

    /// <summary>
    /// Takes a property as server.properties has it. A property changed by hand belongs to the selected world.
    /// </summary>
    /// <param name="w">The context that was read from the server.</param>
    /// <param name="key">The name of the property.</param>
    /// <param name="value">The value of the property in the file.</param>
    public void TakeProperty(WorldContext w, string key, string value)
    {
        if (Effective(w.Current, key) != value)
        {
            SetOwn(w.Current, key, value == Gameplay.Default(key) ? null : value);
        }
    }

    /// <summary>
    /// Takes a gamerule as the running world has it, and returns its value. A rule set in the game or there before McWOD stays with the world.
    /// </summary>
    /// <param name="world">The name of the running world.</param>
    /// <param name="key">The name of the gamerule.</param>
    /// <param name="live">The value the running world has for the gamerule.</param>
    /// <returns>
    /// The value the gamerule should have in the world.
    /// </returns>
    public string TakeRule(string world, string key, string live)
    {
        var (seen, own) = (Seen(world, key), Own(world, key));
        var theirs = seen is null ? own is null && live != Gameplay.Default(key) : live != seen && (own is null || own == seen);
        if (theirs)
        {
            SetOwn(world, key, live == Gameplay.Default(key) ? null : live);
        }

        return Effective(world, key);
    }

    /// <summary>
    /// Starts the records of a world that was just made. Nothing is left of an old world with the same name, and it gets its own hardcore value.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="hardcore">The hardcore value, either "true" or "false".</param>
    /// <param name="props">The server.properties values merged with the environment values, whose version and type go with the world.</param>
    public void Begin(string world, string hardcore, IReadOnlyDictionary<string, string> props)
    {
        store.RemoveWorld(world);
        store.Set(Mark(world), "1");
        TakeBuild(world, props);
        if (hardcore == "true")
        {
            SetOwn(world, Gameplay.Hardcore, hardcore);
        }
    }

    /// <summary>
    /// Converts old values. An older gameplay.json had master values, and now every world keeps the one that counted for it.
    /// </summary>
    /// <param name="worlds">The directory names of every world.</param>
    public void DropMaster(IEnumerable<string> worlds)
    {
        const string Old = "master:";
        foreach (var (full, value) in store.All.Where(kv => kv.Key.StartsWith(Old, StringComparison.Ordinal)).ToList())
        {
            foreach (var world in worlds.Where(w => Own(w, full[Old.Length..]) is null))
            {
                SetOwn(world, full[Old.Length..], value);
            }

            store.Set(full, null);
        }
    }

    private static string Mark(string world) => $"known:{world}/1";

    private static string OwnKey(string world, string key) => $"own:{world}/{key}";

    private static string SeenKey(string world, string key) => $"seen:{world}/{key}";

    private string? Get(string key) => store.All.GetValueOrDefault(key);
}
