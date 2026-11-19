namespace McWod.Core.Config;

/// <summary>
/// Settings of where the update command looks for new releases and whether it installs them automatically.
/// </summary>
public sealed class UpdateConfig
{
    /// <summary>
    /// Gets or sets a value indicating whether a new release is installed automatically once it is old enough and nobody is playing. A missing value counts as on.
    /// </summary>
    public bool Auto { get; set; } = true;

    /// <summary>
    /// Gets or sets gitHub repo owner/name with the release assets.
    /// </summary>
    public string Repo { get; set; } = "posch-dev/minecraft-wake-on-demand";
}
