using McWod.App.Control;

namespace McWod.Web;

/// <summary>
/// Runs a control command with its arguments and returns the reply of the control server.
/// </summary>
/// <param name="cmd">The name of the control command, or null when none is given.</param>
/// <param name="args">The arguments of the command.</param>
/// <param name="ct">The token that cancels the command.</param>
/// <returns>
/// A task with the reply of the control server.
/// </returns>
public delegate Task<ControlResponse> ControlHandler(string? cmd, string[] args, CancellationToken ct);
