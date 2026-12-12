using McWod.Core;

namespace McWod.Power.Server;

/// <summary>
/// Event data of a server state change: the old and the new state.
/// </summary>
public sealed class ServerStateChangedEventArgs : EventArgs
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ServerStateChangedEventArgs"/> class.
    /// </summary>
    /// <param name="previous">The state before the change.</param>
    /// <param name="current">The state after the change.</param>
    public ServerStateChangedEventArgs(ServerState previous, ServerState current)
    {
        Previous = previous;
        Current = current;
    }

    /// <summary>
    /// Gets the state before the change.
    /// </summary>
    public ServerState Previous { get; }

    /// <summary>
    /// Gets the state after the change.
    /// </summary>
    public ServerState Current { get; }
}
