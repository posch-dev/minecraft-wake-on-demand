using System.Globalization;

namespace McWod.App.Settings;

/// <summary>
/// Base class of the web settings forms; it holds the groups and the fields with their rules, takes edits in and checks them.
/// </summary>
public abstract class SettingsForm
{
    private readonly List<FormGroup> groups = [];
    private readonly Dictionary<string, string> errors = [];
    private string group = string.Empty;
    private string? refused;

    /// <summary>
    /// Gets the history area, one of server, mcwod, look or backups, which is the same as the api path.
    /// </summary>
    public abstract string Area { get; }

    /// <summary>
    /// Gets the tiles in display order.
    /// </summary>
    public IReadOnlyList<FormGroup> Groups => groups;

    /// <summary>
    /// Gets every field in display order, with the value and the lock as they are now.
    /// </summary>
    public IReadOnlyList<FormField> Fields => [.. Rows.Select(r => Scoped(r.Field with { Value = r.Get(), Lock = r.Setting.Reason, Restart = r.Setting.NeedsRestart }, r.Setting))];

    /// <summary>
    /// Gets the fields for the web; settings this Minecraft version does not have are left out.
    /// </summary>
    public IReadOnlyList<FormField> Shown => [.. Fields.Where(f => !Locks.ByVersion(f.Lock))];

    /// <summary>
    /// Gets every field with its setting, in display order.
    /// </summary>
    public IReadOnlyList<(FormField Field, ISettingValue Setting)> Entries => [.. Rows.Select(r => (r.Field, r.Setting))];

    /// <summary>
    /// Gets the world the per-world fields are edited for. Null means there is nothing to tell apart.
    /// </summary>
    public virtual string? Target => null;

    /// <summary>
    /// Gets a value indicating whether a risky change wants a backup first.
    /// </summary>
    public bool RiskNeedsBackup => Model.RiskNeedsBackup;

    /// <summary>
    /// Gets a value indicating whether an edit is not allowed, in which case saving has to wait.
    /// </summary>
    public bool Invalid => errors.Count > 0;

    /// <summary>
    /// Gets the first bad edit as a line like "Slots: 1 to 1000". Null means all edits are fine.
    /// </summary>
    public string? FirstError => Rows.Where(r => errors.ContainsKey(r.Field.Id)).Select(r => $"{r.Field.Label}: {errors[r.Field.Id]}").FirstOrDefault();

    /// <summary>
    /// Gets the first edit that a lock forbids now as a line like "Version: wait for the backup", which saving has to refuse. Null means there is none.
    /// </summary>
    public string? LockedEdit => refused ?? Rows.Where(r => r.Setting.Changed && r.Lock() is not null).Select(r => $"{r.Field.Label}: {r.Lock()}").FirstOrDefault();

    /// <summary>
    /// Gets the model with all settings, which tracks the changes.
    /// </summary>
    protected SettingsModel Model { get; } = new();

    /// <summary>
    /// Gets the lines for changes that leave the value as it is.
    /// </summary>
    protected virtual IEnumerable<string> Silent => [];

    /// <summary>
    /// Gets the field rows in display order.
    /// </summary>
    private protected List<FormRow> Rows { get; } = [];

    /// <summary>
    /// Builds the search entries for the web palette, one per field.
    /// </summary>
    /// <param name="page">The page id the fields live on.</param>
    /// <returns>
    /// The entries in display order.
    /// </returns>
    public IReadOnlyList<PaletteEntry> Palette(string page) => [.. Shown.Select(f => new PaletteEntry(page, f.Id, f.Label, groups.Find(g => g.Id == f.Group)?.Title ?? string.Empty, f.PerWorld ? Target : null, f.Game))];

    /// <summary>
    /// Puts edits in. Unknown ids are skipped, a locked field keeps its saved value (see <see cref="LockedEdit"/>), and a bad number keeps the saved one and lands in Errors.
    /// </summary>
    /// <param name="values">The field ids mapped to their values as text.</param>
    public void Apply(IReadOnlyDictionary<string, string> values)
    {
        errors.Clear();
        refused = null;
        foreach (var row in Rows.Where(r => values.ContainsKey(r.Field.Id)))
        {
            var text = values[row.Field.Id];
            if (row.Setting is NumberSetting n && !n.TryParse(text, out _))
            {
                errors[row.Field.Id] = $"{n.Min} to {n.Max}";
                continue;
            }

            row.Set(text);
        }

        refused = LockedEdit;
        Rows.Where(r => r.Lock() is not null).ToList().ForEach(r => r.Setting.Discard());

        // a locked field is not edited, its text does not count
        Rows.Where(r => r.Setting.Reason is not null).ToList().ForEach(r => errors.Remove(r.Field.Id));
    }

