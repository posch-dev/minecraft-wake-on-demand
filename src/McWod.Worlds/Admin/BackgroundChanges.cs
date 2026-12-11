using McWod.Core;
using McWod.Core.Events;

namespace McWod.Worlds.Admin;

/// <summary>
/// Runs risky changes such as a version or type switch or a world delete in the background, one at a time, and keeps how the last one ended.
/// </summary>
public sealed class BackgroundChanges
{
    private const string TypeAndVersion = "set-type-version";

    private static readonly HashSet<string> BackgroundVerbs = new(StringComparer.Ordinal) { "set-version", "set-type", TypeAndVersion, "world-delete" };

    private readonly Lock _changeLock = new();
    private readonly AdminShell _shell;

    /// <summary>
    /// Initializes a new instance of the <see cref="BackgroundChanges"/> class. It runs its changes through the given shared wrapper access.
    /// </summary>
    /// <param name="shell">The shared wrapper access.</param>
    internal BackgroundChanges(AdminShell shell) => _shell = shell;

    /// <summary>
    /// Gets the commands that <see cref="Start"/> takes instead of <see cref="ServerAdmin.ChangeAsync"/>.
    /// </summary>
    public static IReadOnlySet<string> Verbs => BackgroundVerbs;

    /// <summary>
    /// Gets a text that tells what runs now, such as "Changing version...". Null means nothing runs.
    /// </summary>
    public string? Busy { get; private set; }

    /// <summary>
    /// Gets how the last background change ended, or null when none has ended yet.
    /// </summary>
    public string? Result { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the last finished background change ended in an error. It is false while none has finished.
    /// </summary>
    public bool Failed { get; private set; }

    /// <summary>
    /// Gets the steps of the last change that went through, such as set-type and set-version. A step that went through counts even when a later step failed.
    /// </summary>
    public IReadOnlyList<string> Done { get; private set; } = [];

    /// <summary>
    /// Gets when the last background change ended, or null when none has ended yet.
    /// </summary>
    public DateTimeOffset? EndedAt { get; private set; }

    /// <summary>
    /// Gets the running change, so that tests can wait for it.
    /// </summary>
    internal Task Running { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Checks the arguments and starts the change on its own, so that the result arrives later as a change_done or change_failed event. Throws when the arguments are bad or another change still runs.
    /// </summary>
    /// <param name="verb">The command, which is one of <see cref="Verbs"/>.</param>
    /// <param name="args">The arguments as for <see cref="ServerAdmin.ChangeAsync"/>, where set-type-version takes the type and then the version.</param>
    /// <returns>
    /// The text "accepted" once the change has started.
    /// </returns>
    /// <exception cref="BackendException">The arguments are bad or another change still runs.</exception>
    public string Start(string verb, IReadOnlyList<string> args)
    {
        if (!BackgroundVerbs.Contains(verb))
        {
            throw new BackendException($"unknown command {verb}");
        }

        Steps(verb, args).ToList().ForEach(s => AdminShell.Check(s.Verb, s.Args));

        lock (_changeLock)
        {
            if (Busy is not null)
            {
                throw new BackendException($"another change is running: {Busy}");
            }

            Busy = verb switch
            {
                "set-version" => "Changing version...",
                "set-type" => "Changing type...",
                TypeAndVersion => "Changing type and version...",
                _ => $"Deleting world {WorldName.Shown(args[0])}...",
            };
        }

        Running = Task.Run(() => RunChangeAsync(verb, args));
        return "accepted";
    }

    // type goes first, the version has to fit it
    private static (string Verb, string[] Args)[] Steps(string verb, IReadOnlyList<string> args) =>
        verb == TypeAndVersion
            ? args.Count == 2 ? [("set-type", [args[0]]), ("set-version", [args[1]])] : throw new BackendException("bad argument")
            : [(verb, [.. args])];

    // shortcut: no cancel token, a quit mid-run leaves the wrapper's change to finish or fail on its own
    private async Task RunChangeAsync(string verb, IReadOnlyList<string> args)
    {
        var done = new List<string>();
        var steps = new List<string>();
        foreach (var (step, stepArgs) in Steps(verb, args))
        {
            var (what, text) = step switch
            {
                "set-version" => ($"version {stepArgs[0]}", $"Version set to {stepArgs[0]}"),
                "set-type" => ($"type {stepArgs[0]}", $"Type set to {stepArgs[0]}"),
                _ => ($"world {stepArgs[0]}", $"World {stepArgs[0]} deleted"),
            };
            try
            {
                await _shell.ApplyChangeAsync(step, stepArgs, CancellationToken.None).ConfigureAwait(false);
                done.Add(text);
                steps.Add(step);
            }
            catch (BackendException e)
            {
                // 2nd step failed: say what did go through
                Finish(false, string.Join("; ", [.. done, $"{what} not changed: {e.Message}"]), steps);
                return;
            }
        }

        Finish(true, string.Join("; ", done), steps);
    }

    private void Finish(bool ok, string text, List<string> steps)
    {
        var now = _shell.Time.GetUtcNow();
        lock (_changeLock)
        {
            Result = text;
            Failed = !ok;
            Done = steps;
            EndedAt = now;
            Busy = null;
        }

        _shell.Notify(new WebhookEvent { Name = ok ? "change_done" : "change_failed", Time = now, Reason = text });
    }
}
