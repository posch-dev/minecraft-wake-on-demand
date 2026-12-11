using System.Text.RegularExpressions;
using McWod.Core;
using McWod.Core.Events;
using McWod.Remote.Ssh;

namespace McWod.Worlds.Admin;

/// <summary>
/// Handles the automatic backups: settings, list, running one now, downloading and testing an archive. Settings are changed with the backup-set verb of <see cref="ServerAdmin.ChangeAsync"/>.
/// </summary>
public sealed partial class BackupAdmin
{
    private const int MaxPollMisses = 12;

    private static readonly TimeSpan BackupPoll = TimeSpan.FromSeconds(5);

    private readonly AdminShell _shell;
    private int _backupsRunning;

    /// <summary>
    /// Initializes a new instance of the <see cref="BackupAdmin"/> class. It runs its calls through the given shared wrapper access.
    /// </summary>
    /// <param name="shell">The shared wrapper access.</param>
    internal BackupAdmin(AdminShell shell) => _shell = shell;

    /// <summary>
    /// Gets or sets the last backup trouble, which the next good backup clears.
    /// </summary>
    public BackupHealth Health { get; set; } = new();

    /// <summary>
    /// Gets a value indicating whether a backup run is in progress, either started now or run before sleep.
    /// </summary>
    public bool IsRunning => Volatile.Read(ref _backupsRunning) > 0;

