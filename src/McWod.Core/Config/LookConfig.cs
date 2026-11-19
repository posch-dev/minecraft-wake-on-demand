using McWod.Core.Look;

namespace McWod.Core.Config;

/// <summary>
/// Server list icon while the server is not online.
/// </summary>
public sealed class LookConfig
{
    /// <summary>
    /// Allowed corners for the state badge, in the order the config documents them.
    /// </summary>
    public static readonly string[] Corners = ["top-left", "top-right", "bottom-left", "bottom-right"];

    /// <summary>
    /// Allowed values of the icon source setting, in the order the config documents them.
    /// </summary>
    public static readonly string[] IconSources = ["default", "world", "custom"];

    /// <summary>
    /// Allowed values of the badge style setting, in the order the config documents them.
    /// </summary>
    public static readonly string[] Badges = ["symbols", "dots", "none"];

    /// <summary>
    /// Allowed values of the MOTD mode setting, in the order the config documents them.
    /// </summary>
    public static readonly string[] MotdModes = ["per-state", "same"];

    /// <summary>
    /// Gets or sets the path of the PNG file used as server icon. Empty means no custom icon.
    /// </summary>
    public string Icon { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets one of <see cref="IconSources"/>, empty = old config: custom when <see cref="Icon"/> is set, else default.
    /// </summary>
    public string IconSource { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets own png for asleep (no badge), empty = the master icon with badge.
    /// </summary>
    public string IconAsleep { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets own png for waking (no badge), empty = the master icon with badge.
    /// </summary>
    public string IconWaking { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets one of <see cref="Badges"/>, old true/false still reads (validator maps it).
    /// </summary>
    public string Badge { get; set; } = "symbols";

    /// <summary>
    /// Gets or sets a value indicating whether green dot while online, only with dots.
    /// </summary>
    public bool BadgeOnlineDot { get; set; }

    /// <summary>
    /// Gets or sets one of <see cref="MotdModes"/>, same = online text in every state.
    /// </summary>
    public string MotdMode { get; set; } = "per-state";

    /// <summary>
    /// Gets or sets the corner of the icon the state badge is drawn in, one of the values in Corners.
    /// </summary>
    public string BadgeCorner { get; set; } = "bottom-right";

    /// <summary>
    /// A copy with the icon settings a world has of its own.
    /// </summary>
    /// <param name="own">A lookup from form id to the world's own value, which returns null when the world follows the master.</param>
    /// <returns>
    /// A copy that uses the world values where set.
    /// </returns>
    public LookConfig With(Func<string, string?> own)
    {
        var copy = (LookConfig)MemberwiseClone();
        copy.Icon = own("icon") ?? Icon;
        copy.IconSource = own("icon-source") ?? IconSource;
        copy.IconAsleep = own("icon-asleep") ?? IconAsleep;
        copy.IconWaking = own("icon-waking") ?? IconWaking;
        return copy;
    }

    /// <summary>
    /// The source in use, see <see cref="IconSource"/>.
    /// </summary>
    /// <returns>
    /// The icon source, one of default, world or custom.
    /// </returns>
    public string EffectiveIconSource() => IconSource.Length > 0 ? IconSource : Icon.Length > 0 ? "custom" : "default";

    /// <summary>
    /// Picks the text of a state by the MOTD mode.
    /// </summary>
    /// <param name="state">The state of the server.</param>
    /// <param name="online">The text shown while the server is online.</param>
    /// <param name="asleep">The text shown while the server is asleep.</param>
    /// <param name="waking">The text shown while the server is waking.</param>
    /// <typeparam name="T">The type of the text, JSON or legacy text.</typeparam>
    /// <returns>
    /// The text to show for the state.
    /// </returns>
    public T MotdFor<T>(IconState state, T online, T asleep, T waking) =>
        MotdMode == "same" ? online : state switch { IconState.Asleep => asleep, IconState.Waking => waking, _ => online };
}
