using Microsoft.Extensions.Logging;

namespace McWod.Remote.Ssh;

/// <summary>
/// Brings the wrapper script on the server PC to the version of this program before a start. It never keeps the server from starting.
/// </summary>
/// <param name="ssh">The SSH runner that logs in with the key.</param>
/// <param name="version">The McWOD version; 0.0.0 marks a dev build, which never updates the wrapper.</param>
/// <param name="log">The logger.</param>
public sealed partial class WrapperSync(ISshRunner ssh, string version, ILogger log)
{
    /// <summary>
    /// Gets what went wrong last time or what the user has to know, null = fine.
    /// </summary>
    public string? Problem { get; private set; }

    /// <summary>
    /// Asks the wrapper for its version and runs its self-update when it is older. Failures are only recorded in Problem and the log.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task that completes when the wrapper is up to date and the start may go on.
    /// </returns>
    public async Task RunAsync(CancellationToken ct = default)
    {
        if (!Parse(version, out var want) || want == new Version(0, 0, 0))
        {
            return;
        }

        try
        {
            var r = await ssh.RunAsync("version", TimeSpan.FromSeconds(20), ct).ConfigureAwait(false);
            if (r.ExitCode != 0)
            {
                Fail(Clean(r.Output) == "unknown command" ? "the McWOD script on the server PC is too old to renew itself, run mcwod setup once" : Clean(r.Output));
                return;
            }

            if (Parse(r.Output.Trim(), out var have) && have >= want)
            {
                Problem = null;
                return;
            }

            // downloads from GitHub on the server PC, a slow line needs a while
            var u = await ssh.RunAsync("self-update " + version, TimeSpan.FromMinutes(3), ct).ConfigureAwait(false);
            if (u.ExitCode != 0)
            {
                Fail("script update to " + version + " failed: " + Clean(u.Output) + ", the old one stays, next try at the next wake");
                return;
            }

            LogUpdated(log, version);
            var kept = u.Output.Split('\n').FirstOrDefault(l => l.StartsWith("compose kept", StringComparison.Ordinal));
            Problem = kept is null ? null : kept["compose kept: ".Length..];
            if (Problem is not null)
            {
                LogProblem(log, Problem);
            }
        }
        catch (SshFailedException e)
        {
            Fail("script update check failed: " + e.Message);
        }
    }

    private static bool Parse(string s, out Version v) => System.Version.TryParse(s, out v!) && v.Build >= 0;

    private static string Clean(string output) => (output.StartsWith("mcwod: ", StringComparison.Ordinal) ? output[7..] : output).Trim();

    [LoggerMessage(Level = LogLevel.Information, Message = "script on the server PC renewed to {Version}")]
    private static partial void LogUpdated(ILogger logger, string version);

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Problem}")]
    private static partial void LogProblem(ILogger logger, string problem);

    private void Fail(string problem)
    {
        Problem = problem;
        LogProblem(log, problem);
    }
}
