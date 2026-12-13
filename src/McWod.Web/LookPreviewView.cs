namespace McWod.Web;

/// <summary>
/// Answer of POST /api/look/preview: what the server list shows for the edits, with icons coming from /api/look/icon/{state}.
/// </summary>
/// <param name="Base">The base icon state: custom, default, none (nothing to show yet) or broken (the set file is unreadable).</param>
/// <param name="Version">A value that changes when the base icon file does, used in the image URLs.</param>
/// <param name="Asleep">The MOTD lines shown while the server is asleep.</param>
/// <param name="Waking">The MOTD lines shown while the server is waking.</param>
/// <param name="Online">The MOTD lines shown while the server is online.</param>
/// <param name="OwnAsleep">True when a saved picture of its own exists for asleep; otherwise, false.</param>
/// <param name="OwnWaking">True when a saved picture of its own exists for waking; otherwise, false.</param>
internal sealed record LookPreviewView(string Base, string Version, MotdRun[][] Asleep, MotdRun[][] Waking, MotdRun[][] Online, bool OwnAsleep, bool OwnWaking);
