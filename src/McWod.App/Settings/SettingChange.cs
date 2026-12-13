using McWod.Core.History;

namespace McWod.App.Settings;

/// <summary>
/// One saved setting change for the history; secrets are stored without values.
/// </summary>
public sealed class SettingChange
{
    private string _source = string.Empty;

    /// <summary>
    /// Gets or sets the moment the setting was saved.
    /// </summary>
    public DateTimeOffset Time { get; set; }

    /// <summary>
    /// Gets or sets the settings area, one of server, mcwod, look, backups or webhooks.
    /// </summary>
    public string Area { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the world the setting was saved for. Null means the whole server or that there is only one world.
    /// </summary>
    public string? World { get; set; }

    /// <summary>
    /// Gets or sets the form field id, or the yaml path for webhooks.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the name as the page shows it.
    /// </summary>
    public string Label { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the value before the change. Null means it is a secret or did not exist.
    /// </summary>
    public string? Old { get; set; }

    /// <summary>
    /// Gets or sets the value after the change. Null means it is a secret or was removed.
    /// </summary>
    public string? New { get; set; }

    /// <summary>
    /// Gets or sets where the change was made, cli or web; older entries say tui for cli.
    /// </summary>
    public string Source { get => _source; set => _source = EventOrigin.Normalize(value); }

    /// <summary>
    /// Gets or sets a value indicating whether the setting is a secret, which is only shown as "changed" and can never be reverted.
    /// </summary>
    public bool Secret { get; set; }

    /// <summary>
    /// Gets a value indicating whether the old value can be put back through the form of its area; webhooks have no form fields.
    /// </summary>
    public bool Revertable => !Secret && Old is not null && Area != SettingsHistory.Webhooks;
}
