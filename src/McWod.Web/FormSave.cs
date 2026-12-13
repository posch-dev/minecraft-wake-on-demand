namespace McWod.Web;

/// <summary>
/// POST body of a settings form: the edits, for check and save.
/// </summary>
internal sealed class FormSave
{
    /// <summary>
    /// Gets or sets the field id to value as text.
    /// </summary>
    public Dictionary<string, string> Values { get; set; } = [];

    /// <summary>
    /// Gets or sets the field id to the value the edit started from, used for name lists.
    /// </summary>
    public Dictionary<string, string> Loaded { get; set; } = [];

    /// <summary>
    /// Gets or sets the world the edits are for, server form only; null means the selected one.
    /// </summary>
    public string? World { get; set; }

    /// <summary>
    /// Gets or sets the field ids that go back to the default, server form only.
    /// </summary>
    public string[] Reset { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether the plugins and mods that would break were shown and accepted, save only.
    /// </summary>
    public bool AcceptAddons { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the server restarts afterwards, save only.
    /// </summary>
    public bool Restart { get; set; }
}
