using System.Text.RegularExpressions;

namespace McWod.Players;

/// <summary>
/// Parses the reply of the Minecraft "list" command.
/// </summary>
public static partial class PlayerListParser
{
    /// <summary>
    /// Extracts the online player names from a list reply and removes colour codes.
    /// </summary>
    /// <param name="reply">The raw RCON output of the list command.</param>
    /// <returns>
    /// The online names, an empty list when nobody is online, or null when the format is unknown.
    /// </returns>
    public static IReadOnlyList<string>? Parse(string reply)
    {
        var m = ListRegex().Match(ColorRegex().Replace(reply, string.Empty));
        if (!m.Success)
        {
            return null;
        }

        return m.Groups[3].Value
            .Split([',', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    // 1.13+: "There are 2 of a max of 20 players online: A, B"
    // older: "There are 2/20 players online:\nA, B"
    [GeneratedRegex(@"There are (\d+)(?: of a max of |/)(\d+) players online:?(.*)", RegexOptions.Singleline | RegexOptions.CultureInvariant)]
    private static partial Regex ListRegex();

    // section sign + code (colors)
    [GeneratedRegex("§.", RegexOptions.CultureInvariant)]
    private static partial Regex ColorRegex();
}
