namespace McWod.App.Settings;

/// <summary>
/// Result of checking a set of edits, holding everything the save question needs to know.
/// </summary>
/// <param name="Changes">The lines describing each change.</param>
/// <param name="Warnings">The risk texts of the changed dangerous settings.</param>
/// <param name="FieldWarnings">The risk text per field id, for the warning marks.</param>
/// <param name="Locks">The lock reason per field id with the edits applied; a missing id means free.</param>
/// <param name="Errors">The allowed range per number field id whose edit is out of range, which makes saving wait.</param>
/// <param name="Restart">True when a change needs a server restart; otherwise, false.</param>
/// <param name="Typed">The world name to type before saving, or null when not needed.</param>
/// <param name="BackupNote">The backup hint with the last backup, or null when no backup is advised.</param>
/// <param name="Addons">True when a warning is about plugins and mods that will not load and saving needs a yes to it; otherwise, false.</param>
public sealed record FormCheck(string[] Changes, string[] Warnings, Dictionary<string, string> FieldWarnings, Dictionary<string, string> Locks, Dictionary<string, string> Errors, bool Restart, string? Typed, string? BackupNote = null, bool Addons = false);
