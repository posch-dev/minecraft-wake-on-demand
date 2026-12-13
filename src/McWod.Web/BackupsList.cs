using McWod.App.Dashboard;
using McWod.App.Settings;
using McWod.Worlds.Admin;

namespace McWod.Web;

/// <summary>
/// Answer of GET /api/backups/list: status lines, every backup one can restore and what is locked.
/// </summary>
/// <param name="Status">The last check and last backup status lines.</param>
/// <param name="StatusAt">The time of each status line, or null when a line has none; the web shows it in the device format.</param>
/// <param name="Backups">The world and automatic backups, newest first.</param>
/// <param name="Worlds">The worlds that can be the target of an automatic backup.</param>
/// <param name="Locks">The reason for each locked action (restore), keyed by action name; a missing action is possible.</param>
/// <param name="Error">Why something could not be read, or null when everything was read.</param>
/// <param name="PcAsleep">True when the server PC is suspended and nothing was read; otherwise, false.</param>
internal sealed record BackupsList(Line[] Status, DateTimeOffset?[] StatusAt, RestoreChoice[] Backups, string[] Worlds, Dictionary<string, string> Locks, string? Error, bool PcAsleep);
