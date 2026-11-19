using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using YamlDotNet.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace McWod.Core.Config;

/// <summary>
/// Reads config.yml, applies env, validates.
/// </summary>
public static partial class ConfigLoader
{
    private static readonly IDeserializer Yaml = new StaticDeserializerBuilder(new ConfigYamlContext())
        .WithNamingConvention(UnderscoredNamingConvention.Instance)
        .Build();

    /// <summary>
    /// Parses yaml text, then env, then validates.
    /// </summary>
    /// <param name="yaml">The content of config.yml.</param>
    /// <param name="env">The environment lookup, which returns null for a variable that is not set, or null for the real environment.</param>
    /// <param name="log">The logger that receives config warnings, or null for none.</param>
    /// <returns>
    /// The valid config.
    /// </returns>
    public static McWodConfig Parse(string yaml, Func<string, string?>? env = null, ILogger? log = null)
    {
        var config = Read(yaml);
        EnvOverrides.Apply(config, env ?? Environment.GetEnvironmentVariable);
        ConfigValidator.Validate(config);
        foreach (var s in config.Servers.Where(s => s.Ssh.StrictHostKey == "no"))
        {
            LogNoHostKeyCheck(log ?? NullLogger.Instance, s.Name);
        }

        return config;
    }

    /// <summary>
    /// Reads and parses the config file at the path, with the same validation as Parse.
    /// </summary>
    /// <param name="path">The path of config.yml.</param>
    /// <param name="env">The environment lookup, or null for the real environment.</param>
    /// <param name="log">The logger that receives config warnings, or null for none.</param>
    /// <returns>
    /// The valid config.
    /// </returns>
    public static McWodConfig Load(string path, Func<string, string?>? env = null, ILogger? log = null)
    {
        string text;
        try
        {
            text = ConfigMigrator.Run(path);
        }
        catch (IOException ex)
        {
            throw new ConfigException($"cannot read {path}: {ex.Message}");
        }

        return Parse(text, env, log);
    }

    /// <summary>
    /// Reads only what the config file itself says, to show or change it. Environment values stay out of the result, and a required value may be empty when the environment has it.
    /// </summary>
    /// <param name="path">The path of config.yml.</param>
    /// <param name="env">The environment lookup, or null for the real environment.</param>
    /// <returns>
    /// The config of the file, with one server entry in every case.
    /// </returns>
    /// <exception cref="ConfigException">Thrown when the file is not valid together with the environment.</exception>
    public static McWodConfig LoadFile(string path, Func<string, string?>? env = null)
    {
        Load(path, env);
        var config = Read(ConfigMigrator.Run(path));
        if (config.Servers.Count == 0)
        {
            config.Servers.Add(new ServerConfig());
        }

        ConfigValidator.Validate(config, complete: false);
        return config;
    }

    /// <summary>
    /// MCWOD_CONFIG, then ./config.yml, then next to the binary, then the installed one if given.
    /// </summary>
    /// <param name="env">The environment lookup, or null for the real environment.</param>
    /// <param name="installed">The config path of the installed service, used for sudo commands because sudo drops MCWOD_CONFIG.</param>
    /// <returns>
    /// The first existing config path.
    /// </returns>
    public static string FindPath(Func<string, string?>? env = null, string? installed = null)
    {
        env ??= Environment.GetEnvironmentVariable;
        var candidates = new List<string>();
        if (env("MCWOD_CONFIG") is { Length: > 0 } fromEnv)
        {
            candidates.Add(fromEnv);
        }

        candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), "config.yml"));
        candidates.Add(Path.Combine(AppContext.BaseDirectory, "config.yml"));
        if (installed is not null)
        {
            candidates.Add(installed);
        }

        return candidates.FirstOrDefault(File.Exists)
            ?? throw new ConfigException(
                $"no config.yml found, searched: {string.Join(", ", candidates)}. Create one with: cp config.example.yml config.yml");
    }

    private static McWodConfig Read(string yaml)
    {
        McWodConfig config;
        try
        {
            config = Yaml.Deserialize<McWodConfig?>(yaml) ?? new McWodConfig();

            if (config.ConfigVersion > ConfigMigrator.Current)
            {
                throw new ConfigException($"config has format {config.ConfigVersion}, this McWOD only knows up to {ConfigMigrator.Current}: update McWOD");
            }

            // the web was off and would open to the LAN without a login: this device only
            if (config.Web is { OldEnabled: false, RequirePassword: false })
            {
                config.Web.ReachableFrom = WebConfig.Localhost;
            }

            // old web.enabled: accepted, dropped so the next save leaves it out
            config.Web.OldEnabled = null;
        }
        catch (YamlException ex)
        {
            throw new ConfigException($"config is not valid ({ex.Start}): {ex.InnerException?.Message ?? ex.Message}");
        }

        return config;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "{Server}: ssh.strict_host_key is no, any host key is accepted, allows MITM on SSH")]
    private static partial void LogNoHostKeyCheck(ILogger logger, string server);
}
