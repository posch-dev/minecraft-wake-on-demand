using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using McWod.Core;
using McWod.Core.Dashboard;
using McWod.Minecraft.Server;

namespace McWod.Look;

/// <summary>
/// Provides the catalog of the {variables} in MOTD and kick texts and what puts the values in.
/// </summary>
public static partial class MotdVariables
{
    private const string WorldGroup = "World and server";
    private const string PlayerGroup = "Players and McWOD";
    private const string OtherGroup = "Other";
    private const string Unknown = "unknown";

    /// <summary>
    /// Gets name to example, for a preview without a running McWOD.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Examples => All.ToDictionary(v => v.Name, v => v.Example, StringComparer.Ordinal);

    /// <summary>
    /// Gets every variable, in the order the lists show them.
    /// </summary>
    internal static IReadOnlyList<MotdVariable> All { get; } =
    [
        new("world", WorldGroup, "Name of the world", "survival", "the world", f => f.World is { } w ? WorldName.Shown(w) : null),
        new("difficulty", WorldGroup, "Difficulty", "Hard", Unknown, f => Title(Prop(f, "difficulty"))),
        new("gamemode", WorldGroup, "Default game mode", "Survival", Unknown, f => Title(Prop(f, "gamemode"))),
        new("hardcore", WorldGroup, "Hardcore, on or off", "off", Unknown, f => OnOff(Prop(f, "hardcore"))),
        new("pvp", WorldGroup, "PvP, on or off", "on", Unknown, f => OnOff(f.SavedPvp ?? f.WorldValues.Pvp?.ToString() ?? Prop(f, "pvp"))),
        new("day", WorldGroup, "Day in the world", "128", Unknown, f => f.WorldValues.Day?.ToString(CultureInfo.InvariantCulture)),
        new("seed", WorldGroup, "World seed, everyone can read it", "-4172144997902289642", Unknown, f => f.WorldValues.Seed),
        new("world_size", WorldGroup, "Size of the world on disk", "1.5G", Unknown, f => f.WorldValues.SizeBytes is { } b ? Fmt.Bytes(b) : null),
        new("version", WorldGroup, "Minecraft version", "1.21.4", Unknown, f => GameVersions.ParseVersion(f.Version)?.ToString() ?? f.Version),
        new("type", WorldGroup, "Server type", "Paper", "Minecraft", f => Title(Prop(f, "env.TYPE")) ?? TypeInVersion(f.Version)),
        new("state", WorldGroup, "Server state: online, asleep, waking, starting or stopping", "asleep", Unknown, f => f.State.ToString().ToLowerInvariant()),
        new("uptime", WorldGroup, "Online for how long, while asleep the last run", "3h 41m", Unknown, f => f.Uptime is { } t ? Fmt.Duration(t) : null),
        new("tps", WorldGroup, "Ticks per second (Paper, Fabric with a mod)", "20.0", Unknown, f => f.Memory.Tps?.ToString("0.0", CultureInfo.InvariantCulture)),
        new("players", PlayerGroup, "Players online", "2", "0", f => Number(f.Players.Count)),
        new("max_players", PlayerGroup, "Player slots", "20", Unknown, f => Prop(f, "max-players") ?? Number(f.MaxPlayers)),
        new("player_names", PlayerGroup, "Names of the players online, everyone can read them", "Gronkh, Paluten", "nobody", f => string.Join(", ", f.Players)),
        new("last_player", PlayerGroup, "Who joined or left last", "Gronkh", "nobody", f => f.Past.LastPlayer),
        new("last_seen", PlayerGroup, "When that player was last online", "19:02", "never", f => f.Players.Contains(f.Past.LastPlayer) ? "now" : When(f, f.Past.LastSeen)),
        new("top_player", PlayerGroup, "Player with the most play time", "Paluten", "nobody", f => f.Past.TopPlayer),
        new("asleep_since", PlayerGroup, "When the server last went to sleep", "Thu 23:40", Unknown, f => When(f, f.Past.AsleepSince)),
        new("woken_by", PlayerGroup, "Who woke the server last", "Gronkh", "someone", f => f.WokenBy ?? f.Past.WokenBy),
        new("boot_time", PlayerGroup, "How long the last start took", "41s", Unknown, f => Span(f.Past.BootSeconds)),
        new("wakes_week", PlayerGroup, "Starts in the last 7 days", "12", "0", f => Number(f.Past.WakesWeek)),
        new("time_saved", PlayerGroup, "Time asleep in the last 30 days", "21d 4h", "0s", f => Span(f.Past.SavedSeconds)),
        new("next_start", PlayerGroup, "Next planned start", "Fri 18:00", "not planned", f => When(f, f.NextStart)),
        new("next_stop", PlayerGroup, "Next planned stop", "23:00", "not planned", f => When(f, f.NextStop)),
        new("last_backup", PlayerGroup, "Last automatic backup", "04:00", Unknown, f => When(f, f.Memory.LastBackup)),
        new("time", OtherGroup, "Time now", "18:30", Unknown, f => f.Now.ToString("HH:mm", CultureInfo.InvariantCulture)),
        new("date", OtherGroup, "Date today", "20 Nov 2026", Unknown, f => f.Now.ToString("d MMM yyyy", CultureInfo.InvariantCulture)),
        new("weekday", OtherGroup, "Day of the week", "Friday", Unknown, f => f.Now.ToString("dddd", CultureInfo.InvariantCulture)),
        new("random:a|b|c", OtherGroup, "One of your texts, picked anew every time", "b", "a", _ => null),
        new("until", OtherGroup, "End of the forced-off window or the wake suspension", "14:00", "further notice", f => f.Until),
    ];

