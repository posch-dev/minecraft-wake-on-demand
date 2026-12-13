using System.Net.Sockets;
using System.Text.Json;
using McWod.App.Monitors;
using McWod.App.Settings;
using McWod.App.Uninstall;
using McWod.Core;
using McWod.Core.History;
using McWod.Notify.History;
using McWod.Power.Server;
using McWod.Power.Sleep;
using McWod.Worlds.Admin;
using Microsoft.Extensions.Logging;

namespace McWod.App.Control;

/// <summary>
/// Serves the control protocol on a unix socket as JSON lines, with one request line and one reply line. After subscribe it streams events.
/// </summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed partial class ControlServer
{
    private readonly ServerInstance _server;
    private readonly ILogger<ControlServer> _log;
    private readonly ControlHooks _hooks = new();
    private readonly EventFeed _events = new();
    private readonly ConsoleFeed _console;
    private readonly PendingApply _pending;
    private readonly Func<string?, string[], CancellationToken, Task<ControlResponse?>>[] _groups;

    /// <summary>
    /// Initializes a new instance of the <see cref="ControlServer"/> class. It creates the command groups and hooks the events.
    /// </summary>
    /// <param name="server">The server instance to control.</param>
    /// <param name="players">The tracker of the player list and player events.</param>
    /// <param name="sleep">The auto-sleep service, used for manual sleep.</param>
    /// <param name="admin">The wrapper admin, used for commands and the console.</param>
    /// <param name="history">The history store of sessions and the event log.</param>
    /// <param name="log">The logger.</param>
    public ControlServer(ServerInstance server, PlayerTracker players, AutoSleep sleep, ServerAdmin admin, HistoryStore history, ILogger<ControlServer> log)
    {
        _server = server;
        _log = log;
        _console = new ConsoleFeed(admin);
        _pending = new PendingApply(server, admin, log);

        // admin last among the wrapper groups, it takes any change verb
        _groups =
        [
            new WorldCommands(server, admin).HandleAsync,
            new PackCommands(server, admin).HandleAsync,
            new PlayerCommands(server, players, admin).HandleAsync,
            new AdminCommands(server, admin, history).HandleAsync,
            new PowerCommands(server, players, sleep, new StatusReport(server, players, admin, _hooks)).HandleAsync,
            new ServiceCommands(_hooks, history).HandleAsync,
        ];
        history.Logged += (_, e) => _events.Publish(new ControlEvent { Event = "log", Log = e });
        server.StateChanged += (_, e) => _events.Publish(new ControlEvent { Event = "state", Previous = StatusReport.Name(e.Previous), Current = StatusReport.Name(e.Current) });
        server.StateChanged += (_, e) =>
        {
            if (e.Current == ServerState.Online)
            {
                _ = _pending.RunAsync();
            }
        };
        server.BeforeStart = () => admin.BeforeStartAsync();
        players.PlayerJoined += (_, e) => _events.Publish(new ControlEvent { Event = "player_joined", Name = e.Name });
        players.PlayerLeft += (_, e) => _events.Publish(new ControlEvent { Event = "player_left", Name = e.Name });
        players.ServerEmpty += (_, _) => _events.Publish(new ControlEvent { Event = "server_empty" });
        players.ServerFull += (_, _) => _events.Publish(new ControlEvent { Event = "server_full" });
    }

    /// <summary>
    /// Gets or sets the action that shuts McWOD down so the supervisor starts it again. Null means there is no supervisor and restart-mcwod is refused.
    /// </summary>
    public Action? RestartMcwod { get => _hooks.RestartMcwod; set => _hooks.RestartMcwod = value; }

    /// <summary>
    /// Gets or sets the release watch used by update-now and the update lines of the status. Null means none.
    /// </summary>
    public UpdateWatch? Updates { get => _hooks.Updates; set => _hooks.Updates = value; }

    /// <summary>
    /// Gets or sets the uninstall flow used by the uninstall commands. Null means the commands are unknown.
    /// </summary>
    public UninstallFlow? Uninstall { get => _hooks.Uninstall; set => _hooks.Uninstall = value; }

    /// <summary>
    /// Gets or sets the provider of the motd-variables values, mapping name to text.
    /// </summary>
    public Func<IReadOnlyDictionary<string, string>> MotdValues { get => _hooks.MotdValues; set => _hooks.MotdValues = value; }

    /// <summary>
    /// Gets or sets the wait between two attempts to apply what was saved while asleep.
    /// </summary>
    internal TimeSpan RetryDelay { get => _pending.RetryDelay; set => _pending.RetryDelay = value; }

    /// <summary>
    /// Returns the configured socket path, or by default $XDG_RUNTIME_DIR/mcwod.sock, else /run/mcwod/mcwod.sock.
    /// </summary>
    /// <param name="configured">The configured control.socket value, or empty to use the default.</param>
    /// <returns>
    /// The resolved socket path.
    /// </returns>
    public static string SocketPath(string configured)
    {
        if (configured.Length > 0)
        {
            return configured;
        }

        var xdg = Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR");
        return string.IsNullOrEmpty(xdg) ? "/run/mcwod/mcwod.sock" : Path.Combine(xdg, "mcwod.sock");
    }

    /// <summary>
    /// Returns the socket a client should try: the configured one, else whichever default exists (admin shell or service). The folder of the service counts, its socket is hidden from other users.
    /// </summary>
    /// <param name="configured">The configured control.socket value, or empty to use the default.</param>
    /// <param name="systemSocket">The default socket path of the service; a parameter only so tests can override it.</param>
    /// <returns>
    /// The resolved socket path.
    /// </returns>
    public static string ClientSocketPath(string configured, string systemSocket = "/run/mcwod/mcwod.sock")
    {
        var path = SocketPath(configured);
        return configured.Length == 0 && !File.Exists(path) && Directory.Exists(Path.GetDirectoryName(systemSocket)) ? systemSocket : path;
    }

    /// <summary>
    /// Listens until cancelled and removes the socket file on the way out.
    /// </summary>
    /// <param name="path">The path of the socket file.</param>
    /// <param name="ct">A token that cancels the operation.</param>
    /// <returns>
    /// A task that completes when the server is cancelled.
    /// </returns>
    public async Task RunAsync(string path, CancellationToken ct)
    {
        using var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);

            if (IsRegularFile(path))
            {
                throw new IOException($"{path} exists and is not a socket, not touching it");
            }

            File.Delete(path);
            listener.Bind(new UnixDomainSocketEndPoint(path));

            // shortcut: tiny window between bind and chmod, dir perms (RuntimeDirectoryMode) cover it
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.GroupRead | UnixFileMode.GroupWrite);
            listener.Listen(8);
        }
        catch (Exception e) when (e is IOException or SocketException or UnauthorizedAccessException)
        {
            LogFailed(_log, path, e.Message);
            return;
        }

        LogListening(_log, path);
        var clients = new List<Task>();
        try
        {
            while (true)
            {
                var client = await listener.AcceptAsync(ct).ConfigureAwait(false);
                clients.RemoveAll(t => t.IsCompleted);
                clients.Add(ServeAsync(client, ct));
            }
        }
        catch (OperationCanceledException)
        {
            // shutdown
        }
        finally
        {
            File.Delete(path);
        }

        await Task.WhenAll(clients).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs one command, the same for socket and web. The subscribe and console streams are not handled here.
    /// </summary>
    /// <param name="cmd">The name of the command to handle.</param>
    /// <param name="args">The arguments of the command.</param>
    /// <param name="ct">A token that cancels the operation.</param>
    /// <returns>
    /// The reply to the command.
    /// </returns>
    public async Task<ControlResponse> HandleAsync(string? cmd, string[] args, CancellationToken ct)
    {
        if (_server.Uninstalling && cmd is not null && (cmd is "wake" or "stop" or "sleep" or "restart" or "restart-mcwod" or "update-now" or "backup-now" || ServerAdmin.Changes.Contains(cmd) || BackgroundChanges.Verbs.Contains(cmd)))
        {
            return new ControlResponse { Error = Locks.Uninstalling };
        }

        try
        {
            foreach (var group in _groups)
            {
                if (await group(cmd, args, ct).ConfigureAwait(false) is { } reply)
                {
                    return reply;
                }
            }

            return new ControlResponse { Error = cmd is null ? "bad request" : "unknown command" };
        }
        catch (BackendException e)
        {
            return new ControlResponse { Error = e.Message };
        }
    }

    /// <summary>
    /// Streams the same events as subscribe in-process, for the web, and starts listening on the first read.
    /// </summary>
    /// <param name="ct">A token that ends the subscription when cancelled.</param>
    /// <returns>
    /// The events, until the token is cancelled.
    /// </returns>
    public IAsyncEnumerable<ControlEvent> EventsAsync(CancellationToken ct) => _events.EventsAsync(ct);

    /// <summary>
    /// Streams the console tail as events for socket and web: the last 200 lines, then live. It starts on the first read.
    /// </summary>
    /// <param name="ct">A token that ends the subscription when cancelled.</param>
    /// <returns>
    /// The console lines, followed by console_end when the tail stops by itself.
    /// </returns>
    public IAsyncEnumerable<ControlEvent> ConsoleEventsAsync(CancellationToken ct) => _console.ConsoleEventsAsync(ct);

    // sockets can't be opened, regular files can
    private static bool IsRegularFile(string path)
    {
        try
        {
            using var h = File.OpenHandle(path);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static ControlRequest? Parse(string line)
    {
        try
        {
            return JsonSerializer.Deserialize(line, ControlJsonContext.Default.ControlRequest);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static Task SendAsync(StreamWriter writer, ControlResponse reply) =>
        writer.WriteLineAsync(JsonSerializer.Serialize(reply, ControlJsonContext.Default.ControlResponse));

    [LoggerMessage(Level = LogLevel.Warning, Message = "Control socket {Path} failed: {Reason}")]
    private static partial void LogFailed(ILogger logger, string path, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "Control socket at {Path}")]
    private static partial void LogListening(ILogger logger, string path);

    private async Task ServeAsync(Socket client, CancellationToken ct)
    {
        // the wrapper commands use the socket too
        using var origin = EventOrigin.Enter("cli");
        using var stream = new NetworkStream(client, ownsSocket: true);
        using var reader = new StreamReader(stream);
        await using var writer = new StreamWriter(stream) { AutoFlush = true, NewLine = "\n" };
        try
        {
            string? line;
            while ((line = await reader.ReadLineAsync(ct).ConfigureAwait(false)) is not null)
            {
                if (line.Length == 0)
                {
                    continue;
                }

                var req = Parse(line);
                var reply = await HandleAsync(req?.Cmd, req?.Args ?? [], ct).ConfigureAwait(false);
                await SendAsync(writer, reply).ConfigureAwait(false);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or IOException or ObjectDisposedException)
        {
            // client gone or shutdown
        }
    }
}
