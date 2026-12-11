using McWod.Worlds.Modrinth;

namespace McWod.Worlds.Admin;

/// <summary>
/// Builds the short note a datapack row shows besides its switch.
/// </summary>
public static class DatapackNote
{
    /// <summary>
    /// Joins the notes for a pack that waits for a restart, is new, came from modrinth in some version, or has a newer version, into one line.
    /// </summary>
    /// <param name="p">The datapack to describe.</param>
    /// <param name="updates">The update check of the world, which may be empty.</param>
    /// <returns>
    /// A comma-separated note, or an empty string when there is nothing to say.
    /// </returns>
    public static string Describe(DatapackInfo p, IEnumerable<DatapackUpdate> updates)
    {
        var parts = new List<string>();
        if (p.Pending)
        {
            parts.Add("set at the next start");
        }
        else if (p.New)
        {
            parts.Add("active after the next start");
        }

        if (p.ModrinthVersion is not null)
        {
            parts.Add($"modrinth {p.ModrinthVersion}");
        }

        if (updates.FirstOrDefault(u => u.Name == p.Name && u.Available) is { } update)
        {
            parts.Add($"update {update.Latest} available");
        }

        return string.Join(", ", parts);
    }
}