    /// <summary>
    /// Puts the values into typed text (§ codes) for the previews.
    /// </summary>
    /// <param name="text">The typed text containing variable tokens.</param>
    /// <param name="values">The variable values by variable name.</param>
    /// <returns>
    /// The text with all known variables replaced, in which unknown names stay as typed.
    /// </returns>
    public static string FillText(string text, IReadOnlyDictionary<string, string> values) =>
        Token().Replace(text, m => m.Groups["pick"] is { Success: true } pick ? Pick(pick.Value.Split('|')) : values.GetValueOrDefault(m.Groups["name"].Value, m.Value));

    /// <summary>
    /// Puts the values into chat JSON, always as text, so a value can't break or add JSON.
    /// </summary>
    /// <param name="json">The valid chat JSON from the config.</param>
    /// <param name="values">The variable values, requested only when the text contains a variable.</param>
    /// <param name="until">The end time the text refers to, or null to use the value of the until variable.</param>
    /// <returns>
    /// JSON, untouched without variables.
    /// </returns>
    public static string Fill(string json, Func<IReadOnlyDictionary<string, string>> values, string? until = null)
    {
        if (!Token().IsMatch(json))
        {
            return json;
        }

        var known = values();
        if (until is not null)
        {
            known = new Dictionary<string, string>(known, StringComparer.Ordinal) { ["until"] = until };
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            using var ms = new MemoryStream();
            using (var w = new Utf8JsonWriter(ms))
            {
                Copy(doc.RootElement, w, known);
            }

            return Encoding.UTF8.GetString(ms.ToArray());
        }
        catch (InvalidOperationException)
        {
            // half a surrogate pair in the config text, no .NET string for it: goes out as it is
            return json;
        }
    }

    /// <summary>
    /// Lists the catalog for a UI.
    /// </summary>
    /// <param name="values">The variable values by variable name, one per variable.</param>
    /// <returns>
    /// The values in the same order as All.
    /// </returns>
    public static MotdVariableInfo[] List(IReadOnlyDictionary<string, string> values) =>
        [.. All.Select(v => new MotdVariableInfo(v.Name, v.Group, v.About, v.Example, values[v.Name]))];

    /// <summary>
    /// Maps each variable name to its text, with unknown values replaced by their fallback.
    /// </summary>
    /// <param name="facts">The facts known at the moment.</param>
    /// <returns>
    /// One entry per variable, filled from the given facts.
    /// </returns>
    public static IReadOnlyDictionary<string, string> Values(MotdFacts facts) =>
        All.ToDictionary(v => v.Name, v => v.Value(facts) is { Length: > 0 } s ? s : v.Fallback, StringComparer.Ordinal);

    private static string Pick(string[] texts) => texts[Random.Shared.Next(texts.Length)];

    private static void Copy(JsonElement e, Utf8JsonWriter w, IReadOnlyDictionary<string, string> values)
    {
        switch (e.ValueKind)
        {
            case JsonValueKind.Object:
                w.WriteStartObject();
                foreach (var p in e.EnumerateObject())
                {
                    w.WritePropertyName(p.Name);
                    Copy(p.Value, w, values);
                }

                w.WriteEndObject();
                break;
            case JsonValueKind.Array:
                w.WriteStartArray();
                foreach (var item in e.EnumerateArray())
                {
                    Copy(item, w, values);
                }

                w.WriteEndArray();
                break;
            case JsonValueKind.String:
                w.WriteStringValue(FillText(e.GetString()!, values));
                break;
            default:
                e.WriteTo(w);
                break;
        }
    }

    private static string? Prop(MotdFacts f, string key) => f.Memory.Props.GetValueOrDefault(key);

    private static string Number(int n) => n.ToString(CultureInfo.InvariantCulture);

    private static string? When(MotdFacts f, DateTimeOffset? t) => t is { } at ? Fmt.When(at, f.Now) : null;

    private static string? Span(double? seconds) => seconds is { } s ? Fmt.Duration(TimeSpan.FromSeconds(s)) : null;

    private static string? Title(string? s) => s is { Length: > 0 } ? char.ToUpperInvariant(s[0]) + s[1..].ToLowerInvariant() : null;

    private static string? OnOff(string? flag) => bool.TryParse(flag, out var on) ? (on ? "on" : "off") : null;

    // "Paper 1.21.4", plain "1.21.4" has none
    private static string? TypeInVersion(string? version) => version is not null && TypeName().Match(version) is { Success: true } m ? m.Value : null;

    [GeneratedRegex(@"\{(?:random:(?<pick>[^{}]*)|(?<name>[a-z_]+))\}", RegexOptions.CultureInvariant)]
    private static partial Regex Token();

    [GeneratedRegex("^[A-Za-z]+(?= )", RegexOptions.CultureInvariant)]
    private static partial Regex TypeName();
}
