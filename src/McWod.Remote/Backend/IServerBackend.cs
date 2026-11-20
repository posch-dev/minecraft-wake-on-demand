using McWod.Core;

namespace McWod.Remote.Backend;

/// <summary>
/// How McWOD controls the MC server (wrapper picks docker or compose).
/// </summary>
public interface IServerBackend
{
    /// <summary>
    /// Starts the Minecraft container.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task that completes when the server has started, not when it is joinable.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the operation failed.</exception>
    Task StartAsync(CancellationToken ct = default);

    /// <summary>
    /// Stops the Minecraft container.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task that completes when the server has stopped.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the operation failed.</exception>
    Task StopAsync(CancellationToken ct = default);

    /// <summary>
    /// Returns the current state of the Minecraft container.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the status of the server, either running or stopped.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the status query failed or the answer is unknown.</exception>
    Task<ServerStatus> StatusAsync(CancellationToken ct = default);

    /// <summary>
    /// Runs one RCON command in the container and returns its output.
    /// </summary>
    /// <param name="command">The single-line server command, for example "list".</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the reply of the server.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the command failed or is not valid.</exception>
    Task<string> RconAsync(string command, CancellationToken ct = default);

    /// <summary>
    /// Last lines the container printed, for why a start failed.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the text, which is empty when the wrapper cannot say.
    /// </returns>
    Task<string> LogTailAsync(CancellationToken ct = default) => Task.FromResult(string.Empty);

    /// <summary>
    /// Suspends the server PC (sleep mode "suspend").
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task that completes when the server PC has accepted the suspend request.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the operation failed.</exception>
    Task SuspendAsync(CancellationToken ct = default);
}
