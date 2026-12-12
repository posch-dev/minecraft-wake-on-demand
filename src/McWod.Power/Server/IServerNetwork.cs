using McWod.Minecraft.Server;

namespace McWod.Power.Server;

/// <summary>
/// Network side of waking: WoL, SSH port probe and Minecraft status ping; replaced by a fake in tests.
/// </summary>
public interface IServerNetwork
{
    /// <summary>
    /// Sends the WoL magic packet to the server PC.
    /// </summary>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task that completes once the packet is sent; there is no reply to wait for.
    /// </returns>
    Task SendWakeAsync(CancellationToken ct = default);

    /// <summary>
    /// Checks whether the PC is up by probing its SSH port.
    /// </summary>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task with true when the SSH port accepted a connection; otherwise, false when it refused or timed out.
    /// </returns>
    Task<bool> IsHostUpAsync(CancellationToken ct = default);

    /// <summary>
    /// Pings Minecraft and reads its version; an open port alone is not enough.
    /// </summary>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task with the version from the answer, or null when there was no valid answer.
    /// </returns>
    Task<ServerVersion?> PingStatusAsync(CancellationToken ct = default);

    /// <summary>
    /// Pings Minecraft and returns the raw status JSON, used to answer server-list pings.
    /// </summary>
    /// <param name="ct">The token that aborts the call early.</param>
    /// <returns>
    /// A task with the JSON as the server sent it, or null when there was no valid answer.
    /// </returns>
    Task<string?> FetchStatusJsonAsync(CancellationToken ct = default);
}
