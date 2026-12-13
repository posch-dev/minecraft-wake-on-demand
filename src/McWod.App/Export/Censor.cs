using System.Text.RegularExpressions;

namespace McWod.App.Export;

/// <summary>
/// Blanks what could point at a person or a network: IPs, MACs, hosts, domains, user names and home paths.
/// </summary>
public sealed partial class Censor
{
    /// <summary>
    /// Gets the text that stands in for a hidden value.
    /// </summary>
    public const string Hidden = "<hidden>";

    private readonly Regex? _known;

    /// <summary>
    /// Initializes a new instance of the <see cref="Censor"/> class. It takes the values from the config that must not leave the house.
    /// </summary>
    /// <param name="known">The hosts, IPs, MACs and users to hide; empty and very short ones are ignored.</param>
    public Censor(IEnumerable<string?> known)
    {
        var words = known.Select(k => k?.Trim()).Where(k => k is { Length: >= 3 }).Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(k => k!.Length).Select(k => Regex.Escape(k!)).ToArray();

        // shortcut: no generic domain match (would eat level.dat and co), only known hosts + duckdns
        _known = words.Length == 0 ? null : new Regex($@"(?<![\w.-])(?:{string.Join('|', words)})(?![\w-])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    }

    /// <summary>
    /// Returns one line with everything private blanked.
    /// </summary>
    /// <param name="text">The log or console line.</param>
    /// <returns>
    /// The line, with hidden parts shown as <c>&lt;hidden&gt;</c>.
    /// </returns>
    public string Apply(string text)
    {
        text = _known?.Replace(text, Hidden) ?? text;
        text = Mac().Replace(text, Hidden);
        text = Ip6().Replace(text, Hidden);
        text = Ip4().Replace(text, Hidden);
        text = Duck().Replace(text, Hidden);
        return Home().Replace(text, "$1" + Hidden);
    }

    [GeneratedRegex(@"\b(?:[0-9a-f]{2}[:-]){5}[0-9a-f]{2}\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Mac();

    // 4+ groups, so a clock like 12:34:56 stays
    [GeneratedRegex(@"(?<![\w:])(?:[0-9a-f]{1,4}:){3,7}[0-9a-f]{1,4}(?![\w:])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Ip6();

    [GeneratedRegex(@"\b\d{1,3}(?:\.\d{1,3}){3}\b", RegexOptions.CultureInvariant)]
    private static partial Regex Ip4();

    [GeneratedRegex(@"(?:[a-z0-9-]+\.)+duckdns\.org", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Duck();

    [GeneratedRegex(@"((?:/home|/Users|[A-Za-z]:\\Users)[/\\])[^/\\\s""']+", RegexOptions.CultureInvariant)]
    private static partial Regex Home();
}
