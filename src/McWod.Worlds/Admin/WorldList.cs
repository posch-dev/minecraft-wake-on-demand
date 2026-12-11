using System.Globalization;
using McWod.Core;

namespace McWod.Worlds.Admin;

/// <summary>
/// Holds the worlds and backups that the wrapper listed.
/// </summary>
/// <param name="Worlds">The directory names of the worlds.</param>
/// <param name="Backups">The backup files, oldest first.</param>
public sealed record WorldList(IReadOnlyList<WorldInfo> Worlds, IReadOnlyList<BackupInfo> Backups)
{
    /// <summary>
    /// Gets a value indicating whether there is a world. This includes one with a name the wrapper takes no commands for, which is not in <see cref="Worlds"/>.
    /// </summary>
    internal bool HasWorld { get; private init; }

    /// <summary>
    /// Reads the output of the wrapper's worlds call into world folders and backups.
    /// </summary>
    /// <param name="text">The output of the wrapper call.</param>
    /// <returns>
    /// The list with the worlds and the backups.
    /// </returns>
    internal static WorldList Parse(string text)
    {
        var worlds = new List<WorldInfo>();
        var backups = new List<BackupInfo>();
        foreach (var p in text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Split(' ')))
        {
            if (p.Length < 4 || !long.TryParse(p[2], CultureInfo.InvariantCulture, out var kb) || !long.TryParse(p[3], CultureInfo.InvariantCulture, out var t))
            {
                continue;
            }

            if (p[0] == "world" && (p.Length == 4 || p[4] == "*") && WorldName.IsValid(p[1]))
            {
                worlds.Add(new WorldInfo { Name = p[1], SizeBytes = kb * 1024, Modified = DateTimeOffset.FromUnixTimeSeconds(t), Selected = p.Length > 4 && p[4] == "*", IsNew = p.Length > 5 && p[5] == "new" });
            }
            else if (p[0] == "backup" && BackupInfo.FromListing(p[1], kb, t) is { } b)
            {
                backups.Add(b);
            }
        }

        return new WorldList(worlds, [.. backups.OrderBy(b => b.Created)]) { HasWorld = text.Split('\n').Any(l => l.StartsWith("world ", StringComparison.Ordinal)) };
    }
}
