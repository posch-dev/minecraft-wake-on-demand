namespace McWod.Host.Update;

/// <summary>
/// Decides when an update may start by itself, based on the release age, the running version and whether players are online.
/// </summary>
public static class AutoUpdate
{
    /// <summary>
    /// A release must be this old before it installs itself, a bad one is usually pulled by then.
    /// </summary>
    public static readonly TimeSpan MinAge = TimeSpan.FromDays(2);

    /// <summary>
    /// True = a new major version, never started by itself.
    /// </summary>
    /// <param name="version">The version of the release in the form x.y.z.</param>
    /// <param name="current">The version that is running.</param>
    /// <returns>
    /// True when the major version numbers differ; otherwise, false.
    /// </returns>
    public static bool IsMajor(string version, string current) =>
        Version.TryParse(version, out var v) && Version.TryParse(current.Split('-', '+')[0], out var c) && v.Major != c.Major;

    /// <summary>
    /// Returns whether an automatic update may start now, based on the release, the running version and the settings.
    /// </summary>
    /// <param name="release">The newer release that is available.</param>
    /// <param name="current">The version that is running.</param>
    /// <param name="now">The current time.</param>
    /// <param name="skipped">The version that was rolled back or refused last time, or null when there is none.</param>
    /// <param name="idle">True when nobody plays and nothing is running.</param>
    /// <returns>
    /// True when the update may start now; otherwise, false.
    /// </returns>
    public static bool Ready(ReleaseInfo release, string current, DateTimeOffset now, string? skipped, bool idle) =>
        idle && release.Published is { } p && now - p >= MinAge && !IsMajor(release.Version, current) && release.Version != skipped;
}
