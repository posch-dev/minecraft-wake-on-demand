namespace McWod.Worlds.Admin;

/// <summary>
/// Keeps what each world has of its own in the server list look, such as MOTD and icons. It is stored in gameplay.json, and no value means the standard.
/// </summary>
/// <remarks>
/// The values are saved in gameplay.json as look:world/id.
/// </remarks>
/// <param name="store">The saved state in gameplay.json.</param>
public sealed class WorldLook(PendingGameplay store)
{
    /// <summary>
    /// Gets the form ids a world can have its own value for. MOTDs are chat JSON, and icon-asleep and icon-waking are paths of png files.
    /// </summary>
    public static readonly string[] Ids = ["icon-source", "icon-asleep", "icon-waking", "motd-online", "motd-asleep", "motd-waking"];
    private const string Prefix = "look:";

    private static readonly string[] PictureIds = ["icon", "icon-asleep", "icon-waking"];

    /// <summary>
    /// Gets what is saved for this world alone, or null when nothing is saved and the default counts.
    /// </summary>
    /// <param name="world">The directory name of the world.</param>
    /// <param name="id">The look id, which is one of <see cref="Ids"/>.</param>
    /// <returns>
    /// The saved value, or null when the standard counts.
    /// </returns>
    public string? Own(string world, string id) => store.All.GetValueOrDefault(Key(world, id));

    /// <summary>
    /// Sets the own value of a world for a look id, and drops it when the value is null.
    /// </summary>
    /// <param name="world">The directory name of the world.</param>
    /// <param name="id">The look id, which is one of <see cref="Ids"/>.</param>
    /// <param name="value">The value to save, or null to go back to the standard.</param>
    public void Set(string world, string id, string? value) => store.Set(Key(world, id), value);

    /// <summary>
    /// Deletes the picture files of a world when the world goes. Files set by hand in config.yml stay.
    /// </summary>
    /// <param name="world">The directory name of the world.</param>
    public void DeleteFiles(string world)
    {
        foreach (var id in PictureIds)
        {
            if (Own(world, id) is { } file && Path.GetFileName(file).StartsWith("look-icon-", StringComparison.Ordinal))
            {
                try
                {
                    File.Delete(file);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                }
            }
        }
    }

    /// <summary>
    /// Tells whether a world has look values of its own.
    /// </summary>
    /// <param name="world">The directory name of the world.</param>
    /// <returns>
    /// True when the world has look values of its own; otherwise, false.
    /// </returns>
    public bool Has(string world) => store.All.Keys.Any(k => k.StartsWith($"{Prefix}{world}/", StringComparison.Ordinal));

    private static string Key(string world, string id) => $"{Prefix}{world}/{id}";
}