    /// <summary>
    /// Checks what saving the edits would mean.
    /// </summary>
    /// <returns>
    /// The changes, risks, locks, restart need and the word to be typed.
    /// </returns>
    public FormCheck Check() => new(
        [.. Model.Changes, .. Silent],
        [.. Model.Warnings],
        Rows.Where(r => r.Setting.Warning is not null).ToDictionary(r => r.Field.Id, r => r.Setting.Warning!),
        Rows.Where(r => r.Setting.Reason is not null).ToDictionary(r => r.Field.Id, r => r.Setting.Reason!),
        new Dictionary<string, string>(errors),
        Model.NeedsRestart,
        Model.RiskNeedsTyping ? Model.ConfirmWord : null);

    /// <summary>
    /// Builds the changed fields as history lines whose old value is the saved value; secrets carry no values.
    /// </summary>
    /// <param name="time">The time of the save.</param>
    /// <param name="source">The origin of the change, cli or web.</param>
    /// <param name="only">The settings to restrict the lines to, which leaves out all other settings, or null for all.</param>
    /// <returns>
    /// One line per changed field.
    /// </returns>
    public IReadOnlyList<SettingChange> History(DateTimeOffset time, string source, IReadOnlyCollection<ISettingValue>? only = null) =>
        [.. Rows.Where(r => r.Setting.Changed && only?.Contains(r.Setting) != false).Select(r => new SettingChange
        {
            Time = time,
            Area = Area,
            World = Scoped(r.Field, r.Setting).PerWorld ? Target : null,
            Id = r.Field.Id,
            Label = r.Field.Label,
            Old = r.Field.Secret ? null : r.Saved(),
            New = r.Field.Secret ? null : r.Get(),
            Source = source,
            Secret = r.Field.Secret,
        })];

    /// <summary>
    /// Formats the value of a check field as text.
    /// </summary>
    /// <param name="on">The value of the check field.</param>
    /// <returns>
    /// The text true or false.
    /// </returns>
    protected static string Text(bool on) => on ? "true" : "false";

    /// <summary>
    /// Adds the per-world information to a field.
    /// </summary>
    /// <param name="field">The field to extend.</param>
    /// <param name="setting">The setting of the field.</param>
    /// <returns>
    /// The same field, or a copy with the per-world parts filled in.
    /// </returns>
    protected virtual FormField Scoped(FormField field, ISettingValue setting) => field;

    /// <summary>
    /// Starts a tile; the fields added next belong to it.
    /// </summary>
    /// <param name="id">The group id.</param>
    /// <param name="title">The heading.</param>
    /// <param name="note">The line under the heading.</param>
    protected void Begin(string id, string title, string? note = null)
    {
        group = id;
        groups.Add(new FormGroup(id, title, note));
    }

    /// <summary>
    /// Adds a setting as a field.
    /// </summary>
    /// <typeparam name="T">The setting type.</typeparam>
    /// <param name="setting">The setting to add.</param>
    /// <param name="id">The field id.</param>
    /// <param name="kind">The kind of field: check, number, choice or text.</param>
    /// <param name="get">The function that returns the value as text.</param>
    /// <param name="saved">The function that returns the saved value as text.</param>
    /// <param name="set">The function that takes the value as text.</param>
    /// <param name="lockReason">The fixed lock reason, or null when there is none.</param>
    /// <param name="needs">The check field that has to be on, with the reason.</param>
    /// <param name="limits">The number bounds.</param>
    /// <param name="options">The choice options.</param>
    /// <param name="secret">True when the text is hidden; otherwise, false.</param>
    /// <returns>
    /// The same setting.
    /// </returns>
    protected T Put<T>(T setting, string id, string kind, Func<string> get, Func<string> saved, Action<string> set, string? lockReason = null, (string Id, string Reason)? needs = null, NumberSetting? limits = null, string[]? options = null, bool secret = false)
        where T : ISettingValue
    {
        Model.Add(setting);

        var field = new FormField
        {
            Id = id,
            Group = group,
            Kind = kind,
            Label = setting.Label,
            Value = string.Empty,
            Note = setting.Note,
            Under = needs?.Id.Split('=')[0],
            Min = limits?.Min,
            Max = limits?.Max,
            Options = options,
            Secret = secret,
        };
        Rows.Add(new FormRow(field, setting, get, saved, set, () => setting.LockWhen?.Invoke() ?? lockReason));
        setting.Gate = () => lockReason ?? Unmet(needs);
        return setting;
    }

