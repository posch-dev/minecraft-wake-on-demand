namespace McWod.Gate.Proxy;

/// <summary>
/// Marker file for the time between enabling transfer and the next server restart. While it exists the server may not accept transfers yet, so players stay on the proxy.
/// </summary>
public static class TransferWait
{
    /// <summary>
    /// Gives the path of the marker file, which lies next to the config file.
    /// </summary>
    /// <param name="configPath">Path of config.yml.</param>
    /// <returns>
    /// The full path of the marker file.
    /// </returns>
    public static string File(string configPath) => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(configPath))!, ".transfer-waits");

    /// <summary>
    /// Checks whether the server has not restarted since accepts-transfers was set.
    /// </summary>
    /// <param name="configPath">The path of the Config.yml file.</param>
    /// <returns>
    /// True while the marker exists, so transfers must still wait; otherwise, false.
    /// </returns>
    public static bool Waits(string configPath) => System.IO.File.Exists(File(configPath));

    /// <summary>
    /// Creates the marker to note that a restart is pending.
    /// </summary>
    /// <param name="configPath">The path of the Config.yml file.</param>
    public static void Set(string configPath) => System.IO.File.WriteAllText(File(configPath), string.Empty);

    /// <summary>
    /// Deletes the marker once the server restarted or went to sleep and so took the property.
    /// </summary>
    /// <param name="configPath">The path of the Config.yml file.</param>
    public static void Clear(string configPath) => System.IO.File.Delete(File(configPath));
}
