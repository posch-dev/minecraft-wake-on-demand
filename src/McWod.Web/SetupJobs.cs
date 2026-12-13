using McWod.App.Check;
using McWod.App.Look;
using McWod.Core;
using McWod.Core.Config;
using Microsoft.Extensions.Logging.Abstractions;

namespace McWod.Web;

/// <summary>
/// Runs the setup's background jobs, one at a time, and the page polls it. It does the same work as the buttons of the setup page.
/// </summary>
/// <param name="detect">A function that resolves an IP address to a MAC address, or to null when none is found.</param>
/// <param name="stopping">A token that is cancelled when the application shuts down.</param>
internal sealed class SetupJobs(Func<string, Task<string?>> detect, CancellationToken stopping)
{
    private static readonly TimeSpan KeyAnswerTime = TimeSpan.FromMinutes(5);
    private readonly Lock _lock = new();
    private SetupJobState _state = new();
    private TaskCompletionSource<bool>? _trust;
    private SetupJobState _mojang = new();
    private bool _mojangStarted;
    private string? _access;

    /// <summary>
    /// Gets the state of the current job. It is empty before the first job starts.
    /// </summary>
    public SetupJobState State
    {
        get
        {
            lock (_lock)
            {
                return _state;
            }
        }
    }

    /// <summary>
    /// Gets how the last ssh step ended, for the summary. Null means it never ran.
    /// </summary>
    public string? Access
    {
        get
        {
            lock (_lock)
            {
                return _access;
            }
        }
    }

    /// <summary>
    /// Gets the state of the Mojang download, which has its own slot beside the one job.
    /// </summary>
    public SetupJobState Mojang
    {
        get
        {
            lock (_lock)
            {
                return _mojang;
            }
        }
    }

    /// <summary>
    /// Starts a scan of every local network.
    /// </summary>
    /// <returns>
    /// The state of the started job, or null when another job is running.
    /// </returns>
    public SetupJobState? StartScan() => Start("scan", "Starting scan...", async () =>
    {
        var (hits, message) = await HostLookup.ScanAsync(text => Update(s => s with { Text = text }), stopping).ConfigureAwait(false);
        Update(s => s with { Hits = hits });
        return message;
    });

    /// <summary>
    /// Starts reading the MAC address of a PC that is switched on.
    /// </summary>
    /// <param name="ip">The IPv4 address of the server PC.</param>
    /// <returns>
    /// The state of the started job, or null when another job is running.
    /// </returns>
    public SetupJobState? StartDetect(string ip) => Start("detect", "Looking for the MAC address...", async () =>
    {
        var mac = await detect(ip).ConfigureAwait(false) ?? throw new InvalidOperationException(HostLookup.MacNotFound);
        Update(s => s with { Mac = mac });
        return $"Found {mac}";
    });

    /// <summary>
    /// Starts signing in with the password and setting up the restricted access of McWOD.
    /// </summary>
    /// <param name="d">The draft holding the server IP and the user.</param>
    /// <param name="password">The password of the server PC user, used once.</param>
    /// <returns>
    /// The state of the started job, or null when another job is running.
    /// </returns>
    public SetupJobState? StartSsh(ConfigDraft d, string password)
    {
        string host = d.Ip.Trim(), user = d.SshUser.Trim(), container = d.ToConfig().Servers[0].ContainerName;
        return Start("ssh", $"Signing in to {host} as {user} and setting up McWOD's access...", () => Task.Run(() =>
        {
            lock (_lock)
            {
                _access = null;
            }

            try
            {
                AccessSetup.Install(host, d.SshPort, user, password, container, AskHostKey);
            }
            catch (AccessFailedException e)
            {
                var why = e.Message;
                lock (_lock)
                {
                    _access = "McWOD access NOT set up: " + why;
                }

                throw new InvalidOperationException(why, e);
            }

            lock (_lock)
            {
                _access = "McWOD access set up";
            }

            return "Done, McWOD can now reach the server PC on its own.";
        }));
    }

    /// <summary>
    /// Loads what comes from Mojang into the data directory, so the service finds it there. A failure is only a note.
    /// </summary>
    /// <param name="dataDir">The data directory, the same cache as at runtime.</param>
    /// <param name="http">The client for Mojang, which needs a long timeout for the jar.</param>
    /// <returns>
    /// The state of the job, which is started only on the first call.
    /// </returns>
    public SetupJobState StartMojang(string dataDir, HttpClient http)
    {
        lock (_lock)
        {
            if (_mojangStarted)
            {
                return _mojang;
            }

            _mojangStarted = true;
            _mojang = new SetupJobState { Id = 1, Kind = "mojang", Running = true, Text = "Loading item pictures, icon and version list from Mojang..." };
        }

        _ = Task.Run(async () =>
        {
            var text = await MojangFiles.LoadAsync(dataDir, http, stopping).ConfigureAwait(false);
            lock (_lock)
            {
                _mojang = _mojang with { Running = false, Text = text };
            }
        });
        return _mojang;
    }

    /// <summary>
    /// Answers the host key question of the running ssh job.
    /// </summary>
    /// <param name="yes">True to trust the key; otherwise, false.</param>
    public void Trust(bool yes)
    {
        lock (_lock)
        {
            _trust?.TrySetResult(yes);
        }
    }

    private SetupJobState? Start(string kind, string text, Func<Task<string>> work)
    {
        SetupJobState first;
        lock (_lock)
        {
            if (_state.Running)
            {
                return null;
            }

            first = _state = new SetupJobState { Id = _state.Id + 1, Kind = kind, Running = true, Text = text };
        }

        _ = Task.Run(async () =>
        {
            string? result = null, error = null;
            try
            {
                result = await work().ConfigureAwait(false);
            }
            catch (Exception e) when (e is not OutOfMemoryException)
            {
                error = e.Message;
            }

            Update(s => s with { Running = false, Text = result ?? s.Text, Error = error, HostKey = null });
        });
        return first;
    }

    // blocks the ssh thread until the page answered, no answer = no
    private bool AskHostKey(string type, string fingerprint)
    {
        var answer = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_lock)
        {
            _trust = answer;
            _state = _state with { HostKey = new HostKeyAsk(type, fingerprint) };
        }

        var yes = answer.Task.Wait(KeyAnswerTime, stopping) && answer.Task.Result;
        Update(s => s with { HostKey = null });
        return yes;
    }

    private void Update(Func<SetupJobState, SetupJobState> change)
    {
        lock (_lock)
        {
            _state = change(_state);
        }
    }
}
