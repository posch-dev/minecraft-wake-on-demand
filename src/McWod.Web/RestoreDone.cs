namespace McWod.Web;

/// <summary>
/// Represents restore_done on the live stream, which tells how a restore ended.
/// </summary>
/// <param name="Ok">True when the backup was restored; otherwise, false.</param>
/// <param name="Text">A text saying what happened or why it did not.</param>
internal sealed record RestoreDone(bool Ok, string Text);
