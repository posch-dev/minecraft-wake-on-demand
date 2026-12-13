namespace McWod.App.Check;

/// <summary>
/// Describes the kind of a check line.
/// </summary>
public enum CheckLevel
{
    /// <summary>
    /// Starts a new group of check lines.
    /// </summary>
    Section,

    /// <summary>
    /// Marks a check that passed.
    /// </summary>
    Ok,

    /// <summary>
    /// Marks a check that is broken and makes the exit code 1.
    /// </summary>
    Fail,

    /// <summary>
    /// Marks something odd that still works.
    /// </summary>
    Warn,

    /// <summary>
    /// Marks a plain fact.
    /// </summary>
    Info,

    /// <summary>
    /// Marks advice on what to do about the line above.
    /// </summary>
    Hint,
}
