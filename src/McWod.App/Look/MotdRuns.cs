using System.Globalization;
using McWod.App.Dashboard;
using McWod.Look;
using McWod.Minecraft.Look;

namespace McWod.App.Look;

/// <summary>
/// Cuts text into styled pieces for the web, with a MOTD variant that fills variables and a console variant that cuts log lines.
/// </summary>
public static class MotdRuns
{
    /// <summary>
    /// Cuts a typed MOTD into lines of styled pieces, with unset colours falling back to the chat default grey.
    /// </summary>
    /// <param name="text">The typed MOTD text.</param>
    /// <param name="values">The MOTD variable names with their text.</param>
    /// <returns>
    /// The lines of styled runs.
    /// </returns>
    public static StyledRun[][] Motd(string text, IReadOnlyDictionary<string, string> values) =>
        [.. LegacyText.Lines(MotdVariables.FillText(text, values)).Select(l => l.Select(r => new StyledRun(r.Text, Hex(r.Color) ?? "#aaaaaa", r.Format)).ToArray())];

    /// <summary>
    /// Cuts console lines into lines of styled pieces, leaving unset colours empty for the page to decide.
    /// </summary>
    /// <param name="lines">The console log lines.</param>
    /// <returns>
    /// The lines of styled runs.
    /// </returns>
    public static StyledRun[][] Console(IEnumerable<string> lines) =>
        [.. lines.Select(l => ConsoleText.Runs(l).Select(r => new StyledRun(r.Text, Hex(r.Color) ?? string.Empty, r.Format)).ToArray())];

    private static string? Hex(string? color) => LegacyText.Rgb(color) is { } rgb ? "#" + rgb.ToString("x6", CultureInfo.InvariantCulture) : null;
}
