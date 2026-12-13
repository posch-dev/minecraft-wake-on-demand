using McWod.App.Settings;

namespace McWod.Web;

/// <summary>
/// Answers GET /api/palette with everything the search can jump to.
/// </summary>
/// <param name="Settings">Every field of every settings page that is ready to read.</param>
/// <param name="Actions">The dashboard actions.</param>
internal sealed record PaletteView(PaletteEntry[] Settings, PaletteAction[] Actions);
