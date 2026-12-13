using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using McWod.Core;
using McWod.Core.Config;

namespace McWod.App.Settings;

/// <summary>
/// Stores the saved setting changes from cli and web as json lines next to config.yml and keeps the newest 500.
/// </summary>
public static partial class SettingsHistory
{
    /// <summary>
    /// The history area name used for the webhook list.
    /// </summary>
    public const string Webhooks = "webhooks";

    private const int Keep = 500;
    private const string FileName = "settings-history.jsonl";

    /// <summary>
    /// Gets the warning that a save went through but is missing in the history, together with the reason.
    /// </summary>
    public static event Action<string>? Failed;

    /// <summary>
    /// Records the changed fields of a form; it must be called after the save went through.
    /// </summary>
    /// <param name="configPath">The path of config.yml, beside which the history file sits.</param>
    /// <param name="form">The form with the saved edits still marked as changed.</param>
    /// <param name="saved">The settings that went through, or null for all.</param>
    public static void Record(string configPath, SettingsForm form, IReadOnlyCollection<ISettingValue>? saved = null) => Add(configPath, form.History(DateTimeOffset.UtcNow, ConfigFile.Source, saved));

    /// <summary>
    /// Saves the webhook list into config.yml and records what changed; urls are only recorded as changed.
    /// </summary>
    /// <param name="configPath">The path of config.yml.</param>
    /// <param name="change">The function that maps the list as it is in the file now to the new list.</param>
    /// <exception cref="ConfigException">Thrown when the file is invalid or not writable.</exception>
    public static void UpdateWebhooks(string configPath, Func<List<WebhookConfig>, List<WebhookConfig>> change)
    {
        Dictionary<string, string> before = [], after = [];
        ConfigFile.Update(configPath, c =>
        {
            before = HookValues(c);
            c.Webhooks = change(c.Webhooks);
            after = HookValues(c);
        });
        var now = DateTimeOffset.UtcNow;
        Add(configPath, SettingChanges.Pairs(before, after).Select(p => new SettingChange
        {
            Time = now,
            Area = Webhooks,
            Id = p.Path,
            Label = HookLabel().Replace(p.Path, m => $"Webhook {int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) + 1} ").Replace('_', ' ').TrimEnd(),
            Old = p.Secret ? null : p.Old,
            New = p.Secret ? null : p.New,
            Source = ConfigFile.Source,
            Secret = p.Secret,
        }));
    }

    /// <summary>
    /// Reads the history, newest first, and skips a broken line.
    /// </summary>
    /// <param name="configPath">The path of config.yml.</param>
    /// <returns>
    /// The history entries.
    /// </returns>
    /// <exception cref="ConfigException">Thrown when the file exists but is not readable.</exception>
    public static List<SettingChange> Read(string configPath)
    {
        string[] lines;
        try
        {
            lines = Lines(configPath);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ConfigException($"cannot read the change history: {e.Message}");
        }

        var list = new List<SettingChange>();
        foreach (var line in lines)
        {
            try
            {
                if (JsonSerializer.Deserialize(line, SettingsJsonContext.Default.SettingChange) is { } c)
                {
                    list.Add(c);
                }
            }
            catch (JsonException)
            {
                // hand-edited or cut line
            }
        }

        list.Reverse();
        return list;
    }

    /// <summary>
    /// Builds the web fields of a form and marks those where a change saved since the start still waits for the restart.
    /// </summary>
    /// <param name="configPath">The path of config.yml.</param>
    /// <param name="form">The form with the saved values.</param>
    /// <param name="since">The start time of what runs now, or null when nothing runs, so nothing waits.</param>
    /// <returns>
    /// The fields in display order.
    /// </returns>
    public static FormField[] WithWaiting(string configPath, SettingsForm form, DateTimeOffset? since)
    {
        List<SettingChange> changes = [];
        try
        {
            changes = since is null ? [] : Read(configPath);
        }
        catch (ConfigException)
        {
            // unreadable history: the form still works, only the marks are missing
        }

        // newest first: the last one per field still knows the value from the start
        var mine = changes.Where(c => c.Area == form.Area && c.Time >= since).ToLookup(c => c.Id);
        return [.. form.Shown.Select(f => f.Restart && mine[f.Id].LastOrDefault(c => Counts(c, f)) is { } c && (c.Secret || c.Old != f.Value) ? f with { Waiting = true, Live = c.Old } : f)];

        bool Counts(SettingChange c, FormField f) => c.World is null || c.World == form.Target;
    }

    private static Dictionary<string, string> HookValues(McWodConfig config) =>
        SettingChanges.Flatten(config).Where(p => p.Key.StartsWith(Webhooks, StringComparison.Ordinal)).ToDictionary();

    private static string FilePath(string configPath) => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(configPath))!, FileName);

    // only a missing file is empty, anything else throws or the next save would wipe it
    private static string[] Lines(string configPath)
    {
        try
        {
            return File.ReadAllLines(FilePath(configPath));
        }
        catch (FileNotFoundException)
        {
            return [];
        }
    }

    private static void Add(string configPath, IEnumerable<SettingChange> changes)
    {
        var added = changes.Select(c => JsonSerializer.Serialize(c, SettingsJsonContext.Default.SettingChange)).ToList();
        if (added.Count == 0)
        {
            return;
        }

        try
        {
            using var only = FileLock.Take(configPath);
            var all = Lines(configPath).Concat(added).TakeLast(Keep);
            OwnerOnlyFile.Replace(FilePath(configPath), Encoding.UTF8.GetBytes(string.Join('\n', all) + "\n"));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // the save itself went through, only the history line is lost
            Failed?.Invoke(e.Message);
        }
    }

    [GeneratedRegex(@"^webhooks\[(\d+)\]\.?")]
    private static partial Regex HookLabel();
}
