namespace McWod.App.Settings;

/// <summary>
/// A form field together with its setting and the functions to read and write its value as text.
/// </summary>
/// <param name="Field">The field as the web gets it.</param>
/// <param name="Setting">The setting with the value, rules and risk.</param>
/// <param name="Get">The function that returns the current value as text.</param>
/// <param name="Saved">The function that returns the saved value as text.</param>
/// <param name="Set">The function that takes a value as text and ignores junk.</param>
/// <param name="Lock">The reason it must not be saved now (server state, version or backend), or null when it is free; a switch that is off is not included.</param>
internal sealed record FormRow(FormField Field, ISettingValue Setting, Func<string> Get, Func<string> Saved, Action<string> Set, Func<string?> Lock);
