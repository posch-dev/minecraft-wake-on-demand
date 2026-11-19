namespace McWod.Core.Dashboard;

/// <summary>
/// Colour meaning of a line, the web maps it to a colour.
/// </summary>
public enum Tone
{
    /// <summary>
    /// Neutral text with no special meaning.
    /// </summary>
    Normal,

    /// <summary>
    /// Healthy state, shown green.
    /// </summary>
    Good,

    /// <summary>
    /// Needs attention but still works, shown orange.
    /// </summary>
    Warn,

    /// <summary>
    /// Failed or denied, shown red.
    /// </summary>
    Bad,

    /// <summary>
    /// Secondary information, shown dimmed.
    /// </summary>
    Muted,
}
