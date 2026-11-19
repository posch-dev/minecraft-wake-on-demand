using YamlDotNet.RepresentationModel;

namespace McWod.Core.Config;

/// <summary>
/// Compares two configs and lists the settings that differ as YAML paths. Secrets are only reported as changed, never with their value.
/// </summary>
public static class SettingChanges
{
    private const int MaxValue = 40;

    /// <summary>
    /// Config as yaml path -> value, scalar lists joined in one value.
    /// </summary>
    /// <param name="config">The config.</param>
    /// <returns>
    /// A flat map from setting path to value.
    /// </returns>
    public static Dictionary<string, string> Flatten(McWodConfig config)
    {
        var yaml = new YamlStream();
        yaml.Load(new StringReader(ConfigFile.ToYaml(config)));
        var flat = new Dictionary<string, string>(StringComparer.Ordinal);
        Walk(yaml.Documents[0].RootNode, string.Empty, flat);
        return flat;
    }

    /// <summary>
    /// Lists the settings that differ between two configs, one line per changed setting.
    /// </summary>
    /// <param name="before">The flattened old config.</param>
    /// <param name="after">The flattened new config.</param>
    /// <returns>
    /// The changes as text, for example "sleep.idle_minutes: 10 → 15" or "duckdns.token changed".
    /// </returns>
    public static List<string> Diff(IReadOnlyDictionary<string, string> before, IReadOnlyDictionary<string, string> after) =>
        [.. Pairs(before, after).Select(p => p.Secret ? $"{p.Path} changed" : $"{p.Path}: {Shown(p.Old)} → {Shown(p.New)}")];

    /// <summary>
    /// Lists the settings that differ between two configs, with the old and new raw value of each.
    /// </summary>
    /// <param name="before">The flattened old config.</param>
    /// <param name="after">The flattened new config.</param>
    /// <returns>
    /// The changed settings as path, old value, new value (null when not there) and whether it is secret.
    /// </returns>
    public static List<(string Path, string? Old, string? New, bool Secret)> Pairs(IReadOnlyDictionary<string, string> before, IReadOnlyDictionary<string, string> after) =>
        [.. before.Keys.Union(after.Keys)
            .Where(k => before.GetValueOrDefault(k) != after.GetValueOrDefault(k))
            .Select(k => (k, before.GetValueOrDefault(k), after.GetValueOrDefault(k), IsSecret(k)))];

    // tokens, passwords and webhook urls (they carry the token)
    private static bool IsSecret(string path)
    {
        var leaf = path[(path.LastIndexOf('.') + 1)..];
        return leaf is "url" or "token" || leaf.Contains("password", StringComparison.Ordinal) || leaf.Contains("secret", StringComparison.Ordinal);
    }

    private static string Shown(string? value) => value switch
    {
        null => "(none)",
        "" => "\"\"",
        { Length: > MaxValue } => value[..MaxValue] + "…",
        _ => value,
    };

    private static void Walk(YamlNode node, string path, Dictionary<string, string> flat)
    {
        switch (node)
        {
            case YamlMappingNode map:
                foreach (var (key, value) in map.Children)
                {
                    var name = ((YamlScalarNode)key).Value;
                    Walk(value, path.Length == 0 ? name! : $"{path}.{name}", flat);
                }

                break;
            case YamlSequenceNode list when list.Children.All(n => n is YamlScalarNode):
                flat[path] = string.Join(", ", list.Children.Select(n => ((YamlScalarNode)n).Value));
                break;
            case YamlSequenceNode list:
                for (var i = 0; i < list.Children.Count; i++)
                {
                    Walk(list.Children[i], $"{path}[{i}]", flat);
                }

                break;
            case YamlScalarNode scalar:
                flat[path] = scalar.Value ?? string.Empty;
                break;
        }
    }
}
