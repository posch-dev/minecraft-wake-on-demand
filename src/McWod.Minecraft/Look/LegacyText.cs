using System.Globalization;
using System.Text;
using System.Text.Json;

namespace McWod.Minecraft.Look;

/// <summary>
/// MOTD as typed with § codes (§7 grey, §#RRGGBB hex, §l bold, \n new line) and as the chat JSON the config holds.
/// </summary>
public static class LegacyText
{
    /// <summary>
    /// Section sign that starts a legacy style code.
    /// </summary>
    internal const char Mark = '§';

    /// <summary>
    /// Chat color names, where the index is the digit of the color code.
    /// </summary>
    internal static readonly string[] Colors =
    [
        "black", "dark_blue", "dark_green", "dark_aqua", "dark_red", "dark_purple", "gold", "gray",
        "dark_gray", "blue", "green", "aqua", "red", "light_purple", "yellow", "white",
    ];

    /// <summary>
    /// Chat format property and its code letter.
    /// </summary>
    internal static readonly (string Name, string Letter)[] FormatNames =
    [
        ("obfuscated", "k"), ("bold", "l"), ("strikethrough", "m"), ("underlined", "n"), ("italic", "o"),
    ];

    private const string Formats = "klmno";

    private static readonly int[] Rgbs =
    [
        0x000000, 0x0000AA, 0x00AA00, 0x00AAAA, 0xAA0000, 0xAA00AA, 0xFFAA00, 0xAAAAAA,
        0x555555, 0x5555FF, 0x55FF55, 0x55FFFF, 0xFF5555, 0xFF55FF, 0xFFFF55, 0xFFFFFF,
    ];

    /// <summary>
    /// Colour of a chat colour name or hex colour.
    /// </summary>
    /// <param name="name">The color name or #rrggbb value, for example gold or #ff8800.</param>
    /// <returns>
    /// The color as 0xRRGGBB, or null when unknown.
    /// </returns>
    public static int? Rgb(string? name)
    {
        if (name is ['#', ..] && name.Length == 7)
        {
            return int.TryParse(name.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var hex) ? hex : null;
        }

        var i = Array.IndexOf(Colors, name);
        return i < 0 ? null : Rgbs[i];
    }

    /// <summary>
    /// Cuts typed text into styled pieces, a colour code resets the formats like in the game.
    /// </summary>
    /// <param name="text">The text as typed, with § codes.</param>
    /// <returns>
    /// The text runs; new lines stay inside the text.
    /// </returns>
    public static List<TextRun> Parse(string text)
    {
        var runs = new List<TextRun>();
        var sb = new StringBuilder();
        string? color = null;
        var format = string.Empty;
        void Flush()
        {
            if (sb.Length > 0)
            {
                runs.Add(new TextRun(sb.ToString(), color, format));
                sb.Clear();
            }
        }

        var s = text.Replace("\\n", "\n", StringComparison.Ordinal);
        for (var i = 0; i < s.Length; i++)
        {
            if (s[i] != Mark || i + 1 >= s.Length)
            {
                sb.Append(s[i]);
                continue;
            }

            var code = char.ToLowerInvariant(s[++i]);
            if (code == '#' && i + 6 < s.Length && Rgb(s.Substring(i, 7)) is not null)
            {
                Flush();
                (color, format) = (s.Substring(i, 7).ToLowerInvariant(), string.Empty);
                i += 6;
                continue;
            }

            var c = "0123456789abcdef".IndexOf(code, StringComparison.Ordinal);
            if (c >= 0 || code == 'r' || Formats.Contains(code, StringComparison.Ordinal))
            {
                Flush();
                (color, format) = c >= 0 ? (Colors[c], string.Empty)
                    : code == 'r' ? (null, string.Empty)
                    : (color, string.Concat((format + code).Distinct().OrderBy(f => f)));
            }
        }

        Flush();
        return runs;
    }

    /// <summary>
    /// Splits the text into lines, each a list of runs of equal style.
    /// </summary>
    /// <param name="text">The text as typed, with § codes.</param>
    /// <returns>
    /// One list of text runs per line.
    /// </returns>
    public static List<List<TextRun>> Lines(string text)
    {
        var lines = new List<List<TextRun>> { new() };
        foreach (var run in Parse(text))
        {
            var parts = run.Text.Split('\n');
            for (var i = 0; i < parts.Length; i++)
            {
                if (i > 0)
                {
                    lines.Add([]);
                }

                if (parts[i].Length > 0)
                {
                    lines[^1].Add(run with { Text = parts[i] });
                }
            }
        }

        return lines;
    }

    /// <summary>
    /// Converts typed text to chat JSON. Click, hover and other fields stay with the text they were on.
    /// </summary>
    /// <param name="text">The text as typed, with § codes.</param>
    /// <param name="original">The JSON the text came from; unchanged text returns it byte for byte.</param>
    /// <returns>
    /// The JSON for the config.
    /// </returns>
    public static string ToJson(string text, string? original = null)
    {
        var old = original is null ? null : ChatLeaves.Read(original);
        if (original is not null && old is not null && FromJson(original) == text)
        {
            return original;
        }

        var runs = Parse(text);
        var origins = ChatLeaves.Origins(old ?? [], string.Concat(runs.Select(r => r.Text)));
        var at = 0;
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms))
        {
            w.WriteStartObject();
            w.WriteString("text", string.Empty);
            w.WriteStartArray("extra");
            foreach (var run in runs)
            {
                // one piece per original piece, so each keeps its own extras
                for (var start = 0; start < run.Text.Length;)
                {
                    var end = start + 1;
                    while (end < run.Text.Length && origins[at + end] == origins[at + start])
                    {
                        end++;
                    }

                    WritePiece(w, run with { Text = run.Text[start..end] }, origins[at + start] < 0 ? null : old![origins[at + start]].Extras);
                    start = end;
                }

                at += run.Text.Length;
            }

            w.WriteEndArray();
            w.WriteEndObject();
        }

        return Encoding.UTF8.GetString(ms.ToArray());
    }

    /// <summary>
    /// Chat JSON as typed text, children take over the style of their parent.
    /// </summary>
    /// <param name="json">The JSON from the config.</param>
    /// <returns>
    /// The text with § codes, or empty when the JSON is not valid.
    /// </returns>
    public static string FromJson(string json)
    {
        var emitter = new LegacyEmitter();
        foreach (var leaf in ChatLeaves.Read(json) ?? [])
        {
            emitter.Write(leaf.Text, leaf.Color, leaf.Format);
        }

        return emitter.ToString();
    }

    /// <summary>
    /// The typed code of a colour, without the §.
    /// </summary>
    /// <param name="color">A known color name or a #rrggbb value.</param>
    /// <returns>
    /// The legacy color code, for example 6, or the #rrggbb value.
    /// </returns>
    internal static string Code(string color) => color[0] == '#' ? color : "0123456789abcdef"[Array.IndexOf(Colors, color)].ToString();

    private static void WritePiece(Utf8JsonWriter w, TextRun run, IReadOnlyDictionary<string, JsonElement>? extras)
    {
        w.WriteStartObject();
        w.WriteString("text", run.Text);
        if (run.Color is not null)
        {
            w.WriteString("color", run.Color);
        }

        foreach (var f in FormatNames.Where(f => run.Format.Contains(f.Letter, StringComparison.Ordinal)))
        {
            w.WriteBoolean(f.Name, true);
        }

        foreach (var (name, value) in extras ?? new Dictionary<string, JsonElement>())
        {
            w.WritePropertyName(name);
            value.WriteTo(w);
        }

        w.WriteEndObject();
    }
}
