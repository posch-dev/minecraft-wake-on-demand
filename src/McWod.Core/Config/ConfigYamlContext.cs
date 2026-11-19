using YamlDotNet.Serialization;

namespace McWod.Core.Config;

/// <summary>
/// Static yaml context, no reflection (trim/AOT).
/// </summary>
[YamlStaticContext]
[YamlSerializable(typeof(McWodConfig))]
[YamlSerializable(typeof(WatcherConfig))]
[YamlSerializable(typeof(RateLimitConfig))]
[YamlSerializable(typeof(ServerConfig))]
[YamlSerializable(typeof(SshConfig))]
[YamlSerializable(typeof(WolConfig))]
[YamlSerializable(typeof(TimeoutsConfig))]
[YamlSerializable(typeof(MotdConfig))]
[YamlSerializable(typeof(LookConfig))]
[YamlSerializable(typeof(SleepConfig))]
[YamlSerializable(typeof(DiskConfig))]
[YamlSerializable(typeof(ScheduleConfig))]
[YamlSerializable(typeof(DuckDnsConfig))]
[YamlSerializable(typeof(WebhookConfig))]
[YamlSerializable(typeof(TransferConfig))]
[YamlSerializable(typeof(UpdateConfig))]
[YamlSerializable(typeof(ControlConfig))]
[YamlSerializable(typeof(LogConfig))]
[YamlSerializable(typeof(WebConfig))]
public partial class ConfigYamlContext : StaticContext
{
}
