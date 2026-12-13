using McWod.App.Uninstall;
using McWod.Core;
using McWod.Core.Events;
using McWod.Host.Update;
using Microsoft.Extensions.Logging;

namespace McWod.App.Monitors;

/// <summary>
/// Looks for new releases, announces them, starts Auto Update when it is safe and reports how the last swap ended.
/// </summary>
public sealed partial class UpdateWatch
{
    private static readonly TimeSpan Tick = TimeSpan.FromHours(1);
    private static readonly TimeSpan CheckEvery = TimeSpan.FromDays(1);
    private static readonly TimeSpan AnswerWithin = TimeSpan.FromMinutes(30);

    private readonly Updater _updater;
    private readonly DeviceCleanup _device;
    private readonly string _dataDir;
    private readonly string _current;
    private readonly Func<bool> _auto;
    private readonly Func<bool> _idle;
    private readonly Action<WebhookEvent> _notify;
    private readonly TimeProvider _time;
    private readonly ILogger<UpdateWatch> _log;
    private DateTimeOffset _lastCheck = DateTimeOffset.MinValue;
    private string? _told;
    private string? _requested;
    private DateTimeOffset? _askedAt;
    private string? _rawBefore;

    /// <summary>
    /// Initializes a new instance of the <see cref="UpdateWatch"/> class. It needs the updater, the device cleanup, the data folder and the running version.
    /// </summary>
    /// <param name="updater">The release lookup.</param>
    /// <param name="device">The device that receives the helper request.</param>
    /// <param name="dataDir">The folder of config.yml, which holds .update-result.</param>
    /// <param name="current">The running version.</param>
    /// <param name="auto">The function that returns the current value of update.auto.</param>
    /// <param name="idle">The function that returns true when nobody plays and no start, stop, backup, restore, uninstall or join wait is running.</param>
    /// <param name="notify">The callback that sends webhook and history notifications.</param>
    /// <param name="time">The clock, replaced by a fake in tests.</param>
    /// <param name="log">The logger for this class.</param>
    public UpdateWatch(Updater updater, DeviceCleanup device, string dataDir, string current, Func<bool> auto, Func<bool> idle, Action<WebhookEvent> notify, TimeProvider time, ILogger<UpdateWatch> log)
    {
        _updater = updater;
        _device = device;
        _dataDir = dataDir;
        _current = current;
        _auto = auto;
        _idle = idle;
        _notify = notify;
        _time = time;
        _log = log;
        Result = UpdateResult.Read(dataDir)?.Result;
    }

    /// <summary>
    /// Gets the running version.
    /// </summary>
    public string Current => _current;

    /// <summary>
    /// Gets the instructions for updating by hand when no helper is there, or null if the helper does it.
    /// </summary>
    public string? Manual => _device.UpdateManual;

    /// <summary>
    /// Gets the newer release, or null if the app is up to date or has not looked yet.
    /// </summary>
    public ReleaseInfo? Latest { get; private set; }

    /// <summary>
    /// Gets how the last swap ended, or null if there was none.
    /// </summary>
    public UpdateResult? Result { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the newer release is a new major version, which only starts by button.
    /// </summary>
    public bool Major => Latest is { } l && AutoUpdate.IsMajor(l.Version, _current);

    /// <summary>
    /// Checks for updates every hour until cancelled.
    /// </summary>
    /// <param name="ct">The token that cancels the loop.</param>
    /// <returns>
    /// A task that completes when the token is cancelled.
    /// </returns>
    public Task RunAsync(CancellationToken ct) => BackgroundTask.EveryAsync(Tick, _time, () => PollAsync(ct), ct);

    /// <summary>
    /// Handles the "Update now" button, also for a major version or one that was rolled back, and returns the answer text.
    /// </summary>
    /// <returns>
    /// The version that was requested.
    /// </returns>
    /// <exception cref="BackendException">Thrown when there is no update, no helper, or the request could not be written.</exception>
    public string Request()
    {
        if (Latest is not { } l)
        {
            throw new BackendException("no update available");
        }

        if (_device.UpdateManual is { } manual)
        {
            throw new BackendException(manual);
        }

        Start(l.Version);
        return l.Version;
    }

    /// <summary>
    /// Runs one round: reports the last result, asks GitHub once a day and starts the update if everything is calm.
    /// </summary>
    /// <param name="ct">The token that cancels the poll.</param>
    /// <returns>
    /// A task that completes when the poll is done.
    /// </returns>
    internal async Task PollAsync(CancellationToken ct)
    {
        ReportResult();
        CheckAnswer();
        if (OperatingSystem.IsWindows())
        {
            return; // the updater swaps files through a Linux helper
        }

        var now = _time.GetUtcNow();
        if (now - _lastCheck >= CheckEvery)
        {
            try
            {
                Latest = await _updater.NewerAsync(ct).ConfigureAwait(false);
                _lastCheck = now;
            }
            catch (HttpRequestException e)
            {
                LogCheckFailed(_log, e.Message);
                return;
            }
        }

        if (Latest is not { } l)
        {
            return;
        }

        if (l.Version != _told)
        {
            _told = l.Version;
            _notify(new WebhookEvent { Name = "update_available", Time = now, Version = l.Version, CurrentVersion = _current });
        }

        // once per run: the helper may still be at it, and a failed swap must not be tried again every hour
        if (_auto() && _device.UpdateManual is null && _requested != l.Version && AutoUpdate.Ready(l, _current, now, Result is { Bad: true } r ? r.Version : null, _idle()))
        {
            Start(l.Version);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Update check failed: {Reason}")]
    private static partial void LogCheckFailed(ILogger logger, string reason);

    private void Start(string version)
    {
        try
        {
            _rawBefore = UpdateResult.Read(_dataDir)?.Raw;
            _device.RequestUpdate(version);
            _requested = version;
            _askedAt = _time.GetUtcNow();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new BackendException($"could not ask the helper: {e.Message}");
        }
    }

    // a helper too old for "update" drops the request without a result, silence is a failure too
    private void CheckAnswer()
    {
        if (_askedAt is not { } at || UpdateResult.Read(_dataDir)?.Raw != _rawBefore)
        {
            _askedAt = null;
            return;
        }

        if (_time.GetUtcNow() - at < AnswerWithin)
        {
            return;
        }

        _askedAt = null;
        Result = new UpdateResult(_requested!, _current, "refused", "the helper on the device did not answer");
        _notify(new WebhookEvent { Name = "update_failed", Time = _time.GetUtcNow(), Version = _requested, Reason = Result.Reason });
    }

    // each .update-result once, also after the restart the swap itself caused
    private void ReportResult()
    {
        if (UpdateResult.Read(_dataDir) is not var (r, raw))
        {
            return;
        }

        Result = r;
        var seen = Path.Combine(_dataDir, ".update-result-seen");
        try
        {
            if (File.Exists(seen) && File.ReadAllText(seen) == raw)
            {
                return;
            }

            File.WriteAllText(seen, raw);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return; // no marker, no report: better silent than the same webhook every hour
        }

        var name = r.Result switch { "rolled_back" => "update_rolled_back", "refused" or "rollback_failed" => "update_failed", _ => null };
        if (name is not null)
        {
            _notify(new WebhookEvent { Name = name, Time = _time.GetUtcNow(), Version = r.Version, Reason = r.Result == "rollback_failed" ? $"{r.Reason}, the old version could not be put back yet" : r.Reason });
        }
    }
}
