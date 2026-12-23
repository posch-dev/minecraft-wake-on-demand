using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using McWod.Core;
using McWod.Core.Events;
using McWod.Minecraft.Server;
using McWod.Remote.Backend;
using McWod.Remote.Ssh;

namespace McWod.Worlds.Admin;

/// <summary>
/// Holds what the admin parts share: the wrapper on the server PC over ssh, rcon, the saved state and the clock. The wrapper checks every argument again, so checks here only give earlier and clearer errors.
/// </summary>
public sealed partial class AdminShell
{
    /// <summary>
    /// Refusal text for a wrapper on the server PC that does not know the requested verb yet.
    /// </summary>
    internal const string WrapperOld = "the McWOD script on the server PC does not know this yet, start the server once so McWOD can update it";

    /// <summary>
    /// Refusal text for a change that needs the game version while the version cannot be told.
    /// </summary>
    internal const string VersionUnknown = "server version unknown (start it once, or set a release version)";

    /// <summary>
    /// Refusal text the wrapper gives while the server never ran or its container is gone, so no data folder exists.
    /// </summary>
    internal const string NoDataDir = "data dir unknown";

    /// <summary>
    /// Gets the time limit for a wrapper call that only reads, after which a stuck ssh connection fails.
    /// </summary>
    internal static readonly TimeSpan Short = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Gets the time limit for a wrapper call that changes the server, which is longer than for a read because copying and archiving take minutes.
    /// </summary>
    internal static readonly TimeSpan Long = TimeSpan.FromMinutes(10);

    /// <summary>
    /// Gets the time limit for a change of a world, which archives or moves all of its files.
    /// </summary>
    internal static readonly TimeSpan Change = TimeSpan.FromMinutes(60);

    private static readonly string[] RamKeys = ["sys.mem-total-kb", "sys.mem-system-kb"];

    private readonly GameVersions? _versions;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _ram = new();

    // callers asking at once share one props-get; a write ends the sharing so nobody reads older values after it
    private Task<string>? _propsFlight;

    /// <summary>
    /// Initializes a new instance of the <see cref="AdminShell"/> class. It needs the ssh runner, the rcon backend, the saved state and a clock, plus optional version lists that tell which Java a version needs.
    /// </summary>
    /// <param name="ssh">The ssh runner, which a fake replaces in tests.</param>
    /// <param name="backend">The rcon connection to the game server.</param>
    /// <param name="pending">The saved state with gamerules, lists and packs.</param>
    /// <param name="time">The clock for timestamps and timeouts.</param>
    /// <param name="versions">The game version lists that tell which Java a version needs, or null to let the table of the wrapper decide.</param>
    public AdminShell(ISshRunner ssh, IServerBackend backend, PendingGameplay pending, TimeProvider time, GameVersions? versions = null)
    {
        _versions = versions;
        Ssh = ssh;
        Backend = backend;
        Pending = pending;
        Time = time;
    }

    /// <summary>
    /// Occurs when something worth telling happens, such as a backup result, a low disk or a finished change, so that the webhooks can send it on.
    /// </summary>
    public event EventHandler<WebhookEvent>? Notable;

    /// <summary>
    /// Occurs after a change command went through, and carries the verb of that command.
    /// </summary>
    public event Action<string>? Changed;

    /// <summary>
    /// Gets the wrapper commands that change something. They are run through <see cref="ChangeAsync"/>.
    /// </summary>
    public static HashSet<string> ChangeVerbs { get; } = new(StringComparer.Ordinal)
    {
        "world-create", "world-select", "world-backup", "world-restore", "world-restore-auto", "world-delete", "world-rename",
        "set-version", "set-type", "set-ram", "set-chat-reports", "end-set", "proxy-protocol", "props-set", "whitelist", "ops", "bans",
        "datapack-add", "datapack-modrinth", "datapack-remove", "mp-modrinth", "mp-remove", "backup-set",
    };

