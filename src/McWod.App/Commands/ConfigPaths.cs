using McWod.Core.Config;
using McWod.Host.Install;

namespace McWod.App.Commands;

/// <summary>
/// Finds where config.yml is, was found or should go, shared by the commands.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
internal static class ConfigPaths
{
    /// <summary>
    /// Gets the path of the config file the installed background service reads.
    /// </summary>
    internal static readonly string InstalledConfig = Path.Combine(Installer.StateDir, "config.yml");

    /// <summary>
    /// Returns where a new config goes: the path in MCWOD_CONFIG, else config.yml in the current folder.
    /// </summary>
    /// <returns>
    /// The path of the new config file, which may not exist.
    /// </returns>
    internal static string NewConfigPath() =>
        Environment.GetEnvironmentVariable("MCWOD_CONFIG") is { Length: > 0 } p ? p : Path.Combine(Directory.GetCurrentDirectory(), "config.yml");

    /// <summary>
    /// Returns the config in use, or the place where a new one goes.
    /// </summary>
    /// <returns>
    /// The path of the config target, which may not exist.
    /// </returns>
    internal static string ConfigTarget()
    {
        try
        {
            return ConfigLoader.FindPath();
        }
        catch (ConfigException)
        {
            return NewConfigPath();
        }
    }

    /// <summary>
    /// Returns the port offered for the setup page: web.port of a loadable config, else the default.
    /// </summary>
    /// <returns>
    /// The default web port.
    /// </returns>
    internal static int DefaultWebPort() => ExistingWeb(SetupTarget()).Port;

    /// <summary>
    /// Returns the web section of a loadable config, else the defaults.
    /// </summary>
    /// <param name="config">The path of config.yml, which may not exist.</param>
    /// <returns>
    /// The existing web settings.
    /// </returns>
    internal static WebConfig ExistingWeb(string config)
    {
        if (File.Exists(config))
        {
            try
            {
                return ConfigLoader.Load(config).Web;
            }
            catch (ConfigException)
            {
                // broken config, the setup writes a new one
            }
        }

        return new WebConfig();
    }

    /// <summary>
    /// Hands a file that root (sudo) wrote over to the service user, and does nothing for other users.
    /// </summary>
    /// <param name="reference">A file or folder with the right owner.</param>
    /// <param name="file">The file to hand over to that owner.</param>
    internal static void GiveOwnerOf(string reference, string file)
    {
        var sys = new SystemHost();
        if (sys.IsRoot && sys.Run("chown", "--reference=" + reference, file) != 0)
        {
            Console.Error.WriteLine($"Warning: could not give {file} the owner of {reference}, the service may not read it.");
        }
    }

    /// <summary>
    /// Returns the config that setup works on: the one in use, or the service config even when it does not exist yet.
    /// </summary>
    /// <returns>
    /// The path of the setup target, which may not exist.
    /// </returns>
    internal static string SetupTarget()
    {
        try
        {
            return ConfigLoader.FindPath(installed: InstalledConfig);
        }
        catch (ConfigException)
        {
            return RunsService(new SystemHost()) ? InstalledConfig : NewConfigPath();
        }
    }

    /// <summary>
    /// Returns whether this process is root on a machine that has the installed service.
    /// </summary>
    /// <param name="sys">The machine to check.</param>
    /// <returns>
    /// True when it can manage the service; otherwise, false.
    /// </returns>
    internal static bool RunsService(SystemHost sys) => sys.IsRoot && File.Exists(Installer.ServiceFile);

    /// <summary>
    /// Loads a config and returns null instead of failing when it cannot be loaded.
    /// </summary>
    /// <param name="path">The path of config.yml, or null to use the one in use.</param>
    /// <returns>
    /// The config, or null when it is missing or broken.
    /// </returns>
    internal static McWodConfig? TryConfig(string? path = null)
    {
        try
        {
            return ConfigLoader.Load(path ?? ConfigLoader.FindPath());
        }
        catch (ConfigException)
        {
            return null; // default socket then
        }
    }
}
