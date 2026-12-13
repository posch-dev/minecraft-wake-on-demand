namespace McWod.App.Commands;

/// <summary>
/// Holds the usage text of <c>mcwod help</c>.
/// </summary>
public static class HelpText
{
    /// <summary>
    /// Gets the usage text that lists every command, printed for help or an unknown command.
    /// </summary>
    public const string Text = """
        Usage: mcwod [command]

          (none)       is the service running, server state, web addresses
          run          run the watcher (what the systemd unit starts)
          setup        setup in the browser: prints the links + token; --port N (default 28565), sudo restarts the service
          check        check config, SSH, wrapper, ports, DuckDNS; --fix repairs the SSH key
          status       state, players, failures of the running watcher
          wake         wake the server PC and start the server
          stop         stop the server
          sleep        stop the server and suspend the PC
          install      as root: copy this binary to /opt/mcwod, user, systemd service
          uninstall    remove McWOD from the server PC and from here, shows what goes and asks; the newest backup of each world stays
          web-password set the web UI password, logs out every browser
          update       latest release through the root helper: checks sha256, swaps, rolls back if it does not start
          version      print the version
          help         this text
        """;
}
