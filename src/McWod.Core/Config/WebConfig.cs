using YamlDotNet.Serialization;

namespace McWod.Core.Config;

/// <summary>
/// Web interface (always on): port, who can reach it.
/// </summary>
public sealed class WebConfig
{
    /// <summary>
    /// Listen only on this device, reach it from outside with ssh -L.
    /// </summary>
    public const string Localhost = "localhost";

    /// <summary>
    /// Value that makes the web interface listen on every network interface.
    /// </summary>
    public const string Lan = "lan";

    /// <summary>
    /// Gets or sets old on/off switch, read so old files load, never written back.
    /// </summary>
    [YamlMember(Alias = "enabled", DefaultValuesHandling = DefaultValuesHandling.OmitNull)]
    public bool? OldEnabled { get; set; }

    /// <summary>
    /// Gets or sets the TCP port of the web interface. Defaults to 28565.
    /// </summary>
    public int Port { get; set; } = 28565;

    /// <summary>
    /// Gets or sets localhost or lan, changes need a restart.
    /// </summary>
    public string ReachableFrom { get; set; } = Lan;

    /// <summary>
    /// Gets or sets a value indicating whether the web interface asks for a login. Only asked for with LAN access, and the saved password is kept while it is off.
    /// </summary>
    public bool RequirePassword { get; set; } = true;

    /// <summary>
    /// Returns whether the web interface is bound to the loopback interface only.
    /// </summary>
    /// <returns>
    /// True when reachable_from is localhost; otherwise, false.
    /// </returns>
    public bool LocalOnly() => ReachableFrom == Localhost;
}
