using McWod.App.Control;
using McWod.Core;
using McWod.Power.Server;
using McWod.Remote.Ssh;
using McWod.Worlds.Admin;

namespace McWod.App.Uninstall;

/// <summary>
/// Runs the uninstall for CLI and web in the background: the server PC first (which needs the SSH key), then this device.
/// </summary>
public sealed class UninstallFlow
{
    /// <summary>
    /// Gets the word the user has to type to confirm the uninstall.
    /// </summary>
    public const string Word = "uninstall";

    private const string Keep = "keep backup ";
    private const string Nothing = "nothing deleted";

    private readonly ServerInstance _server;
    private readonly ServerAdmin _admin;
    private readonly DeviceCleanup _device;
    private readonly UninstallMark _mark;
    private readonly TimeProvider _time;
    private readonly Lock _lock = new();
    private readonly List<string> _steps = [];
    private UninstallPhase _phase;
    private string? _reason;

    /// <summary>
    /// Initializes a new instance of the <see cref="UninstallFlow"/> class. With the server PC part already done, nothing wakes the server PC anymore.
    /// </summary>
    /// <param name="server">The server instance, which is locked while the uninstall runs.</param>
    /// <param name="admin">The wrapper around the server admin commands.</param>
    /// <param name="device">The cleanup of this device.</param>
    /// <param name="mark">The mark of how far an earlier run came.</param>
    /// <param name="time">The clock used for the waiting.</param>
    public UninstallFlow(ServerInstance server, ServerAdmin admin, DeviceCleanup device, UninstallMark mark, TimeProvider time)
    {
        _server = server;
        _admin = admin;
        _device = device;
        _mark = mark;
        _time = time;
        if (mark.ServerDone)
        {
            server.LockForUninstall();
        }
    }

    /// <summary>
    /// Gets or sets the time CLI and web get to fetch the result before McWOD is gone.
    /// </summary>
    internal TimeSpan DeviceDelay { get; set; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// Gets the running uninstall task, for tests.
    /// </summary>
    internal Task Running { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Returns what would go and what stays, waking the server PC for it. It changes nothing.
    /// </summary>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns>
    /// A task with the status and the lists of what would go and what stays.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the server PC is not reachable or refuses.</exception>
    public async Task<UninstallReply> PlanAsync(CancellationToken ct)
    {
        string[] plan = [];
        if (!_mark.ServerDone)
        {
            await ReachAsync(ct).ConfigureAwait(false);
            plan = (await _admin.UninstallPlanAsync(ct).ConfigureAwait(false)).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        }

        var reply = Status();
        reply.Word = Word;
        reply.ServerPlan = plan;
        reply.DevicePlan = [.. _device.Lines];
        return reply;
    }

    /// <summary>
    /// Starts the uninstall, or goes on where the last run stopped.
    /// </summary>
    /// <param name="word">The word the user typed to confirm.</param>
    /// <returns>
    /// The status right after the start.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the word is wrong or something else is running.</exception>
    public UninstallReply Start(string word)
    {
        if (word != Word)
        {
            throw new BackendException($"type {Word} to confirm");
        }

        lock (_lock)
        {
            if (_phase is UninstallPhase.Server or UninstallPhase.Device)
            {
                throw new BackendException("an uninstall is running already");
            }

            if (_admin.Background.Busy is not null || _admin.Backups.IsRunning)
            {
                throw new BackendException(_admin.Backups.IsRunning ? "wait for the backup" : "wait for the change");
            }

            _steps.Clear();
            _reason = null;
            _phase = _mark.ServerDone ? UninstallPhase.Device : UninstallPhase.Server;
        }

        Running = Task.Run(RunAsync);
        return Status();
    }

    /// <summary>
    /// Reports how far the uninstall has come, for the progress view.
    /// </summary>
    /// <returns>
    /// The phase, the steps so far and the backups that stay.
    /// </returns>
    public UninstallReply Status()
    {
        lock (_lock)
        {
            return new UninstallReply
            {
                Ok = true,
                Phase = _phase.ToString().ToLowerInvariant(),
                ServerDone = _mark.ServerDone,
                Steps = [.. _steps],
                Backups = new(_mark.Backups),
                Reason = _reason,
                Manual = _device.Manual,
            };
        }
    }

    private async Task RunAsync()
    {
        try
        {
            if (!_mark.ServerDone)
            {
                await _server.UninstallAsync(ServerPartAsync).ConfigureAwait(false);
            }

            await DevicePartAsync().ConfigureAwait(false);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            To(UninstallPhase.Failed, e.Message);
        }
    }

    private async Task ServerPartAsync()
    {
        Step("Connecting to the server PC");
        await ReachAsync(CancellationToken.None).ConfigureAwait(false);
        var first = !_mark.Begun;
        _mark.Begin();
        Step("Removing McWOD from the server PC, this can take a while");
        try
        {
            await _admin.UninstallAsync(ServerLine).ConfigureAwait(false);
        }
        catch (BackendException e) when (first && e.InnerException is null && e.Message.EndsWith(Nothing, StringComparison.Ordinal))
        {
            lock (_lock)
            {
                _mark.Drop();
            }

            throw;
        }
        catch (BackendException e) when (e.InnerException is SshFailedException)
        {
            throw new BackendException(Unsure(e.Message), e);
        }

        _mark.Finish();
        Step("The server PC is done");
    }

    // awake and the key login works, so a later ssh error means the connection broke on the way
    private async Task ReachAsync(CancellationToken ct)
    {
        if (!await _server.WakePcAsync(ct).ConfigureAwait(false))
        {
            throw new BackendException(_mark.Begun ? Unsure("the server PC does not answer") : Unreached("the server PC does not answer"));
        }

        try
        {
            await _admin.UninstallLoginAsync(ct).ConfigureAwait(false);
        }
        catch (BackendException e) when (e.InnerException is SshFailedException)
        {
            throw new BackendException(_mark.Begun ? Unsure(e.Message) : Unreached(e.Message), e);
        }
    }

    private string Unreached(string why) => $"{why}, {Nothing}. Try again when it is back. {_device.OnlyHere}";

    private string Unsure(string why) =>
        $"{why}. An uninstall has begun on the server PC and goes on there without this connection, nothing was deleted on this device. Try again in a few minutes. "
        + $"If the login keeps failing, look on the server PC: is ~/{SshSetup.RemoteDir}/mcwod-wrapper.sh gone, it is done there. {_device.OnlyHere}";

    private async Task DevicePartAsync()
    {
        if (_device.Manual is not null)
        {
            To(UninstallPhase.Manual);
            return;
        }

        To(UninstallPhase.Device);
        Step("Removing McWOD from this device");
        await Task.Delay(DeviceDelay, _time).ConfigureAwait(false);
        await _device.RequestAsync(_time).ConfigureAwait(false);
    }

    private void ServerLine(string line)
    {
        lock (_lock)
        {
            _steps.Add(line);
            if (!line.StartsWith(Keep, StringComparison.Ordinal) || line[Keep.Length..].Split(' ', 2) is not [var world, var file])
            {
                return;
            }

            _mark.Backups[world] = file;
            try
            {
                _mark.Save();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // written again at the end, a throw here would cut the connection
            }
        }
    }

    private void Step(string text)
    {
        lock (_lock)
        {
            _steps.Add(text);
        }
    }

    private void To(UninstallPhase phase, string? reason = null)
    {
        lock (_lock)
        {
            _phase = phase;
            _reason = reason;
        }
    }
}
