using System.Text.RegularExpressions;

namespace McWod.Core;

/// <summary>
/// Defines which world folder names are valid. The web and the wrapper check the same pattern.
/// </summary>
public static partial class WorldName
{
    /// <summary>
    /// The name pattern without anchors: 1 to 32 letters, digits, underscores or hyphens, starting with a letter or digit.
    /// </summary>
    public const string Rule = "[A-Za-z0-9][A-Za-z0-9_-]{0,31}";

    /// <summary>
    /// Checks whether a name is a valid world folder name. A trailing line break is refused.
    /// </summary>
    /// <param name="name">The world folder name, as typed or listed.</param>
    /// <returns>
    /// True when the name is a valid world folder name; otherwise, false.
    /// </returns>
    public static bool IsValid(string name) => Pattern().IsMatch(name);

    /// <summary>
    /// Returns the name as people read it, with a space for each underscore.
    /// </summary>
    /// <param name="name">The world folder name.</param>
    /// <returns>
    /// The name to show; it is not a folder name any more.
    /// </returns>
    public static string Shown(string name) => name.Replace('_', ' ');

    [GeneratedRegex("^" + Rule + "\\z", RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();
}
