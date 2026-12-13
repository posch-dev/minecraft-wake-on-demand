using McWod.Minecraft.Look;

namespace McWod.App.Dashboard;

/// <summary>
/// Colours a console line from § codes and chat JSON, using the same parser as the MOTD.
/// </summary>
public static class ConsoleText
{
    private const string Prefix = "]: ";

    /// <summary>
    /// Cuts a line into styled pieces, keeping the log prefix plain and reading JSON text after it as chat text.
    /// </summary>
    /// <param name="line">The console line.</param>
    /// <returns>
    /// The text runs, or an empty list for an empty line.
    /// </returns>
    public static List<TextRun> Runs(string line)
    {
        var at = line.IndexOf(Prefix, StringComparison.Ordinal);
        var cut = at >= 0 && line.StartsWith('[') ? at + Prefix.Length : 0;
        var body = line[cut..];
        var json = body.TrimStart() is ['{' or '[' or '"', ..] ? LegacyText.FromJson(body) : string.Empty;
        var runs = LegacyText.Parse(json.Length > 0 ? json : body);
        if (cut > 0)
        {
            runs.Insert(0, new TextRun(line[..cut], null, string.Empty));
        }

        return runs;
    }
}