    /// <summary>
    /// Gets or sets a value indicating whether the server has a world. Null means this is not known yet.
    /// </summary>
    public bool? HasWorld { get; set; }

    /// <summary>
    /// Gets the runner that executes wrapper commands on the server PC over ssh.
    /// </summary>
    public ISshRunner Ssh { get; }

    /// <summary>
    /// Gets the rcon connection to the running game server.
    /// </summary>
    public IServerBackend Backend { get; }

    /// <summary>
    /// Gets the saved state file that keeps world settings, pack states and player lists between runs.
    /// </summary>
    public PendingGameplay Pending { get; }

    /// <summary>
    /// Gets the clock for timestamps and timeouts, which a fake replaces in tests.
    /// </summary>
    public TimeProvider Time { get; }

    /// <summary>
    /// Gets the game version lists, which are null in tests that need none.
    /// </summary>
    internal GameVersions? Versions => _versions;

    /// <summary>
    /// Throws when a change verb is unknown or its arguments are bad, before anything runs on the server.
    /// </summary>
    /// <param name="verb">The change verb to check.</param>
    /// <param name="args">The arguments of the change verb.</param>
    /// <exception cref="BackendException">The verb is unknown or an argument is bad.</exception>
    public static void Check(string verb, IReadOnlyList<string> args)
    {
        if (!ChangeVerbs.Contains(verb) || args.Count == 0)
        {
            throw new BackendException($"unknown command {verb}");
        }

        if (verb == "world-create" && args[0] is "mods" or "plugins" or "config")
        {
            throw new BackendException($"world name {args[0]} is a server folder");
        }

        // the wrapper splits on spaces, so a space would shift the args
        // props value and ban reason are the one arg that may hold spaces
        var words = verb == "props-set" ? args.Count - 1 : verb == "bans" && args is ["add", _, _] ? 2 : args.Count;
        var clear = verb == "props-set" && args is [Gameplay.ResourcePack or Gameplay.PackSha1, ""];
        if (args.Any(a => (a.Length == 0 && !clear) || a.Any(char.IsControl)) || args.Take(words).Any(a => a.Contains(' ', StringComparison.Ordinal)) || (words == 2 && args.Count == 3 && !PlayerName.IsValidReason(args[2])))
        {
            throw new BackendException("bad argument");
        }
    }

    /// <summary>
    /// Gets the world folder that the level-name property selects, or the server default when it is empty or missing.
    /// </summary>
    /// <param name="props">The server properties.</param>
    /// <returns>
    /// The name of the world folder.
    /// </returns>
    public static string CurrentWorld(Dictionary<string, string> props) => props.GetValueOrDefault("level-name") is { Length: > 0 } n ? n : "world";

    /// <summary>
    /// Throws when a world name is one the wrapper would refuse.
    /// </summary>
    /// <param name="world">The name of the world folder.</param>
    /// <exception cref="BackendException">The name is bad.</exception>
    public static void CheckWorld(string world)
    {
        if (!WorldName.IsValid(world))
        {
            throw new BackendException("bad world name");
        }
    }

    /// <summary>
    /// Finds the server version from the given name, or from the VERSION setting of the compose file when the name is unknown.
    /// </summary>
    /// <param name="name">The version name from the status ping, or null when it is unknown.</param>
    /// <param name="props">The server properties.</param>
    /// <returns>
    /// The server version, or null when it is unknown, such as for snapshots or LATEST.
    /// </returns>
    public static Version? FindVersion(string? name, Dictionary<string, string> props) =>
        GameVersions.ParseVersion(name) ?? GameVersions.ParseVersion(props.GetValueOrDefault("env.VERSION"));

