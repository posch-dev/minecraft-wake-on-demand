namespace McWod.Host.Install;

/// <summary>
/// Mcwod install: binary, user, state dir, systemd unit, root helper (which also removes all of it).
/// </summary>
public sealed class Installer
{
    /// <summary>
    /// Config, ssh key, HOME of the service user.
    /// </summary>
    public const string StateDir = "/var/lib/mcwod";

    /// <summary>
    /// Path of the systemd unit file of the service.
    /// </summary>
    public const string ServiceFile = "/etc/systemd/system/mcwod.service";

    /// <summary>
    /// Path of the root helper script, which uninstalls and updates McWOD on this device and removes itself last.
    /// </summary>
    public const string HelperScript = "/usr/local/lib/mcwod-helper.sh";

    /// <summary>
    /// Path of the installed program binary.
    /// </summary>
    public const string Binary = InstallDir + "/mcwod";

    /// <summary>
    /// Directory the program is installed to.
    /// </summary>
    public const string InstallDir = "/opt/mcwod";

    /// <summary>
    /// Name of the system user the service runs as.
    /// </summary>
    public const string User = "mcwod";

    /// <summary>
    /// Name of the systemd unit that waits for requests to the root helper.
    /// </summary>
    public const string HelperUnit = "/etc/systemd/system/mcwod-helper.path";

    /// <summary>
    /// Makes plain "mcwod" work for every user.
    /// </summary>
    public const string PathLink = "/usr/local/bin/mcwod";

    private readonly ISystem _sys;
    private readonly Action<string> _say;

    /// <summary>
    /// Initializes a new instance of the <see cref="Installer"/> class. Takes the system access to work on and a callback that receives progress messages.
    /// </summary>
    /// <param name="sys">The host system the installer works on.</param>
    /// <param name="say">The callback that receives each message line.</param>
    public Installer(ISystem sys, Action<string> say)
    {
        _sys = sys;
        _say = say;
    }

    /// <summary>
    /// The unit text, one copy: deploy/mcwod.service.
    /// </summary>
    /// <returns>
    /// The content of the systemd unit file.
    /// </returns>
    public static string UnitText() => Embedded("mcwod.service");

    /// <summary>
    /// Copies the running binary, creates the user, directory and unit, and starts the service only when a config exists. Returns the exit code.
    /// </summary>
    /// <param name="setupFollows">True when install.sh runs the setup next, so no hint on how to set up is shown.</param>
    /// <returns>
    /// The exit code, 0 on success and 1 on failure.
    /// </returns>
    public int Install(bool setupFollows = false)
    {
        if (Precheck() is { } bad)
        {
            return bad;
        }

        return CopyAndRegister() ? StartOrExplain(setupFollows) : 1;
    }

    /// <summary>
    /// Installs the root helper and its systemd units. Needs root and returns whether it worked.
    /// </summary>
    /// <returns>
    /// True when the helper was installed; otherwise, false, after the failure has been reported.
    /// </returns>
    public bool InstallHelper()
    {
        if (!Ok("install", "-d", "-m", "755", Path.GetDirectoryName(HelperScript)!))
        {
            return false;
        }

        _sys.WriteFile(HelperScript, Embedded("mcwod-helper.sh"));
        return Ok("chmod", "755", HelperScript) && Ok("/bin/sh", HelperScript, "install");
    }

    /// <summary>
    /// Removes everything McWOD put on this device right away. The server PC is not touched. Needs root and returns the exit code.
    /// </summary>
    /// <returns>
    /// The exit code, 0 on success and 1 on failure.
    /// </returns>
    public int Uninstall()
    {
        if (Precheck() is { } bad)
        {
            return bad;
        }

        return InstallHelper() && Ok("/bin/sh", HelperScript, "uninstall") ? 0 : 1;
    }

    private static string Embedded(string name)
    {
        using var s = typeof(Installer).Assembly.GetManifestResourceStream(name)!;
        using var r = new StreamReader(s);
        return r.ReadToEnd();
    }

    // binary, service user, state dir, unit file
    private bool CopyAndRegister()
    {
        if (!Ok("install", "-d", "-m", "755", InstallDir))
        {
            return false;
        }

        // running the installed copy already: nothing to copy
        if (Path.GetFullPath(_sys.SelfPath) != Binary)
        {
            if (!Ok("install", "-m", "755", _sys.SelfPath, Binary))
            {
                return false;
            }

            _say($"Installed {Binary}");
        }

        LinkIntoPath();

        if (_sys.Run("getent", "passwd", User) != 0)
        {
            if (!Ok("useradd", "--system", "--home-dir", StateDir, "--no-create-home", "--shell", "/usr/sbin/nologin", User))
            {
                return false;
            }

            _say($"Created user {User}");
        }

        _sys.WriteFile(ServiceFile, UnitText());
        if (!Ok("install", "-d", "-m", "700", "-o", User, "-g", User, StateDir)
            || !Ok("chmod", "644", ServiceFile)
            || !Ok("systemctl", "daemon-reload"))
        {
            return false;
        }

        _say($"Installed {ServiceFile}");
        return InstallHelper();
    }

    // never touches a foreign file at the link path, only says so
    private void LinkIntoPath()
    {
        if (_sys.LinkTarget(PathLink) == Binary)
        {
            return;
        }

        if (_sys.Exists(PathLink) || _sys.LinkTarget(PathLink) is not null)
        {
            _say($"Note: {PathLink} is something else, left alone. Use {Binary} instead.");
        }
        else if (_sys.Run("ln", "-s", Binary, PathLink) == 0)
        {
            _say($"Linked {PathLink}");
        }
    }

    // with a config: enable and restart; without: say what is left
    private int StartOrExplain(bool setupFollows)
    {
        var config = StateDir + "/config.yml";
        if (!_sys.Exists(config) && setupFollows)
        {
            return 0;
        }

        if (!_sys.Exists(config))
        {
            _say($"""

                Almost done: there is no config yet. Set it up in the browser:
                  sudo {Binary} setup
                then check it with:
                  sudo {Binary} check
                """);
            return 0;
        }

        // the config holds the DuckDNS token
        if (!Ok("chown", $"{User}:{User}", config)
            || !Ok("chmod", "600", config)
            || !Ok("systemctl", "enable", "mcwod")
            || !Ok("systemctl", "restart", "mcwod"))
        {
            return 1;
        }

        _say("\nInstallation complete.");
        _sys.Run("systemctl", "status", "mcwod", "--no-pager");
        _say($"\nCheck:  sudo {Binary} check\nLogs:   journalctl -u mcwod -f");
        return 0;
    }

    private int? Precheck()
    {
        if (!_sys.IsRoot)
        {
            _say($"Please run as root: sudo {_sys.SelfPath} install|uninstall");
            return 1;
        }

        if (!_sys.Exists("/run/systemd/system"))
        {
            _say("This host does not run systemd, McWOD installs a systemd service.");
            return 1;
        }

        return null;
    }

    // runs one command, false = failed and said so
    private bool Ok(string file, params string[] args)
    {
        var rc = _sys.Run(file, args);
        if (rc != 0)
        {
            _say($"ERROR: {file} {string.Join(' ', args)} failed ({rc}).");
        }

        return rc == 0;
    }
}
