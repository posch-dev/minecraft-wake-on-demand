namespace McWod.App.Settings;

/// <summary>
/// Holds all settings of one tab and tracks what changed until the user saves or discards.
/// </summary>
public sealed class SettingsModel
{
    private readonly List<ISettingValue> items = [];

    /// <summary>
    /// Gets every setting of the tab.
    /// </summary>
    public IReadOnlyList<ISettingValue> Items => items;

    /// <summary>
    /// Gets a value indicating whether a changed setting needs a server restart to take effect.
    /// </summary>
    public bool NeedsRestart => items.Any(i => i.RestartPending);

    /// <summary>
    /// Gets one line per change, for the save question.
    /// </summary>
    public IReadOnlyList<string> Changes => [.. items.Where(i => i.Changed).Select(i => i.Describe())];

    /// <summary>
    /// Gets the risk texts of changed settings that are dangerous now.
    /// </summary>
    public IReadOnlyList<string> Warnings => [.. items.Where(i => i.Changed && i.Warning is not null).Select(i => $"{i.Label}: {i.Warning}")];

    /// <summary>
    /// Gets or sets the world name to type before a risk marked with <see cref="ISettingValue.ConfirmByTyping"/> is saved.
    /// </summary>
    public string? ConfirmWord { get; set; }

    /// <summary>
    /// Gets a value indicating whether a dangerous change wants the world name typed.
    /// </summary>
    public bool RiskNeedsTyping => ConfirmWord is not null && items.Any(i => i.Changed && i.Warning is not null && i.ConfirmByTyping);

    /// <summary>
    /// Gets a value indicating whether a dangerous change among the changes wants a backup first, see <see cref="ISettingValue.BackupAdvised"/>.
    /// </summary>
    public bool RiskNeedsBackup => items.Any(i => i.Changed && i.Warning is not null && i.BackupAdvised);

    /// <summary>
    /// Adds a setting to the tab.
    /// </summary>
    /// <typeparam name="T">The setting type.</typeparam>
    /// <param name="setting">The setting to add.</param>
    /// <returns>
    /// The same setting.
    /// </returns>
    public T Add<T>(T setting)
        where T : ISettingValue
    {
        // a setting may have two rows (version: list or text)
        if (items.Contains(setting))
        {
            return setting;
        }

        items.Add(setting);
        return setting;
    }
}