    /// <summary>
    /// Adds a checkbox field for a boolean setting, locked with the given reason if any.
    /// </summary>
    /// <param name="id">The field id.</param>
    /// <param name="s">The setting.</param>
    /// <param name="lockReason">The fixed lock reason, or null when there is none.</param>
    /// <param name="needs">The check field that has to be on.</param>
    /// <returns>
    /// The same setting.
    /// </returns>
    protected Setting<bool> AddCheck(string id, Setting<bool> s, string? lockReason = null, (string Id, string Reason)? needs = null) =>
        Put(s, id, "check", () => Text(s.Value), () => Text(s.Original), v => s.Value = v == "true", lockReason, needs);

    /// <summary>
    /// Adds a number field with bounds.
    /// </summary>
    /// <param name="id">The field id.</param>
    /// <param name="s">The setting.</param>
    /// <param name="lockReason">The fixed lock reason, or null when there is none.</param>
    /// <param name="needs">The check field that has to be on.</param>
    /// <returns>
    /// The same setting.
    /// </returns>
    protected NumberSetting AddNumber(string id, NumberSetting s, string? lockReason = null, (string Id, string Reason)? needs = null) =>
        Put(s, id, "number", () => s.Value.ToString(CultureInfo.InvariantCulture), () => s.Original.ToString(CultureInfo.InvariantCulture), v => s.Value = int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n) ? n : s.Value, lockReason, needs, limits: s);

    /// <summary>
    /// Adds a field that offers one of a few options.
    /// </summary>
    /// <param name="id">The field id.</param>
    /// <param name="s">The setting.</param>
    /// <param name="lockReason">The fixed lock reason, or null when there is none.</param>
    /// <param name="needs">The check field that has to be on.</param>
    /// <returns>
    /// The same setting.
    /// </returns>
    protected ChoiceSetting<string> AddChoice(string id, ChoiceSetting<string> s, string? lockReason = null, (string Id, string Reason)? needs = null) =>
        Put(s, id, "choice", () => s.Show(s.Value), () => s.Show(s.Original), v => s.Value = s.Options.FirstOrDefault(o => s.Show(o).Equals(v, StringComparison.OrdinalIgnoreCase)) ?? s.Value, lockReason, needs, options: [.. s.Options.Select(s.Show)]);

    /// <summary>
    /// Adds a free text field for a string setting, locked with the given reason if any.
    /// </summary>
    /// <param name="id">The field id.</param>
    /// <param name="s">The setting.</param>
    /// <param name="lockReason">The fixed lock reason, or null when there is none.</param>
    /// <param name="needs">The check field that has to be on.</param>
    /// <param name="secret">True when the text is hidden while typing; otherwise, false.</param>
    /// <returns>
    /// The same setting.
    /// </returns>
    protected Setting<string> AddText(string id, Setting<string> s, string? lockReason = null, (string Id, string Reason)? needs = null, bool secret = false) =>
        Put(s, id, "text", () => s.Value, () => s.Original, v => s.Value = v, lockReason, needs, secret: secret);

    // the reason while the switch a field needs is not what it wants: "id" = on, "id=value", "id=!value"
    private string? Unmet((string Id, string Reason)? needs)
    {
        if (needs is not { } n)
        {
            return null;
        }

        var eq = n.Id.IndexOf('=', StringComparison.Ordinal);
        var id = eq < 0 ? n.Id : n.Id[..eq];
        var want = eq < 0 ? "true" : n.Id[(eq + 1)..];
        var value = Rows.FirstOrDefault(r => r.Field.Id == id)?.Get();
        var met = want.StartsWith('!') ? value != want[1..] : value == want;
        return met ? null : n.Reason;
    }
}
