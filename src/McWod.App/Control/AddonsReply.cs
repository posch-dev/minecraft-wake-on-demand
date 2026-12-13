using McWod.Worlds.Admin;

namespace McWod.App.Control;

/// <summary>
/// Represents the reply to addons and addon-breaking with the plugin or mod jars.
/// </summary>
public sealed class AddonsReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the addon jars installed on the server.
    /// </summary>
    public AddonInfo[] Addons { get; set; } = [];
}
