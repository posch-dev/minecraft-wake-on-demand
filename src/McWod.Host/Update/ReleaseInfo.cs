namespace McWod.Host.Update;

/// <summary>
/// The latest release as GitHub reports it.
/// </summary>
/// <param name="Version">The version number without the leading v, such as 1.2.3.</param>
/// <param name="Published">The publication time from published_at, or null when it is not given.</param>
/// <param name="Url">The address of the page that lists the changes.</param>
public sealed record ReleaseInfo(string Version, DateTimeOffset? Published, string Url);
