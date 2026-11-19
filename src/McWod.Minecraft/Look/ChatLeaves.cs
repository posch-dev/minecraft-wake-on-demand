using System.Text.Json;

namespace McWod.Minecraft.Look;

/// <summary>
/// Cuts chat JSON into text pieces. Children take over the style and extras of their parent.
/// </summary>
internal static class ChatLeaves
{
    private static readonly HashSet<string> Known = ["text", "extra", "color", .. LegacyText.FormatNames.Select(f => f.Name)];

    /// <summary>
    /// Reads the text pieces of a chat-component JSON in display order. Returns null when the JSON is not valid.
    /// </summary>
    /// <param name="json">The chat component JSON.</param>
    /// <returns>
    /// The pieces that carry text, or null for invalid JSON.
    /// </returns>
    public static List<ChatLeaf>? Read(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var leaves = new List<ChatLeaf>();
            Walk(doc.RootElement, leaves, null, string.Empty, []);
            return leaves;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Which old piece each char of the new text came from.
    /// </summary>
    /// <param name="old">The pieces before the edit.</param>
    /// <param name="text">The plain text after the edit.</param>
    /// <returns>
    /// The piece index per character, or -1 for a new one; replaced characters join the replaced piece and pure inserts join the preceding piece.
    /// </returns>
    public static int[] Origins(IReadOnlyList<ChatLeaf> old, string text)
    {
        var before = string.Concat(old.Select(l => l.Text));
        var owner = old.SelectMany((l, i) => Enumerable.Repeat(i, l.Text.Length)).ToArray();
        var most = Math.Min(before.Length, text.Length);
        var head = 0;
        while (head < most && before[head] == text[head])
        {
            head++;
        }

        var tail = 0;
        while (tail < most - head && before[^(tail + 1)] == text[^(tail + 1)])
        {
            tail++;
        }

        var map = new int[text.Length];
        for (var i = 0; i < map.Length; i++)
        {
            map[i] = i < head ? owner[i] : i >= text.Length - tail ? owner[i - text.Length + before.Length] : before.Length - tail > head ? owner[head] : head > 0 ? owner[head - 1] : -1;
        }

        return map;
    }

    private static void Walk(JsonElement node, List<ChatLeaf> leaves, string? color, string format, Dictionary<string, JsonElement> extras)
    {
        if (node.ValueKind == JsonValueKind.String)
        {
            Add(leaves, node.GetString(), color, format, extras);
            return;
        }

        if (node.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        if (node.TryGetProperty("color", out var c) && c.ValueKind == JsonValueKind.String)
        {
            color = c.GetString();
        }

        foreach (var (name, letter) in LegacyText.FormatNames)
        {
            if (node.TryGetProperty(name, out var f) && f.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                format = f.GetBoolean() ? string.Concat((format + letter).Distinct().OrderBy(x => x)) : format.Replace(letter, string.Empty, StringComparison.Ordinal);
            }
        }

        extras = new Dictionary<string, JsonElement>(extras);
        foreach (var p in node.EnumerateObject().Where(p => !Known.Contains(p.Name)))
        {
            extras[p.Name] = p.Value.Clone();
        }

        if (node.TryGetProperty("text", out var t) && t.ValueKind == JsonValueKind.String)
        {
            Add(leaves, t.GetString(), color, format, extras);
        }

        if (node.TryGetProperty("extra", out var extra) && extra.ValueKind == JsonValueKind.Array)
        {
            foreach (var child in extra.EnumerateArray())
            {
                Walk(child, leaves, color, format, extras);
            }
        }
    }

    private static void Add(List<ChatLeaf> leaves, string? text, string? color, string format, Dictionary<string, JsonElement> extras)
    {
        if (!string.IsNullOrEmpty(text))
        {
            leaves.Add(new ChatLeaf(text, color, format, extras));
        }
    }
}
