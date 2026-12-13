using McWod.App.Control;

namespace McWod.App.Commands;

/// <summary>
/// Implements <c>mcwod status</c>, <c>wake</c>, <c>stop</c> and <c>sleep</c> through the control socket.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public static class ControlCommand
{
    /// <summary>
    /// Sends the status, wake, stop or sleep command over the control socket and prints the answer.
    /// </summary>
    /// <param name="cmd">The command word.</param>
    /// <returns>
    /// A task with the exit code, where 1 means refused or watcher not running.
    /// </returns>
    public static async Task<int> RunAsync(string cmd)
    {
        var socket = ControlServer.ClientSocketPath(ConfigPaths.TryConfig()?.Control.Socket ?? string.Empty);
        try
        {
            // wake waits for the whole boot
            var reply = await ControlClient.SendAsync(socket, cmd, TimeSpan.FromMinutes(cmd == "status" ? 0.1 : 10)).ConfigureAwait(false);
            var r = reply as StatusReply ?? new StatusReply { Error = reply.Error };
            Console.WriteLine($"{r.Server}: {r.State}{(r.Version is null ? string.Empty : ", " + r.Version)}");
            if (r.Players is { Length: > 0 })
            {
                Console.WriteLine("players: " + string.Join(", ", r.Players));
            }

            if (r.Failures > 0 || r.CooldownSeconds > 0)
            {
                Console.WriteLine($"boot failures: {r.Failures}, cooldown {r.CooldownSeconds}s");
            }

            if (!r.Ok)
            {
                await Console.Error.WriteLineAsync($"{cmd}: {r.Error}").ConfigureAwait(false);
                return 1;
            }

            return 0;
        }
        catch (IOException e)
        {
            await Console.Error.WriteLineAsync($"McWOD is not running or not reachable at {socket}: {e.Message}").ConfigureAwait(false);
            return 1;
        }
    }
}
