namespace McWod.App.Control;

/// <summary>
/// Represents the reply to uninstall-plan, uninstall and uninstall-status.
/// </summary>
public sealed class UninstallReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the current phase: idle, server, device, manual or failed.
    /// </summary>
    public string Phase { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether the server PC is clean, so that only this device is left.
    /// </summary>
    public bool ServerDone { get; set; }

    /// <summary>
    /// Gets or sets what happened so far, oldest first.
    /// </summary>
    public string[] Steps { get; set; } = [];

    /// <summary>
    /// Gets or sets the map from world name to the backup that stays on the server PC.
    /// </summary>
    public Dictionary<string, string> Backups { get; set; } = [];

    /// <summary>
    /// Gets or sets why the uninstall failed.
    /// </summary>
    public string? Reason { get; set; }

    /// <summary>
    /// Gets or sets what the user does by hand at the end. Null means nothing.
    /// </summary>
    public string? Manual { get; set; }

    /// <summary>
    /// Gets or sets the word the user has to type to confirm. It is only set in a plan reply.
    /// </summary>
    public string? Word { get; set; }

    /// <summary>
    /// Gets or sets the plan for the server PC as lines like "delete world survival", "keep backup survival /path" or "stay folder /path". It is only set in a plan reply.
    /// </summary>
    public string[]? ServerPlan { get; set; }

    /// <summary>
    /// Gets or sets the plan for this device in the same line format. It is only set in a plan reply.
    /// </summary>
    public string[]? DevicePlan { get; set; }
}
