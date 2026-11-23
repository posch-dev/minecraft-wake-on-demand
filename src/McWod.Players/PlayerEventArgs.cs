namespace McWod.Players;

/// <summary>
/// Provides the event data for a player joining or leaving the server.
/// </summary>
public sealed class PlayerEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PlayerEventArgs"/> class.
    /// </summary>
    /// <param name="name">The name of the player who joined or left, as the server reported it.</param>
    public PlayerEventArgs(string name) => Name = name;

    /// <summary>
    /// Gets the name of the player who joined or left.
    /// </summary>
    public string Name { get; }
}
