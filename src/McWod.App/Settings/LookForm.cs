using McWod.Core.Config;
using McWod.Core.Look;
using McWod.Minecraft.Look;
using McWod.Worlds.Admin;

namespace McWod.App.Settings;

/// <summary>
/// Settings form for the badge and the MOTD; the icon file itself is not a field.
/// </summary>
public sealed class LookForm : SettingsForm
{
    private readonly List<(ISettingValue Setting, Action<McWodConfig> Write)> writes = [];
    private readonly Setting<string> source;
    private readonly Setting<string> badge;
    private readonly Setting<bool> dot;
    private readonly Setting<string> corner;
    private readonly Setting<string> mode;
    private readonly Setting<string> online;
    private readonly Setting<string> asleep;
    private readonly Setting<string> waking;
    private readonly WorldLook? store;
    private readonly LookForm? standard;
    private readonly McWodConfig config;

    /// <summary>
    /// Initializes a new instance of the <see cref="LookForm"/> class. It takes the per-world store that the web holds.
    /// </summary>
    /// <param name="cfg">The config as it is in the file.</param>
    /// <param name="store">The values that the worlds have of their own.</param>
    /// <param name="target">The world to edit, or null for the standard.</param>
    public LookForm(McWodConfig cfg, Look.LookStore store, string? target = null)
        : this(cfg, store.Inner, target)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LookForm"/> class. It builds the form rows from the saved config.
    /// </summary>
    /// <param name="cfg">The config as it is in the file.</param>
    /// <param name="store">The values that the worlds have of their own, or null when there is one look for the whole server (config.yml).</param>
    /// <param name="target">The world to edit, whose own value is shown over the standard.</param>
    public LookForm(McWodConfig cfg, WorldLook? store = null, string? target = null)
    {
        config = cfg;
        this.store = store;
        Target = store is null ? null : target;
        var world = Target;
        standard = world is null ? null : new LookForm(cfg);
        var s = cfg.Servers[0];
        var (look, motd) = world is null ? (s.Look, s.Motd) : (s.Look.With(k => store!.Own(world, k)), s.Motd.With(k => store!.Own(world, k)));
        const string PerState = "same MOTD in every state";

        Begin("icon-source", "Server list icon");
        source = Bind(AddChoice("icon-source", new ChoiceSetting<string>("Icon", look.EffectiveIconSource(), LookConfig.IconSources) { Note = "world: the item of the active world" }), (c, v) => c.Servers[0].Look.IconSource = v);

        Begin("badge", "Server look");
        badge = Bind(AddChoice("badge", new ChoiceSetting<string>("Badge style", s.Look.Badge, LookConfig.Badges) { Note = "symbols: Z asleep, ! waking; dots: red, yellow, green" }), (c, v) => c.Servers[0].Look.Badge = v);
        corner = Bind(AddChoice("badge-corner", new ChoiceSetting<string>("Badge corner", s.Look.BadgeCorner, LookConfig.Corners), needs: ("badge=!none", "pick a badge style")), (c, v) => c.Servers[0].Look.BadgeCorner = v);
        dot = Bind(AddCheck("badge-dot", new Setting<bool>("Green dot when online", s.Look.BadgeOnlineDot), needs: ("badge=dots", "set the badge style to dots")), (c, v) => c.Servers[0].Look.BadgeOnlineDot = v);

        mode = Bind(AddChoice("motd-mode", new ChoiceSetting<string>("MOTD", s.Look.MotdMode, LookConfig.MotdModes) { Note = "same: online text in every state" }), (c, v) => c.Servers[0].Look.MotdMode = v);
        online = Bind(AddText("motd-online", new Setting<string>("MOTD online", LegacyText.FromJson(motd.Online)) { Note = "§7 grey, §#RRGGBB hex, \\n new line, {world} world name" }), (c, v) => c.Servers[0].Motd.Online = LegacyText.ToJson(v, c.Servers[0].Motd.Online));
        asleep = Bind(AddText("motd-asleep", new Setting<string>("MOTD asleep", LegacyText.FromJson(motd.Sleeping)), needs: ("motd-mode=per-state", PerState)), (c, v) => c.Servers[0].Motd.Sleeping = LegacyText.ToJson(v, c.Servers[0].Motd.Sleeping));
        waking = Bind(AddText("motd-waking", new Setting<string>("MOTD waking", LegacyText.FromJson(motd.Starting)), needs: ("motd-mode=per-state", PerState)), (c, v) => c.Servers[0].Motd.Starting = LegacyText.ToJson(v, c.Servers[0].Motd.Starting));
    }

    /// <inheritdoc/>
    public override string Area => "look";

    /// <inheritdoc/>
    public override string? Target { get; }

    /// <summary>
    /// Gets the badge settings as they stand now, for rendering icons; the icon path is not part of them.
    /// </summary>
    public LookConfig Look => new() { IconSource = source.Value, Badge = badge.Value, BadgeOnlineDot = dot.Value, BadgeCorner = corner.Value, MotdMode = mode.Value };

    /// <summary>
    /// Gets the MOTD text of a server state as it stands now, with § color codes.
    /// </summary>
    /// <param name="state">The server state.</param>
    /// <returns>
    /// The MOTD text as typed.
    /// </returns>
    public string Motd(IconState state) => Look.MotdFor(state, online.Value, asleep.Value, waking.Value);

    /// <summary>
    /// Writes the changed settings into a config that was read fresh from the file.
    /// </summary>
    /// <param name="config">The config to edit.</param>
    public void Write(McWodConfig config) => writes.Where(w => w.Setting.Changed && (standard is null || !WorldLook.Ids.Contains(Rows.First(r => r.Setting == w.Setting).Field.Id))).ToList().ForEach(w => w.Write(config));

    /// <summary>
    /// Saves the changed fields of the edited world as its own values and drops a value equal to the master value. It must be called after <see cref="SettingsForm.Apply"/>.
    /// </summary>
    public void WriteOwn()
    {
        foreach (var r in Rows.Where(r => standard is not null && r.Setting.Changed && WorldLook.Ids.Contains(r.Field.Id)))
        {
            var text = r.Get();
            var json = Json(r.Field.Id, text);

            // an uploaded icon makes the source custom, so "default" must be kept even when the standard says it too
            var same = text == standard!.TextOf(r.Field.Id) && !(r.Field.Id == "icon-source" && store!.Own(Target!, "icon") is not null);
            store!.Set(Target!, r.Field.Id, same ? null : json ?? text);
        }
    }

    /// <inheritdoc/>
    protected override FormField Scoped(FormField field, ISettingValue setting)
    {
        if (Target is null || !WorldLook.Ids.Contains(field.Id))
        {
            return field;
        }

        field = field with { PerWorld = true };
        return field with { Own = store!.Own(Target, field.Id) is not null, Master = standard!.TextOf(field.Id) };
    }

    private string TextOf(string id) => Rows.First(r => r.Field.Id == id).Get();

    // motd texts are saved as chat JSON; the config's own text keeps its formatting when it is not touched
    private string? Json(string id, string text) => id switch
    {
        "motd-online" => LegacyText.ToJson(text, config.Servers[0].Motd.Online),
        "motd-asleep" => LegacyText.ToJson(text, config.Servers[0].Motd.Sleeping),
        "motd-waking" => LegacyText.ToJson(text, config.Servers[0].Motd.Starting),
        _ => null,
    };

    private Setting<TValue> Bind<TValue>(Setting<TValue> setting, Action<McWodConfig, TValue> write)
    {
        writes.Add((setting, c => write(c, setting.Value)));
        return setting;
    }
}
