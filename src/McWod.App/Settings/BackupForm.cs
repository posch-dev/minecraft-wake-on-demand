using System.Globalization;
using McWod.Core.Config;
using McWod.Minecraft.MinecraftProtocol;
using McWod.Worlds.Admin;

namespace McWod.App.Settings;

/// <summary>
/// Settings form for the automatic backups; its values are saved through backup-set, except wait-for-backup, which goes into config.yml.
/// </summary>
public sealed class BackupForm : SettingsForm
{
    private const string Off = "automatic backups are off";
    private readonly List<(string Key, ISettingValue Setting, Func<string> Wire)> wrapper = [];

    /// <summary>
    /// Initializes a new instance of the <see cref="BackupForm"/> class. It builds the form rows from the saved values.
    /// </summary>
    /// <param name="s">The settings from the wrapper.</param>
    /// <param name="sleep">The sleep part of config.yml.</param>
    public BackupForm(BackupSettings s, SleepConfig sleep)
    {
        Begin("auto", "Automatic");
        var on = AddCheck("enabled", new Setting<bool>("Automatic backups", s.Enabled));
        Track("enabled", on, () => Onoff(on.Value));
        Number("interval-hours", new NumberSetting("Every (hours)", s.IntervalHours, 1, 720));
        Number("keep-days", new NumberSetting("Keep for (days)", s.KeepDays, 0, 3650) { Note = "0 = forever" });
        Number("keep-count", new NumberSetting("Keep newest (count)", s.KeepCount, 0, 999) { Note = "0 = all" });
        Check("only-if-played", new Setting<bool>("Only when played", s.OnlyIfPlayed) { Note = "wait for a player before the next one" });
        Check("on-sleep", new Setting<bool>("Before sleeping", s.OnSleep) { Note = "if the world changed" });
        var excludes = AddText("exclude", new Setting<string>("Left out", s.Excludes) { Note = "comma list of folders or patterns" }, needs: ("enabled", Off));
        Track("exclude", excludes, () => excludes.Value.Trim());
        WaitForBackup = AddCheck("sleep-backup", new Setting<bool>("Wait for backup first", sleep.WaitForBackup) { Note = "suspend only after the backup" }, sleep.Enabled ? null : "turn auto sleep on");
    }

    /// <inheritdoc/>
    public override string Area => "backups";

    /// <summary>
    /// Gets the wait-for-backup value, which is saved into config.yml.
    /// </summary>
    public Setting<bool> WaitForBackup { get; }

    /// <summary>
    /// Builds the backup-set calls for the changed rows, with zero values last because the wrapper refuses both keep settings at zero halfway through.
    /// </summary>
    /// <returns>
    /// One entry per call with the settings it writes and the command words.
    /// </returns>
    public IReadOnlyList<(ISettingValue[] Settings, string[] Words)> Pending() =>
        [.. BackupWrites.Ordered(wrapper.Where(w => w.Setting.Changed).Select(w => (w.Key, w.Wire()))).Select(w => (new[] { wrapper.Find(x => x.Key == w.Key).Setting }, new[] { "backup-set", w.Key, w.Value }))];

    private static string Onoff(bool on) => on ? "on" : "off";

    private void Track(string key, ISettingValue setting, Func<string> wire) => wrapper.Add((key, setting, wire));

    private void Number(string key, NumberSetting s)
    {
        AddNumber(key, s, needs: ("enabled", Off));
        Track(key, s, () => s.Value.ToString(CultureInfo.InvariantCulture));
    }

    private void Check(string key, Setting<bool> s)
    {
        AddCheck(key, s, needs: ("enabled", Off));
        Track(key, s, () => Onoff(s.Value));
    }
}
