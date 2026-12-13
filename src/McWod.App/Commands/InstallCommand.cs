using McWod.Host.Install;

namespace McWod.App.Commands;

/// <summary>
/// Implements the <c>mcwod install</c> command.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public static class InstallCommand
{
    /// <summary>
    /// Copies this binary to /opt/mcwod and sets up the service user and the service, then returns the exit code.
    /// </summary>
    /// <param name="setupFollows">True when mcwod setup runs next.</param>
    /// <returns>
    /// The exit code.
    /// </returns>
    public static int Run(bool setupFollows) => new Installer(new SystemHost(), Console.WriteLine).Install(setupFollows);
}
