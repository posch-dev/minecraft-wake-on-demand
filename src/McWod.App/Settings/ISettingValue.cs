namespace McWod.App.Settings;

/// <summary>
/// One editable setting as the save model sees it, whatever its value type.
/// </summary>
public interface ISettingValue
{
    /// <summary>
    /// Gets the name shown in lists and in the save question.
    /// </summary>
    string Label { get; }

    /// <summary>
    /// Gets a value indicating whether the value differs from the saved value.
    /// </summary>
    bool Changed { get; }

    /// <summary>
    /// Gets a value indicating whether the setting is enabled; false means it is locked by a dependency.
    /// </summary>
    bool Enabled { get; }

    /// <summary>
    /// Gets the reason the setting is locked. Null means it is enabled or no reason was given.
    /// </summary>
    string? Reason { get; }

    /// <summary>
    /// Gets the text for the risk mark when the current value is dangerous. Null means the value is safe.
    /// </summary>
    string? Warning { get; }

    /// <summary>
    /// Gets a value indicating whether a dangerous value needs the world name typed before it is saved. The default is no.
    /// </summary>
    bool ConfirmByTyping => false;

    /// <summary>
    /// Gets a value indicating whether a dangerous change here wants a backup first, which the confirm dialog then says. The default is no.
    /// </summary>
    bool BackupAdvised => false;

    /// <summary>
    /// Gets the short hint shown next to the value, for example what it needs. Null means there is no hint.
    /// </summary>
    string? Note { get; }

    /// <summary>
    /// Gets or sets a value indicating whether a change takes effect only after a restart.
    /// </summary>
    bool NeedsRestart { get; set; }

    /// <summary>
    /// Gets a value indicating whether the setting is changed and only takes effect after a server restart.
    /// </summary>
    bool RestartPending { get; }

    /// <summary>
    /// Gets the lock reason caused by the server state, for example a running backup. Null means the setting is free.
    /// </summary>
    Func<string?>? LockWhen { get; }

    /// <summary>
    /// Gets or sets the lock reason set by the form the setting sits in, either a fixed lock or a switch that is off. Null means the setting is free.
    /// </summary>
    Func<string?>? Gate { get; set; }

    /// <summary>
    /// Formats the change as "label: old -> new" for the save question.
    /// </summary>
    /// <returns>
    /// The formatted line.
    /// </returns>
    string Describe();

    /// <summary>
    /// Resets the value to the saved value.
    /// </summary>
    void Discard();
}
