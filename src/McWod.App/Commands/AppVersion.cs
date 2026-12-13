using System.Reflection;

namespace McWod.App.Commands;

/// <summary>
/// Provides the version of McWOD, the same for every part of the build.
/// </summary>
public static class AppVersion
{
    /// <summary>
    /// Returns the version from the assembly, without the +commit part.
    /// </summary>
    /// <returns>
    /// The version text, such as 0.1.0.
    /// </returns>
    public static string Get() =>
        (typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0").Split('+')[0];
}
