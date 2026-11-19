using System.Security.Cryptography;
using System.Text;
using McWod.Core;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace McWod.Core.Config;

/// <summary>
/// Changes config.yml on behalf of the command line and the web interface. Each change reads the file as it is, applies the change, validates the result and replaces the file, so a failure keeps the old file.
/// </summary>
public static class ConfigFile
{
    /// <summary>
    /// What a file change without our marker counts as.
    /// </summary>
    public const string HandEdit = "config file";

    private static readonly ISerializer Yaml = new StaticSerializerBuilder(new ConfigYamlContext())
        .WithNamingConvention(UnderscoredNamingConvention.Instance)
        .Build();

    /// <summary>
    /// Gets or sets who saves in this process: cli, the service sets web.
    /// </summary>
    public static string Source { get; set; } = "cli";

    /// <summary>
    /// Serializes the configuration to YAML text in the format of config.yml.
    /// </summary>
    /// <param name="config">The config to write.</param>
    /// <returns>
    /// The config as YAML.
    /// </returns>
    public static string ToYaml(McWodConfig config) => Yaml.Serialize(config);

    /// <summary>
    /// Reads the file, applies the change, validates, writes it back in place.
    /// </summary>
    /// <param name="path">The path of config.yml.</param>
    /// <param name="change">The action that edits the config.</param>
    /// <param name="env">The environment lookup, or null for the real environment. Its values count for the check and are never written.</param>
    /// <exception cref="ConfigException">The file is invalid before or after the change, or it cannot be written.</exception>
    public static void Update(string path, Action<McWodConfig> change, Func<string, string?>? env = null)
    {
        try
        {
            using var only = FileLock.Take(path);
            var config = ConfigLoader.LoadFile(path, env);
            change(config);
            ConfigValidator.Validate(config, complete: false);
            var yaml = ToYaml(config);
            ConfigLoader.Parse(yaml, env);

            // the daemon's watcher sees one whole file, the token never sits world-readable
            var bytes = Encoding.UTF8.GetBytes(yaml);

            // marker first: the daemon reloads 500 ms after the file, then asks SourceOf
            File.WriteAllText(MarkerPath(path), $"{Source}\n{Hash(bytes)}");
            OwnerOnlyFile.Replace(path, bytes);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ConfigException($"cannot write {path}: {e.Message}");
        }
    }

    /// <summary>
    /// Who wrote the file as it is now: the marker's source if it matches, else a hand edit.
    /// </summary>
    /// <param name="path">The path of config.yml.</param>
    /// <returns>
    /// The source of the last change, one of cli, web or "config file".
    /// </returns>
    public static string SourceOf(string path)
    {
        try
        {
            var mark = File.ReadAllLines(MarkerPath(path));
            return mark.Length == 2 && mark[1] == Hash(File.ReadAllBytes(path)) ? mark[0] : HandEdit;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return HandEdit;
        }
    }

    private static string MarkerPath(string path) => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, ".config-source");

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