    /// <summary>
    /// Runs an ssh call and turns any ssh failure into a <see cref="BackendException"/> that keeps the original exception as its inner exception.
    /// </summary>
    /// <param name="call">The ssh call to run.</param>
    /// <returns>
    /// A task with the result of the call.
    /// </returns>
    /// <exception cref="BackendException">The ssh call failed.</exception>
    public static async Task<SshResult> SshAsync(Func<Task<SshResult>> call)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (SshFailedException e)
        {
            throw new BackendException(e.Message, e);
        }
    }

    /// <summary>
    /// Returns the output of a successful wrapper run, or throws the wrapper's refusal as a <see cref="BackendException"/> when the exit code is not zero.
    /// </summary>
    /// <param name="r">The result of the ssh call.</param>
    /// <returns>
    /// The output of the wrapper.
    /// </returns>
    /// <exception cref="BackendException">The exit code is not zero.</exception>
    public static string Output(SshResult r) => r.ExitCode == 0 ? r.Output
        : Clean(r.Output) is "unknown command" or "wrong number of arguments" ? throw new BackendException(WrapperOld)
        : throw new BackendException(Clean(r.Output));

    /// <summary>
    /// Removes the "mcwod: " prefix from a wrapper error text so that it can be shown to the user.
    /// </summary>
    /// <param name="output">The output of the wrapper.</param>
    /// <returns>
    /// The text without the prefix.
    /// </returns>
    public static string Clean(string output) => output.StartsWith("mcwod: ", StringComparison.Ordinal) ? output[7..] : output;

    /// <summary>
    /// Raises the event for the webhooks, so that a backup, disk or change result reaches the people watching.
    /// </summary>
    /// <param name="e">The event that happened.</param>
    public void Notify(WebhookEvent e) => Notable?.Invoke(this, e);

    /// <summary>
    /// Runs a change command such as a world selection or a property change on the server PC, and returns the wrapper's answer line.
    /// </summary>
    /// <param name="verb">The change verb, which is one of <see cref="ChangeVerbs"/>.</param>
    /// <param name="args">The arguments, one word each, where only the props-set value may contain spaces.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the answer line of the wrapper.
    /// </returns>
    /// <exception cref="BackendException">The arguments are bad, or the wrapper refused or failed, with its message.</exception>
    public async Task<string> ChangeAsync(string verb, IReadOnlyList<string> args, CancellationToken ct = default)
    {
        Check(verb, args);
        return await ApplyChangeAsync(verb, args, ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Runs an already checked change command. A restore has no time limit because a big world takes as long as it takes.
    /// </summary>
    /// <param name="verb">The change verb.</param>
    /// <param name="args">The arguments of the change verb.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <param name="input">The data for stdin, or null to send nothing.</param>
    /// <returns>
    /// A task with the answer line of the wrapper.
    /// </returns>
    /// <exception cref="BackendException">The wrapper refused or failed.</exception>
    public async Task<string> ApplyChangeAsync(string verb, IReadOnlyList<string> args, CancellationToken ct, byte[]? input = null)
    {
        _propsFlight = null;
        var words = verb == "props-set" ? args.Count - 1 : args.Count;
        var line = verb == "props-set" ? [.. args.Take(words), Escape(args[^1])] : args;

        line = await WithJavaAsync(verb, line, ct).ConfigureAwait(false);
        var limit = verb is "world-restore" or "world-restore-auto" ? Timeout.InfiniteTimeSpan : Change;

        var command = (verb + " " + string.Join(' ', line)).TrimEnd();
        var answer = await (input is null ? RunAsync(command, limit, ct) : PipeAsync(command, input, ct)).ConfigureAwait(false);
        if (verb == "world-delete")
        {
            // world gone, so are its saved rules, lists and pack states
            PlayerLists.Delete(Pending, args[0]);
        }
        else if (verb == "world-rename")
        {
            PlayerLists.Rename(Pending, args[0], args[1]);
        }

        // a made or restored world means the next start may go; after a delete the next read tells
        if (verb is "world-create" or "world-restore" or "world-restore-auto")
        {
            HasWorld = true;
        }
        else if (verb == "world-delete")
        {
            HasWorld = null;
        }

        _propsFlight = null;
        Changed?.Invoke(verb);
        return answer;
    }

    /// <summary>
    /// Reads the known server.properties keys with escapes decoded. Keys that start with env. hold compose settings, and the worlds key lists every world separated by a space.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the property keys and their values.
    /// </returns>
    /// <exception cref="BackendException">The wrapper failed.</exception>
    public async Task<Dictionary<string, string>> PropsAsync(CancellationToken ct = default)
    {
        var props = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var l in (await PropsLinesAsync(ct).ConfigureAwait(false)).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var i = l.IndexOf('=', StringComparison.Ordinal);
            if (i > 0)
            {
                props[l[..i]] = Escaped().Replace(l[(i + 1)..], m => m.Groups[1].Success ? ((char)int.Parse(m.Groups[1].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToString() : m.Groups[2].Value);
            }
        }

        // shortcut: kept in memory only, after a restart of McWOD an asleep PC shows the old limit until it wakes once
        foreach (var k in RamKeys)
        {
            if (props.TryGetValue(k, out var v))
            {
                _ram[k] = v;
            }
            else if (_ram.TryGetValue(k, out var old))
            {
                props[k] = old;
            }
        }

        PlayerLists.See(Pending, CurrentWorld(props));
        return props;
    }

    /// <summary>
    /// Reads the folder of the selected world from the server properties.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the name of the world folder.
    /// </returns>
    /// <exception cref="BackendException">The wrapper failed.</exception>
    public async Task<string> CurrentWorldAsync(CancellationToken ct) =>
        CurrentWorld(await PropsAsync(ct).ConfigureAwait(false));

    /// <summary>
    /// Finds the server version from the given name, or from the VERSION setting of the compose file, and throws when it is unknown.
    /// </summary>
    /// <param name="name">The version name from the status ping, or null when it is unknown.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the server version.
    /// </returns>
    /// <exception cref="BackendException">The version is unknown, such as for snapshots or LATEST.</exception>
    public Task<Version> VersionAsync(string? name, CancellationToken ct) => VersionAsync(name, null, ct);

    /// <summary>
    /// Finds the server version like <see cref="VersionAsync(string?, CancellationToken)"/>, but with the properties already read.
    /// </summary>
    /// <param name="name">The version name from the status ping, or null when it is unknown.</param>
    /// <param name="props">The server properties, or null to read them.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the server version.
    /// </returns>
    /// <exception cref="BackendException">The version is unknown, such as for snapshots or LATEST.</exception>
    public async Task<Version> VersionAsync(string? name, Dictionary<string, string>? props, CancellationToken ct)
    {
        if (GameVersions.ParseVersion(name) is { } v)
        {
            return v;
        }

        return FindVersion(name, props ?? await PropsAsync(ct).ConfigureAwait(false)) ?? throw new BackendException(VersionUnknown);
    }

    /// <summary>
    /// Runs one wrapper command over ssh and returns its output. Ssh trouble or a refusal by the wrapper throws.
    /// </summary>
    /// <param name="command">The wrapper command line.</param>
    /// <param name="timeout">The time limit of the call.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the output of the command.
    /// </returns>
    /// <exception cref="BackendException">Ssh failed or the wrapper refused.</exception>
    public async Task<string> RunAsync(string command, TimeSpan timeout, CancellationToken ct) =>
        Output(await SshAsync(() => Ssh.RunAsync(command, timeout, ct)).ConfigureAwait(false));

    /// <summary>
    /// Asks the wrapper what an uninstall would delete and keep, one line per item. It has no time limit because every backup is read.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the lines of the wrapper.
    /// </returns>
    /// <exception cref="BackendException">Ssh failed or the wrapper refused.</exception>
    public async Task<string> UninstallPlanAsync(CancellationToken ct) =>
        UninstallOutput(await SshAsync(() => Ssh.RunAsync("uninstall-plan", Timeout.InfiniteTimeSpan, ct)).ConfigureAwait(false));

    /// <summary>
    /// Removes McWOD from the server PC and reports the wrapper's progress line by line. It has no time limit, and when the connection breaks it goes on there, so a second call finishes it.
    /// </summary>
    /// <param name="line">The callback that receives each progress line of the wrapper.</param>
    /// <returns>
    /// A task that completes when the wrapper reports that it is done.
    /// </returns>
    /// <exception cref="BackendException">Ssh failed, with the ssh error as inner exception, or the wrapper refused.</exception>
    public async Task UninstallAsync(Action<string> line)
    {
        var last = string.Empty;
        var r = await SshAsync(() => Ssh.StreamAsync("uninstall", l => line(last = l))).ConfigureAwait(false);
        if (r.ExitCode == -1 || (r.ExitCode == 0 && last != "uninstalled"))
        {
            const string Lost = "the connection to the server PC broke";
            throw new BackendException(Lost, new SshFailedException(Lost));
        }

        UninstallOutput(r);
    }

    /// <summary>
    /// Runs one wrapper command and sends data to it on stdin, returning its output.
    /// </summary>
    /// <param name="command">The wrapper command line.</param>
    /// <param name="input">The data for stdin.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the output of the command.
    /// </returns>
    /// <exception cref="BackendException">Ssh failed or the wrapper refused.</exception>
    public async Task<string> PipeAsync(string command, byte[] input, CancellationToken ct)
    {
        using var stream = new MemoryStream(input);
        return Output(await SshAsync(() => Ssh.PipeAsync(command, stream, Long, ct)).ConfigureAwait(false));
    }

    // a wrapper from before these commands stays there until the next setup
    private static string UninstallOutput(SshResult r) =>
        r.ExitCode != 0 && Clean(r.Output) == "unknown command"
            ? throw new BackendException("the McWOD script on the server PC is too old for this, run mcwod setup once to renew it, nothing deleted")
            : Output(r);

    // server.properties is latin-1, \uXXXX works in every version
    private static string Escape(string v)
    {
        var sb = new StringBuilder(v.Length);
        foreach (var ch in v)
        {
            sb.Append(ch < 128 ? ch.ToString() : $"\\u{(int)ch:X4}");
        }

        return sb.ToString();
    }

    // minecraft writes https\://, the backslash is not part of the value
    [GeneratedRegex(@"\\(?:u([0-9A-Fa-f]{4})|(.))", RegexOptions.CultureInvariant)]
    private static partial Regex Escaped();

    // a version that is set also tells the wrapper which Java Mojang wants for it (LATEST: the wrapper asks at start)
    private async Task<IReadOnlyList<string>> WithJavaAsync(string verb, IReadOnlyList<string> line, CancellationToken ct)
    {
        var version = verb == "set-version" ? (line.Count > 0 ? line[0] : null) : line.FirstOrDefault(a => a.StartsWith("mc-version=", StringComparison.Ordinal))?[11..];
        if (_versions is null || version is null || version == "LATEST" || await _versions.JavaAsync(version, ct).ConfigureAwait(false) is not { } java)
        {
            return line;
        }

        return [.. line, verb == "set-version" ? java.ToString(CultureInfo.InvariantCulture) : $"mc-java={java}"];
    }

    private async Task<string> PropsLinesAsync(CancellationToken ct)
    {
        var flight = _propsFlight;
        if (flight is null)
        {
            flight = RunAsync("props-get", Short, CancellationToken.None);
            _propsFlight = flight;
        }

        try
        {
            return await flight.WaitAsync(ct).ConfigureAwait(false);
        }
        finally
        {
            if (ReferenceEquals(_propsFlight, flight))
            {
                _propsFlight = null;
            }
        }
    }
}
