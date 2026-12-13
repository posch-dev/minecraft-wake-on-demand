namespace McWod.App.Control;

/// <summary>
/// Detects who starts McWOD again after it exits on purpose (restart-mcwod).
/// </summary>
public static class Supervisor
{
    /// <summary>
    /// Gets the exit code of a wanted restart (EX_TEMPFAIL), which also restarts under on-failure policies.
    /// </summary>
    public const int RestartExitCode = 75;

    /// <summary>
    /// Returns whether McWOD runs under systemd or in a container, since both restart it on exit (Restart=always, unless-stopped).
    /// </summary>
    /// <param name="env">A function that looks up an environment variable.</param>
    /// <param name="exists">A function that checks whether a file exists.</param>
    /// <returns>
    /// True when something will start it again; otherwise, false.
    /// </returns>
    public static bool Present(Func<string, string?> env, Func<string, bool> exists) =>
        env("INVOCATION_ID") is { Length: > 0 } || exists("/.dockerenv") || exists("/run/.containerenv");
}
