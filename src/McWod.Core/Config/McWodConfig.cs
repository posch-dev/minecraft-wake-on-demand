using YamlDotNet.Serialization;

namespace McWod.Core.Config;

/// <summary>
/// Root object of config.yml, holding the global settings and the list of servers.
/// </summary>
public sealed class McWodConfig
{
    /// <summary>
    /// Gets or sets format number of the file, missing = 1 (v1.0.0), see ConfigMigrator.
    /// </summary>
    public int ConfigVersion { get; set; } = 1;

    /// <summary>
    /// Gets or sets listener + hostname filter + rate limit.
    /// </summary>
    public WatcherConfig Watcher { get; set; } = new();

    /// <summary>
    /// Gets or sets list so more servers fit in later, only 1 allowed for now.
    /// </summary>
    public List<ServerConfig> Servers { get; set; } = new();

    /// <summary>
    /// Gets or sets the settings of the DuckDNS updater that keeps the public address current.
    /// </summary>
    [YamlMember(Alias = "duckdns")]
    public DuckDnsConfig DuckDns { get; set; } = new();

    /// <summary>
    /// Gets or sets notifications to discord, ntfy or a json endpoint.
    /// </summary>
    public List<WebhookConfig> Webhooks { get; set; } = new();

    /// <summary>
    /// Gets or sets transfer packet instead of proxying.
    /// </summary>
    public TransferConfig Transfer { get; set; } = new();

    /// <summary>
    /// Gets or sets release source for mcwod update.
    /// </summary>
    public UpdateConfig Update { get; set; } = new();

    /// <summary>
    /// Gets or sets the settings of the local control socket used by the command line.
    /// </summary>
    public ControlConfig Control { get; set; } = new();

    /// <summary>
    /// Gets or sets where the service writes its log, stdout or a rotating file.
    /// </summary>
    public LogConfig Log { get; set; } = new();

    /// <summary>
    /// Gets or sets the settings of the web interface.
    /// </summary>
    public WebConfig Web { get; set; } = new();
}
