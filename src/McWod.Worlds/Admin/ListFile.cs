using System.Globalization;
using System.Text;
using System.Text.Json;
using McWod.Core;

namespace McWod.Worlds.Admin;

/// <summary>
/// Reads and writes the JSON of whitelist.json, ops.json and banned-players.json.
/// </summary>
internal static class ListFile
{
    /// <summary>
    /// Reads every player out of the JSON of a list file.
    /// </summary>
    /// <param name="json">The content of the list file.</param>
    /// <returns>
    /// The entries in file order.
    /// </returns>
    /// <exception cref="BackendException">The JSON is not an array of objects.</exception>
    public static ListEntry[] Parse(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return [.. doc.RootElement.EnumerateArray().Select(Entry).OfType<ListEntry>()];
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            throw new BackendException("player list file is not readable json", e);
        }
    }

    /// <summary>
    /// Writes the entries as the content of a list file on one line.
    /// </summary>
    /// <param name="entries">The players to write.</param>
    /// <returns>
    /// The JSON array as one line.
    /// </returns>
    public static string Write(IEnumerable<ListEntry> entries) => Json(w =>
    {
        w.WriteStartArray();
        foreach (var e in entries)
        {
            e.Raw.WriteTo(w);
        }

        w.WriteEndArray();
    });

    /// <summary>
    /// Makes an entry the way the server would write it for the given list.
    /// </summary>
    /// <param name="list">The list the entry is for: whitelist, ops or bans.</param>
    /// <param name="name">The player name.</param>
    /// <param name="uuid">The player UUID, or null when it is not known yet.</param>
    /// <param name="reason">The ban reason, or null for the server's default.</param>
    /// <param name="now">The time of the ban.</param>
    /// <param name="level">The op level.</param>
    /// <returns>
    /// The new list entry.
    /// </returns>
    public static ListEntry Make(string list, string name, string? uuid, string? reason, DateTimeOffset now, string level = "4")
    {
        var json = Json(w =>
        {
            w.WriteStartObject();
            if (uuid is not null)
            {
                w.WriteString("uuid", uuid);
            }

            w.WriteString("name", name);
            if (list == "ops")
            {
                w.WriteNumber("level", int.Parse(level, CultureInfo.InvariantCulture));
                w.WriteBoolean("bypassesPlayerLimit", false);
            }
            else if (list == "bans")
            {
                w.WriteString("created", now.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss '+0000'", CultureInfo.InvariantCulture));
                w.WriteString("source", "McWOD");
                w.WriteString("expires", "forever");
                w.WriteString("reason", reason ?? "Banned by an operator.");
            }

            w.WriteEndObject();
        });
        using var doc = JsonDocument.Parse(json);
        return new ListEntry(name, uuid, reason, doc.RootElement.Clone());
    }

    private static ListEntry? Entry(JsonElement e)
    {
        var (name, uuid) = (Text(e, "name"), Text(e, "uuid"));

        // names are kept with commas between
        var id = string.IsNullOrEmpty(name) || name.Contains(',', StringComparison.Ordinal) ? uuid : name;
        return id is null ? null : new ListEntry(id, uuid, Text(e, "reason"), e.Clone());
    }

    private static string? Text(JsonElement e, string key) => e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static string Json(Action<Utf8JsonWriter> write)
    {
        using var buffer = new MemoryStream();
        using (var w = new Utf8JsonWriter(buffer))
        {
            write(w);
        }

        return Encoding.UTF8.GetString(buffer.ToArray());
    }
}
