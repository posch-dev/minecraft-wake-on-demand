using McWod.Host.Net;

namespace McWod.Web;

/// <summary>
/// Describes what a background job of the setup is doing, such as scan, MAC detection or ssh setup. The Mojang download has its own state.
/// </summary>
internal sealed record SetupJobState
{
    /// <summary>
    /// Gets the job number, which counts up per started job. Zero means no job has started yet.
    /// </summary>
    public int Id { get; init; }

    /// <summary>
    /// Gets the kind of job, which is scan, detect or ssh.
    /// </summary>
    public string Kind { get; init; } = string.Empty;

    /// <summary>
    /// Gets a value indicating whether the job is still working.
    /// </summary>
    public bool Running { get; init; }

    /// <summary>
    /// Gets the progress text while the job runs and the result text when it is done.
    /// </summary>
    public string Text { get; init; } = string.Empty;

    /// <summary>
    /// Gets why the job failed. Null means it has not failed so far.
    /// </summary>
    public string? Error { get; init; }

    /// <summary>
    /// Gets the devices found by a scan job. Null for other kinds of job.
    /// </summary>
    public IReadOnlyList<ScanHit>? Hits { get; init; }

    /// <summary>
    /// Gets the MAC address found by a detect job. Null for other kinds of job.
    /// </summary>
    public string? Mac { get; init; }

    /// <summary>
    /// Gets the host key an ssh job waits for an answer to. Null when no answer is pending.
    /// </summary>
    public HostKeyAsk? HostKey { get; init; }
}
