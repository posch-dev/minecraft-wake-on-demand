using McWod.Worlds.Admin;

namespace McWod.App.Worlds;

/// <summary>
/// Provides world and backup facts for the web, so that it does not reach into McWod.Worlds.
/// </summary>
public static class WorldFacts
{
    /// <summary>
    /// Returns every backup that can be restored, both world backups and automatic ones.
    /// </summary>
    /// <param name="worldBackups">The backups of the worlds.</param>
    /// <param name="autoBackups">The automatic backups.</param>
    /// <returns>
    /// The restore choices built from both backup lists.
    /// </returns>
    public static IReadOnlyList<RestoreChoice> RestoreChoices(IEnumerable<BackupInfo> worldBackups, IEnumerable<BackupInfo> autoBackups) =>
        RestoreList.Choices(worldBackups, autoBackups);

    /// <summary>
    /// Returns the Minecraft version of the server as text.
    /// </summary>
    /// <param name="props">The server properties.</param>
    /// <param name="running">The version the server reports, or null when unknown.</param>
    /// <returns>
    /// The version as display text.
    /// </returns>
    public static string VersionText(IReadOnlyDictionary<string, string> props, string? running) => ServerProps.VersionText(props, running);
}
