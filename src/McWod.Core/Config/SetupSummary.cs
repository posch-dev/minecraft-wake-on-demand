namespace McWod.Core.Config;

/// <summary>
/// Builds the text printed as the last line after the setup has finished.
/// </summary>
public static class SetupSummary
{
    /// <summary>
    /// Last setup step: what gets saved, one line per topic.
    /// </summary>
    /// <param name="d">The answers given in the setup.</param>
    /// <param name="file">The shortened path of the config file.</param>
    /// <param name="access">The result of the SSH step, or null when the step was not run.</param>
    /// <returns>
    /// The summary lines, aligned.
    /// </returns>
    public static IReadOnlyList<string> Lines(ConfigDraft d, string file, string? access) =>
    [
        $"Server PC    {d.Ip.Trim()} ({d.Mac.Trim()})",
        $"Sign-in      {d.SshUser.Trim()}, {access ?? "McWOD access not set up"}",
        $"Auto-sleep   {(d.SleepEnabled ? $"after {d.SleepIdleMinutes} minutes without players" : "off")}",
        $"DuckDNS      {(d.DuckDnsEnabled ? $"{d.DuckDnsDomain.Trim()}.duckdns.org" : "off")}",
        $"Auto Update  {(d.UpdateAuto ? "on" : "off")}",
        string.Empty,
        $"Saves to     {file}",
    ];
}
