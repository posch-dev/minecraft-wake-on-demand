namespace McWod.Remote.Ssh;

/// <summary>
/// Result of a remote command: exit code and trimmed stdout and stderr.
/// </summary>
/// <param name="ExitCode">The exit status of the remote command.</param>
/// <param name="Output">The combined stdout and stderr of the remote command.</param>
public sealed record SshResult(int ExitCode, string Output);
