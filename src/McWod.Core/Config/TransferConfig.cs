using YamlDotNet.Serialization;

namespace McWod.Core.Config;

/// <summary>
/// Where players get sent to when a world has transfer on (the switch is per world).
/// </summary>
public sealed class TransferConfig
{
    /// <summary>
    /// Gets or sets old one switch for all worlds, read once and then taken out of the file.
    /// </summary>
    [YamlMember(Alias = "enabled", DefaultValuesHandling = DefaultValuesHandling.OmitNull)]
    public bool? OldEnabled { get; set; }

    /// <summary>
    /// Gets or sets public hostname clients get sent to.
    /// </summary>
    public string Host { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets public port that reaches the MC server.
    /// </summary>
    public int Port { get; set; } = 25566;

    /// <summary>
    /// Gets or sets CIDRs counted as local, empty = all private IPs.
    /// </summary>
    public List<string> LocalNetworks { get; set; } = new();
}
