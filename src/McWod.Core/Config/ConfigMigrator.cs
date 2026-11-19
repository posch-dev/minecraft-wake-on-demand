using System.Text;
using System.Text.RegularExpressions;

namespace McWod.Core.Config;

/// <summary>
/// Brings an older config.yml up to ConfigMigrator.Current before it is read.
/// </summary>
public static partial class ConfigMigrator
{
    /// <summary>
    /// Gets the config format number this program reads and writes. A config without config_version counts as format 1.
    /// </summary>
    public const int Current = 1;

    /// <summary>
    /// Gets the migration steps keyed by the format number they start from, for example Steps[1] turns format 1 into 2. Empty until a format changes.
    /// </summary>
    public static readonly IReadOnlyDictionary<int, Func<string, string>> Steps = new Dictionary<int, Func<string, string>>();

    /// <summary>
    /// Reads the config format number from YAML text. Returns 1 when config_version is missing.
    /// </summary>
    /// <param name="yaml">The content of config.yml.</param>
    /// <returns>
    /// The config_version, or 1 when it is absent.
    /// </returns>
    public static int VersionOf(string yaml) =>
        VersionLine().Match(yaml) is { Success: true } m && int.TryParse(m.Groups[1].Value, out var v) ? v : 1;

    /// <summary>
    /// Migrates the file in place: copy first (name has the old number, 0600, never overwritten), steps in order, atomic write.
    /// </summary>
    /// <param name="path">The path of config.yml.</param>
    /// <param name="steps">The migration steps by version, or null for Steps.</param>
    /// <param name="current">The target config version.</param>
    /// <param name="privileged">True when running as root, or null to detect it from this process; root only migrates in memory.</param>
    /// <returns>
    /// The migrated config text.
    /// </returns>
    /// <exception cref="ConfigException">The file is newer than the program, or a step is missing or fails; the file stays as it was.</exception>
    public static string Run(string path, IReadOnlyDictionary<int, Func<string, string>>? steps = null, int current = Current, bool? privileged = null)
    {
        steps ??= Steps;
        string text;
        try
        {
            text = File.ReadAllText(path);
        }
        catch (IOException ex)
        {
            throw new ConfigException($"cannot read {path}: {ex.Message}");
        }

        var from = VersionOf(text);
        if (from > current)
        {
            throw new ConfigException($"{path} has format {from}, this McWOD only knows up to {current}: update McWOD, nothing was changed");
        }

        if (from == current)
        {
            return text;
        }

        var migrated = text;
        for (var v = from; v < current; v++)
        {
            try
            {
                migrated = steps.TryGetValue(v, out var step)
                    ? step(migrated)
                    : throw new ConfigException($"no step from format {v} to {v + 1}");
            }
            catch (Exception e) when (e is not ConfigException)
            {
                throw new ConfigException($"config step {v} to {v + 1} failed: {e.Message}; {path} was not changed");
            }
        }

        migrated = Stamp(migrated, current);

        // a file written by root is root's and 0600, the service could not read it anymore; it migrates at its own start
        if (privileged ?? Environment.IsPrivilegedProcess)
        {
            return migrated;
        }

        try
        {
            var copy = $"{path}.v{from}";
            for (var n = 1; File.Exists(copy); n++)
            {
                copy = $"{path}.v{from}.{n}";
            }

            using (var f = OwnerOnlyFile.Create(copy, FileMode.CreateNew))
            {
                f.Write(Encoding.UTF8.GetBytes(text));
            }

            OwnerOnlyFile.Replace(path, migrated);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ConfigException($"cannot migrate {path}: {e.Message}");
        }

        return migrated;
    }

    private static string Stamp(string yaml, int version) =>
        VersionLine().IsMatch(yaml) ? VersionLine().Replace(yaml, $"config_version: {version}", 1) : $"config_version: {version}\n{yaml}";

    [GeneratedRegex(@"^config_version:[ \t]*(\d+)[ \t]*$", RegexOptions.Multiline)]
    private static partial Regex VersionLine();
}
