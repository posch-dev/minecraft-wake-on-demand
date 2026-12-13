using McWod.App.Control;
using McWod.Worlds.Admin;

namespace McWod.App.Settings;

/// <summary>
/// Handles the per-world side of the form: which world is edited, its own values and the reset to the default.
/// </summary>
public sealed partial class ServerForm
{
    // no world has this name, so it shows the defaults
    private const string Defaults = "";

    private readonly WorldSettingsReply? worlds;
    private readonly Func<string, ServerForm>? other;
    private readonly Dictionary<string, ServerForm> others = [];
    private readonly HashSet<string> resets = [];

    /// <inheritdoc/>
    public override string? Target { get; }

    /// <inheritdoc/>
    protected override IEnumerable<string> Silent =>
        writes.Where(w => resets.Contains(w.Key) && !w.Settings.Any(s => s.Changed)).Select(w => $"{w.Settings[0].Label}: back to the default");

    // another world than the selected one is edited
    private bool Elsewhere => Target is not null && Target != World;

    /// <summary>
    /// Resets fields to the default value after <see cref="SettingsForm.Apply"/>; a field without an own value stays as it is.
    /// </summary>
    /// <param name="ids">The field ids; a switch and its number go together.</param>
    public void Reset(IReadOnlyCollection<string> ids)
    {
        if (Target is null)
        {
            return;
        }

        foreach (var (key, settings, _) in writes.Where(w => HasOwn(Target, w.Key)))
        {
            var rows = Rows.Where(r => settings.Contains(r.Setting)).ToList();
            if (rows.Exists(r => ids.Contains(r.Field.Id)) && rows.TrueForAll(r => r.Lock() is null))
            {
                resets.Add(key);
                rows.ForEach(r => r.Set(At(Defaults).TextOf(r.Field.Id)));
            }
        }
    }

    /// <inheritdoc/>
    protected override FormField Scoped(FormField field, ISettingValue setting)
    {
        var key = writes.First(w => w.Settings.Contains(setting)).Key;
        if (key is "type" or "version")
        {
            return field with { PerWorld = true, Game = true };
        }

        if (!Gameplay.WorldKeys.Contains(key))
        {
            return field;
        }

        field = field with { PerWorld = true, Game = true };
        return Target is null ? field : field with { Own = HasOwn(Target, key), Master = At(Defaults).TextOf(field.Id) };
    }

    private bool HasOwn(string world, string key) => worlds!.Own.GetValueOrDefault(world)?.ContainsKey(key) == true;

    // the same form for another world, values as the form shows them
    private ServerForm At(string world) => others.TryGetValue(world, out var form) ? form : others[world] = other!(world);

    private string TextOf(string id) => Rows.First(r => r.Field.Id == id).Get();

    // values of a world over what was read for the selected one
    private Dictionary<string, string> For(string world, IReadOnlyDictionary<string, string> read)
    {
        var values = new Dictionary<string, string>(read);
        foreach (var (key, standard) in worlds!.Defaults)
        {
            values[key] = worlds.Own.GetValueOrDefault(world)?.GetValueOrDefault(key) ?? standard;
        }

        if (worlds.Builds.GetValueOrDefault(world) is { } build)
        {
            values["env.VERSION"] = build.GetValueOrDefault(WorldValues.Version) ?? values.GetValueOrDefault("env.VERSION", string.Empty);
            values["env.TYPE"] = build.GetValueOrDefault(WorldValues.Type) ?? values.GetValueOrDefault("env.TYPE", string.Empty);
        }

        return values;
    }

    // the running server does not notice a change for another world
    private void NoRestartForOthers()
    {
        if (Target is null)
        {
            return;
        }

        foreach (var (key, settings, _) in writes.Where(w => (Gameplay.WorldKeys.Contains(w.Key) || w.Key is "type" or "version") && Elsewhere))
        {
            settings.ToList().ForEach(s => s.NeedsRestart = false);
        }
    }
}
