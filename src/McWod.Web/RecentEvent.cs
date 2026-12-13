using McWod.Core.Dashboard;

namespace McWod.Web;

/// <summary>
/// Represents one line of the recent list.
/// </summary>
/// <param name="Time">The time the event happened.</param>
/// <param name="Event">The event name, like wake_started.</param>
/// <param name="Text">The readable line describing the event.</param>
/// <param name="Tone">The colour meaning of the event.</param>
internal sealed record RecentEvent(DateTimeOffset Time, string Event, string Text, Tone Tone);
