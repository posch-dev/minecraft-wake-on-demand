using McWod.App.Invite;
using McWod.App.WebLogin;
using McWod.Host.Install;

namespace McWod.App.Commands;

/// <summary>
/// Implements the <c>mcwod setup</c> command.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public static class SetupCommand
{
    // asks the user's own systemd session instead of guessing sockets: it has HOME, XAUTHORITY and the display; no display there = no desktop
    private const string DesktopOpenScript = """
        ( who -m </dev/tty ) 2>/dev/null | grep -q '([^:)][^)]*)$' && exit 0
        systemctl --user -M "$1@.host" show-environment 2>/dev/null | grep -q '^\(WAYLAND_\)\?DISPLAY=.' || exit 0
        systemd-run --user -M "$1@.host" --collect --quiet xdg-open "$2" >/dev/null 2>&1 || true
        """;

    /// <summary>
    /// Runs setup with optional port and link switches, where the port defaults to the one in an existing config.
    /// </summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>
    /// A task with the exit code, where 2 means a bad port.
    /// </returns>
    public static async Task<int> RunAsync(string[] args)
    {
        var at = Array.IndexOf(args, "--port");
        var port = 0;
        if (at >= 0 && (at + 1 >= args.Length || !int.TryParse(args[at + 1], System.Globalization.CultureInfo.InvariantCulture, out port)))
        {
            await Console.Error.WriteLineAsync("--port needs a number, like --port 28565").ConfigureAwait(false);
            return 2;
        }

        if (at < 0)
        {
            port = ConfigPaths.DefaultWebPort();
        }

        return await RunAsync(port, args.Contains("--no-links"), args.Contains("--links-only")).ConfigureAwait(false);
    }

    /// <summary>
    /// Creates a new setup token, puts the service into setup mode (as root) and prints the links and the token.
    /// </summary>
    /// <param name="port">The port for the setup page.</param>
    /// <param name="noLinks">True to create only a new token and print the links later (Docker starts the container first).</param>
    /// <param name="linksOnly">True to print only the links of the running setup, nothing else.</param>
    /// <returns>
    /// A task with the exit code, where 1 means the port is not usable or the service did not start.
    /// </returns>
    private static async Task<int> RunAsync(int port, bool noLinks = false, bool linksOnly = false)
    {
        var config = ConfigPaths.SetupTarget();
        var sys = new SystemHost();
        if (linksOnly)
        {
            var running = new WebSetupStore(WebSetupStore.PathNextTo(config)).Read();
            if (running is null)
            {
                await Console.Error.WriteLineAsync("No web setup is running.").ConfigureAwait(false);
                return 1;
            }

            PrintLinks(running.Port, running.Token, config);
            return 0;
        }

        var service = ConfigPaths.RunsService(sys);

        if (!sys.IsRoot && File.Exists(Installer.ServiceFile))
        {
            await Console.Error.WriteLineAsync("The service has to be restarted for the setup: run it again with sudo (sudo mcwod setup).").ConfigureAwait(false);
            return 1;
        }

        // it may hold the port in setup mode already
        var wasRunning = service && sys.Run("systemctl", "is-active", "--quiet", "mcwod") == 0;
        if (wasRunning)
        {
            sys.Run("systemctl", "stop", "mcwod");
        }

        if (WebSetupStore.PortProblem(port) is { } problem)
        {
            if (wasRunning)
            {
                sys.Run("systemctl", "start", "mcwod");
            }

            await Console.Error.WriteLineAsync(problem).ConfigureAwait(false);
            return 1;
        }

        var file = WebSetupStore.PathNextTo(config);
        var setup = new WebSetupStore(file).Start(port);

        ConfigPaths.GiveOwnerOf(Path.GetDirectoryName(file)!, file);

        if (service && (sys.Run("systemctl", "enable", "mcwod") != 0 || sys.Run("systemctl", "restart", "mcwod") != 0))
        {
            await Console.Error.WriteLineAsync("Could not start the McWOD service, see: journalctl -u mcwod").ConfigureAwait(false);
            return 1;
        }

        if (noLinks)
        {
            return 0;
        }

        // links only once the page answers, so they never point at nothing
        if (service && !await PageAnswersAsync(port).ConfigureAwait(false))
        {
            await Console.Error.WriteLineAsync($"The setup page does not answer on port {port}. See the log: journalctl -u mcwod").ConfigureAwait(false);
            return 1;
        }

        PrintLinks(port, setup.Token, config);
        OpenBrowser($"http://localhost:{port}/?token={setup.Token}", sys);
        return 0;
    }

    private static void PrintLinks(int port, string token, string config)
    {
        var user = Environment.GetEnvironmentVariable("SUDO_USER") is { Length: > 0 } u ? u : Environment.UserName;
        Console.WriteLine();
        Console.Write(SetupLinks.Text(port, token, LanAddress.FindAll(), Environment.GetEnvironmentVariable("SSH_CONNECTION"), user, ConfigPaths.ExistingWeb(config).LocalOnly()));
    }

    // true as soon as the port accepts a connection, up to ~30 s
    private static async Task<bool> PageAnswersAsync(int port)
    {
        for (var i = 0; i < 60; i++)
        {
            try
            {
                using var tcp = new System.Net.Sockets.TcpClient();
                await tcp.ConnectAsync(System.Net.IPAddress.Loopback, port).ConfigureAwait(false);
                return true;
            }
            catch (System.Net.Sockets.SocketException)
            {
                await Task.Delay(500).ConfigureAwait(false);
            }
        }

        return false;
    }

    // desktop on this device: open it there, as the sudo user (browsers refuse root); failure is fine, the links are printed
    private static void OpenBrowser(string url, SystemHost sys)
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SSH_CONNECTION")) || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SSH_TTY")))
        {
            return;
        }

        var sudoUser = Environment.GetEnvironmentVariable("SUDO_USER");
        if (!sys.IsRoot || string.IsNullOrEmpty(sudoUser) || sudoUser == "root")
        {
            if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")) || !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
            {
                _ = sys.Run("sh", "-c", "xdg-open \"$1\" >/dev/null 2>&1 &", "sh", url);
            }

            return;
        }

        // sudo drops the desktop env: rebuild it from the user's session sockets, never open as root; no socket = no desktop
        _ = sys.Run("sh", "-c", DesktopOpenScript, "sh", sudoUser, url);
    }
}
