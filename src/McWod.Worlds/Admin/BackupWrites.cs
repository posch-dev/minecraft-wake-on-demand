namespace McWod.Worlds.Admin;

/// <summary>
/// Orders several backup-set writes so that the wrapper never sees an invalid state in between.
/// </summary>
public static class BackupWrites
{
    /// <summary>
    /// Puts writes that set a value to zero last, so that keep-days and keep-count are never both zero half-way, which the wrapper refuses.
    /// </summary>
    /// <param name="writes">The key and value pairs, in any order.</param>
    /// <returns>
    /// The same pairs in a stable order, with the zero values at the end.
    /// </returns>
    public static IEnumerable<(string Key, string Value)> Ordered(IEnumerable<(string Key, string Value)> writes) =>
        writes.OrderBy(w => w.Value == "0");
}
