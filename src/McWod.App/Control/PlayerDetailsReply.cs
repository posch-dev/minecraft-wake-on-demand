using McWod.Players;

namespace McWod.App.Control;

/// <summary>
/// Represents the reply to player-details with colour and ban reason.
/// </summary>
public sealed class PlayerDetailsReply : ControlResponse
{
    /// <summary>
    /// Gets or sets the details, one per known name.
    /// </summary>
    public PlayerDetail[] Details { get; set; } = [];
}