    /// <summary>
    /// Gets the detached run of the last <see cref="NowAsync"/>. It ends with the backup and throws when the backup failed.
    /// </summary>
    internal Task LastRun { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Reads the backup settings and the automatic backup files, oldest first. It needs the compose backend.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the backup settings and the automatic backup files, oldest first.
    /// </returns>
    /// <exception cref="BackendException">The wrapper failed or the backend is not compose.</exception>
    public async Task<BackupOverview> ListAsync(CancellationToken ct = default) =>
        BackupOverview.Parse(await _shell.RunAsync("backup-get", AdminShell.Short, ct).ConfigureAwait(false));

    /// <summary>
    /// Starts a backup of the running server and returns at once. Polling goes on in the background without a limit, and <see cref="IsRunning"/> and <see cref="Health"/> follow it.
    /// </summary>
    /// <param name="ct">The token that cancels the start only.</param>
    /// <returns>
    /// A task with the answer of the wrapper to the start.
    /// </returns>
    /// <exception cref="BackendException">The server is not running, there is no backup service, or the backup could not start.</exception>
    public async Task<string> NowAsync(CancellationToken ct = default)
    {
        var started = await StartBackupAsync("backup-now now", ct).ConfigureAwait(false);
        LastRun = FinishBackupAsync(started, CancellationToken.None);
        _ = LastRun.ContinueWith(static t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
        return started;
    }

    /// <summary>
    /// Makes a backup of the stopped world after auto-sleep stopped the server, when backups are enabled and the world changed since the last one. The wrapper decides, and the call waits like <see cref="NowAsync"/>.
    /// </summary>
    /// <param name="ct">The token that stops the waiting, while the backup keeps running on the server.</param>
    /// <returns>
    /// A task that completes when the backup is done.
    /// </returns>
    /// <exception cref="BackendException">The backup failed.</exception>
    public Task AfterStopAsync(CancellationToken ct = default) => AwaitBackupAsync("backup-now sleep", ct);

    /// <summary>
    /// Streams one archive from the server PC into the output stream without parking it anywhere on the way.
    /// </summary>
    /// <param name="auto">True for an automatic backup from the compose backups folder; otherwise, false for a world backup from world-backups.</param>
    /// <param name="file">The archive name as listed.</param>
    /// <param name="output">The stream that receives the bytes.</param>
    /// <param name="ct">The token that cancels the download and drops the connection.</param>
    /// <returns>
    /// A task that completes when the whole archive is copied.
    /// </returns>
    /// <exception cref="BackendException">The name is bad, there is no such archive, or ssh failed.</exception>
    public async Task DownloadAsync(bool auto, string file, Stream output, CancellationToken ct = default)
    {
        if (!(auto ? AutoBackupName() : WorldBackupName()).IsMatch(file))
        {
            throw new BackendException("bad backup name");
        }

        var r = await AdminShell.SshAsync(() => _shell.Ssh.ReadAsync($"backup-download {(auto ? "auto" : "world")} {file}", output, ct)).ConfigureAwait(false);
        if (r.ExitCode != 0)
        {
            throw new BackendException(AdminShell.Clean(r.Output));
        }
    }

    /// <summary>
    /// Reads the newest finished archive through with tar -t and reports a broken one as backup_failed. Nothing happens while no archive exists.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the answer of the wrapper.
    /// </returns>
    /// <exception cref="BackendException">The archive is broken, which is also reported, or ssh or the wrapper failed, which is not reported.</exception>
    public async Task<string> CheckAsync(CancellationToken ct = default)
    {
        const string Broken = "backup check failed ";
        try
        {
            var answer = await _shell.RunAsync("backup-check", AdminShell.Long, ct).ConfigureAwait(false);
            if (answer.StartsWith("backup ok ", StringComparison.Ordinal))
            {
                Health = Health with { CheckedAt = _shell.Time.GetUtcNow(), CheckedFile = answer.Trim()["backup ok ".Length..], CheckOk = true };
            }

            return answer;
        }
        catch (BackendException e) when (e.InnerException is null && e.Message.StartsWith(Broken, StringComparison.Ordinal))
        {
            Report("backup_failed", "newest backup is broken");
            Health = Health with { CheckedAt = _shell.Time.GetUtcNow(), CheckedFile = e.Message[Broken.Length..], CheckOk = false };
            throw;
        }
    }

    /// <summary>
    /// Tells the webhooks about a backup result. A failure also goes into <see cref="Health"/>, and a success clears it.
    /// </summary>
    /// <param name="name">The event name, backup_failed or backup_done.</param>
    /// <param name="reason">The reason of the failure, which is only given for a failed backup.</param>
    public void Report(string name, string? reason = null)
    {
        var now = _shell.Time.GetUtcNow();
        Health = name == "backup_failed" ? Health with { Problem = reason ?? "backup failed", ProblemSince = now } : Health with { Problem = null, ProblemSince = null };
        _shell.Notify(new WebhookEvent { Name = name, Time = now, Reason = reason });
    }

    private static bool IsDone(string answer) => answer.Trim() == "backup done";

    // same names as the wrapper takes, no path
    [GeneratedRegex(@"^[A-Za-z0-9_-]{1,32}-[0-9]{8}-[0-9]{6}\.tar\.gz\z", RegexOptions.CultureInvariant)]
    private static partial Regex AutoBackupName();

    [GeneratedRegex("^" + WorldName.Rule + @"-[0-9]{8}-[0-9]{6}\.tar\.gz\z", RegexOptions.CultureInvariant)]
    private static partial Regex WorldBackupName();

    // a failed run (also one that never started) is news, a cancelled wait is not (the backup goes on)
    private async Task<string> AwaitBackupAsync(string start, CancellationToken ct) =>
        await FinishBackupAsync(await StartBackupAsync(start, ct).ConfigureAwait(false), ct).ConfigureAwait(false);

    // the running flag goes up here, FinishBackupAsync lowers it; a start that fails lowers it itself
    private async Task<string> StartBackupAsync(string start, CancellationToken ct)
    {
        Interlocked.Increment(ref _backupsRunning);
        var started = false;
        try
        {
            var answer = await _shell.RunAsync(start, AdminShell.Short, ct).ConfigureAwait(false);
            started = true;
            if (answer.Trim() == "backup started")
            {
                _shell.Notify(new WebhookEvent { Name = "backup_started", Time = _shell.Time.GetUtcNow() });
            }

            return answer;
        }
        catch (BackendException e)
        {
            ReportFailed(e);
            throw;
        }
        finally
        {
            if (!started)
            {
                Interlocked.Decrement(ref _backupsRunning);
            }
        }
    }

    private async Task<string> FinishBackupAsync(string started, CancellationToken ct)
    {
        try
        {
            var answer = await PollBackupAsync(started, ct).ConfigureAwait(false);
            if (IsDone(answer))
            {
                Report("backup_done");
            }

            return answer;
        }
        catch (BackendException e)
        {
            ReportFailed(e);
            throw;
        }
        finally
        {
            Interlocked.Decrement(ref _backupsRunning);
        }
    }

    private void ReportFailed(BackendException e) => Report("backup_failed", e.Message == "backup failed" ? null : e.Message);

    // started = poll the status command; a few ssh hiccups in a row are fine, a dead backup process is not
    private async Task<string> PollBackupAsync(string started, CancellationToken ct)
    {
        var answer = started;
        for (var misses = 0; answer.Trim() is "backup started" or "backup running" or "";)
        {
            await Task.Delay(BackupPoll, _shell.Time, ct).ConfigureAwait(false);
            try
            {
                answer = await _shell.RunAsync("backup-status", AdminShell.Short, ct).ConfigureAwait(false);
                misses = 0;
            }
            catch (BackendException e) when (e.InnerException is SshFailedException && ++misses < MaxPollMisses)
            {
                answer = string.Empty;
            }
        }

        return answer;
    }
}
