using System.Globalization;
using System.Text;
using McWod.Core;

namespace McWod.Core.Config;

/// <summary>
/// The few answers the web setup asks for, everything else stays default.
/// </summary>
public sealed class ConfigDraft
{
    /// <summary>
    /// Gets or sets the LAN IP address of the server PC.
    /// </summary>
    public string Ip { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the MAC address of the server PC, the target of the wake-on-LAN packet.
    /// </summary>
    public string Mac { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the user name for SSH logins on the server PC.
    /// </summary>
    public string SshUser { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the SSH port of the server PC. Defaults to 22.
    /// </summary>
    public int SshPort { get; set; } = 22;

    /// <summary>
    /// Gets or sets a value indicating whether stop the server when nobody is on (default on).
    /// </summary>
    public bool SleepEnabled { get; set; } = true;

    /// <summary>
    /// Gets or sets minutes without players before the PC sleeps.
    /// </summary>
    public int SleepIdleMinutes { get; set; } = 10;

    /// <summary>
    /// Gets or sets a value indicating whether use DuckDNS.
    /// </summary>
    public bool DuckDnsEnabled { get; set; }

    /// <summary>
    /// Gets or sets the DuckDNS subdomain without the duckdns.org suffix.
    /// </summary>
    public string DuckDnsDomain { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the DuckDNS account token. Secret, never written to logs.
    /// </summary>
    public string DuckDnsToken { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets a value indicating whether auto Update (default on).
    /// </summary>
    public bool UpdateAuto { get; set; } = true;

    /// <summary>
    /// Gets or sets web UI port, the web setup sets it to the port it runs on.
    /// </summary>
    public int WebPort { get; set; } = new WebConfig().Port;

    /// <summary>
    /// Builds a fresh config from the answers (not validated).
    /// </summary>
    /// <returns>
    /// A config made of the defaults and the answers.
    /// </returns>
    public McWodConfig ToConfig()
    {
        var s = new ServerConfig { Ip = Ip.Trim(), Mac = Mac.Trim(), Ssh = new SshConfig { User = SshUser.Trim(), Port = SshPort }, Sleep = new SleepConfig { Enabled = SleepEnabled, Mode = "suspend", IdleMinutes = SleepIdleMinutes } };
        var d = new DuckDnsConfig { Enabled = DuckDnsEnabled, Domain = DuckDnsDomain.Trim(), Token = DuckDnsToken.Trim() };
        return new McWodConfig { Servers = { s }, DuckDns = d, Web = new WebConfig { Port = WebPort }, Update = new UpdateConfig { Auto = UpdateAuto } };
    }

    /// <summary>
    /// Runs the config validator on the answers.
    /// </summary>
    /// <returns>
    /// The first problem as text, or null when there is none.
    /// </returns>
    public string? Check()
    {
        try
        {
            ConfigValidator.Validate(ToConfig());
            return null;
        }
        catch (ConfigException e)
        {
            return e.Message;
        }
    }

    /// <summary>
    /// Per-field problems for the form, empty = all fields fine.
    /// </summary>
    /// <returns>
    /// A map from field key (ip, mac, user, minutes, domain, token) to a short problem text.
    /// </returns>
    public IReadOnlyDictionary<string, string> Problems()
    {
        var p = new Dictionary<string, string>();
        var ip = Ip.Trim();
        if (ip.Length == 0)
        {
            p["ip"] = "required";
        }
        else if (ip.Count(c => c == '.') != 3 || !System.Net.IPAddress.TryParse(ip, out var a) || a.AddressFamily != System.Net.Sockets.AddressFamily.InterNetwork)
        {
            p["ip"] = "not an IPv4 address";
        }

        if (Mac.Trim().Length == 0)
        {
            p["mac"] = "required";
        }
        else if (!ConfigValidator.IsMac(Mac.Trim()))
        {
            p["mac"] = "not a MAC address";
        }

        if (SshUser.Trim().Length == 0)
        {
            p["user"] = "required";
        }

        if (SshPort is < 1 or > 65535)
        {
            p["port"] = "1 to 65535";
        }

        if (SleepEnabled && SleepIdleMinutes < 1)
        {
            p["minutes"] = "needs 1 or more";
        }

        if (DuckDnsEnabled)
        {
            if (DuckDnsDomain.Trim().Length == 0)
            {
                p["domain"] = "required";
            }
            else if (DuckDnsDomain.Contains('.', StringComparison.Ordinal))
            {
                p["domain"] = "subdomain only, no dots";
            }

            if (DuckDnsToken.Trim().Length == 0)
            {
                p["token"] = "required";
            }
        }

        return p;
    }

    /// <summary>
    /// Yaml text for config.yml (holds the token).
    /// </summary>
    /// <returns>
    /// The header followed by the YAML.
    /// </returns>
    public string ToYaml() =>
        "# Written by 'mcwod setup'. See config.example.yml for what every setting does.\n" + ConfigFile.ToYaml(ToConfig());

    /// <summary>
    /// Writes the file for the owner only, overwrites only when asked.
    /// </summary>
    /// <param name="path">The path of config.yml.</param>
    /// <param name="overwrite">True to replace an existing file.</param>
    /// <returns>
    /// The path of the copy of the replaced file, or null when there was none.
    /// </returns>
    /// <exception cref="ConfigException">The file exists and overwrite is false, or it cannot be written.</exception>
    public string? Save(string path, bool overwrite = false)
    {
        try
        {
            using var only = FileLock.Take(path);
            var old = overwrite && File.Exists(path) ? KeepCopy(path) : null;
            using var f = OwnerOnlyFile.Create(path, overwrite ? FileMode.Create : FileMode.CreateNew);
            if (overwrite && !OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite); // old file may have been wider
            }

            f.Write(Encoding.UTF8.GetBytes(ToYaml()));
            return old;
        }
        catch (IOException e)
        {
            throw new ConfigException(!overwrite && File.Exists(path) ? $"{path} already exists, delete or rename it first" : $"cannot write {path}: {e.Message}");
        }
        catch (UnauthorizedAccessException e)
        {
            throw new ConfigException($"cannot write {path}: {e.Message}");
        }
    }

    // owner only like the config, the old token is in it
    private static string KeepCopy(string path)
    {
        var content = File.ReadAllBytes(path);
        var copy = $"{Path.GetFullPath(path)}.{DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}.bak";
        using var f = OwnerOnlyFile.Create(copy, FileMode.CreateNew);
        f.Write(content);
        return copy;
    }
}
