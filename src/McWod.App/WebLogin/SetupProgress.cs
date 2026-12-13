using McWod.Core.Config;

namespace McWod.App.WebLogin;

/// <summary>
/// Holds where the web setup is, kept server-side so a reload or a second device continues there. It never holds passwords.
/// </summary>
public sealed class SetupProgress
{
    /// <summary>
    /// Gets or sets the current setup step, counted from 0.
    /// </summary>
    public int Step { get; set; }

    /// <summary>
    /// Gets or sets the "ip user" the SSH step already set up. Null means not yet.
    /// </summary>
    public string? SignedIn { get; set; }

    /// <summary>
    /// Gets or sets the answers given so far.
    /// </summary>
    public ConfigDraft Draft { get; set; } = new();
}
