using System.Globalization;
using McWod.App.Control;
using McWod.Worlds.Admin;

namespace McWod.App.Settings;

/// <summary>
/// Settings form for the Minecraft server covering type, version, RAM, properties and gameplay rules.
/// </summary>
public sealed partial class ServerForm : SettingsForm
{
    private static readonly string[] Types = ["VANILLA", "PAPER", "FABRIC", "FORGE"];
    private readonly IReadOnlyDictionary<string, string> props;
    private readonly List<(string Key, ISettingValue[] Settings, Func<string[]> Words)> writes = [];
    private readonly bool compose;
    private readonly bool supported;
    private readonly string versionText;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServerForm"/> class. It builds the form from what the server reported.
    /// </summary>
    /// <param name="props">The result of the props call.</param>
    /// <param name="status">The latest status, or null when unknown.</param>
    /// <param name="rules">The result of the gameplay call, or null when it could not be read.</param>
    /// <param name="rulesError">The reason the rules could not be read, set when <paramref name="rules"/> is null.</param>
    /// <param name="worlds">The result of the world-settings call, or null when there is none; with only one world the fields are just the server's.</param>
    /// <param name="target">The world to edit, or null for the selected one.</param>
    public ServerForm(IReadOnlyDictionary<string, string> props, StatusReply? status, IReadOnlyDictionary<string, string>? rules, string? rulesError = null, WorldSettingsReply? worlds = null, string? target = null)
    {
        if (worlds is { Worlds.Length: > 1 })
        {
            this.worlds = worlds;
            Target = target ?? worlds.Current;
            other = w => new ServerForm(props, status, rules, rulesError, worlds, w);
            props = For(Target, props);
            rules = rules is null ? null : For(Target, rules);
        }

        this.props = props;
        RulesError = rulesError;
        Status = status;
        compose = ServerProps.IsCompose(props);
        supported = ServerProps.Supported(props, status?.Version);
        versionText = ServerProps.VersionText(props, status?.Version);
        World = worlds?.Current ?? props.GetValueOrDefault("level-name", "world");
        Model.ConfirmWord = World;
        BuildContainer();
        BuildSecurity();
        BuildAdmin();
        BuildPerformance();
        BuildTechnical();
        BuildGameplay(rules);
        NoRestartForOthers();
    }

    /// <inheritdoc/>
    public override string Area => "server";

    /// <summary>
    /// Gets the world the form currently edits.
    /// </summary>
    public string World { get; }

    /// <summary>
    /// Gets or sets the latest status. The caller keeps it current so that the running-change lock and the rules note follow the server.
    /// </summary>
    public StatusReply? Status { get; set; }

    /// <summary>
    /// Gets a value indicating whether the server is online.
    /// </summary>
    public bool Running => Status?.State == "online";

    /// <summary>
    /// Gets the reason most settings are missing in the web. Null means the version has them.
    /// </summary>
    public string? VersionNote => supported ? null : $"Minecraft {versionText} only has these settings here, more {Locks.FromProps}.";

    /// <summary>
    /// Gets the reason the gameplay rules could not be read. Null means they were read.
    /// </summary>
    public string? RulesError { get; }

    /// <summary>
    /// Gets the line shown under the Gameplay heading.
    /// </summary>
    public string RulesNote => RulesError is not null ? $"Could not read the rules: {RulesError}" : Elsewhere ? $"Rules are set when {Target} runs." : Running ? "Rules are set right away." : "Server is asleep: rules are set at the next start.";

    // type, version, ram and chat reports live in .env
    private string? NeedsCompose => compose ? null : Locks.NeedsCompose;

    /// <summary>
    /// Lists the changed settings together with the control command that writes each, in the order they must run.
    /// </summary>
    /// <returns>
    /// One entry per command with its settings and command words.
    /// </returns>
    public IReadOnlyList<(ISettingValue[] Settings, string[] Words)> Pending() =>
        [.. writes.Where(w => resets.Contains(w.Key) || w.Settings.Any(s => s.Changed)).Select(w => (w.Settings, resets.Contains(w.Key) ? ["gameplay-reset", w.Key, Target!] : w.Words()))];

    private static string Capitalize(string s) => char.ToUpperInvariant(s[0]) + s[1..].ToLowerInvariant();

    // fixed lock first (version, backend), a dependency on another field is separate
    private string? Why(string? and = null) => supported ? and : Locks.FromProps;

    // type and version are one background change at a time, and not on top of a backup
    private string? Busy() => compose ? Locks.Idle(Status) : null;

    private void Map(string key, Func<string[]> words, params ISettingValue[] settings) => writes.Add((key, settings, words));

    // one value for the whole server, or for the edited world
    private string[] Words(string key, string value) => Target is not null && Gameplay.WorldKeys.Contains(key) ? ["gameplay-set", key, value, Target] : ["props-set", key, value];
}
