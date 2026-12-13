using McWod.App.Settings;

namespace McWod.Web;

/// <summary>
/// Answers GET /api/server with the form to draw.
/// </summary>
/// <param name="Ready">True when the server's settings could be read; otherwise, false.</param>
/// <param name="Note">The reason when not ready, otherwise a line shown under the settings, or null for none.</param>
/// <param name="World">The active world.</param>
/// <param name="Running">True when the server is online, so a restart can be offered; otherwise, false.</param>
/// <param name="Groups">The tiles of the form.</param>
/// <param name="Fields">The rows in display order.</param>
/// <param name="Target">The world the per-world fields are for, or null when there is only one world and nothing to pick.</param>
internal sealed record ServerView(bool Ready, string? Note, string World, bool Running, FormGroup[] Groups, FormField[] Fields, string? Target = null);
