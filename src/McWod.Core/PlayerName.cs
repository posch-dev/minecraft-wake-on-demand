using System.Text.RegularExpressions;

namespace McWod.Core;

/// <summary>
/// Minecraft player name rule, shared by config and web.
/// </summary>
public static partial class PlayerName
{
    /// <summary>
    /// Refusal text for a reason that fails <see cref="IsValidReason"/>.
    /// </summary>
    public const string ReasonRule = "The reason may have letters, digits, spaces and . , _ - only (100 at most).";

    /// <summary>
    /// Returns whether the name is a valid Minecraft player name of 1 to 16 letters, digits or underscores.
    /// </summary>
    /// <param name="name">The player name, as typed or configured.</param>
    /// <returns>
    /// True when the name is a valid Minecraft name; otherwise, false.
    /// </returns>
    public static bool IsValid(string name) => Pattern().IsMatch(name);

    /// <summary>
    /// Refusal text for a name that fails <see cref="IsValid"/>.
    /// </summary>
    /// <param name="name">The name as typed.</param>
    /// <returns>
    /// The error message for an invalid name.
    /// </returns>
    public static string NotAName(string name) => $"{name} is not a Minecraft name (1-16 letters, digits, _).";

    /// <summary>
    /// Checks a ban reason: 1-100 of letters, digits, spaces, . , _ - (the wrapper takes nothing else).
    /// </summary>
    /// <param name="reason">The reason as typed.</param>
    /// <returns>
    /// True when the wrapper accepts the reason; otherwise, false.
    /// </returns>
    public static bool IsValidReason(string reason) => ReasonPattern().IsMatch(reason);

    [GeneratedRegex("^[a-zA-Z0-9_]{1,16}$")]
    private static partial Regex Pattern();

    [GeneratedRegex("^[a-zA-Z0-9 .,_-]{1,100}$")]
    private static partial Regex ReasonPattern();
}
