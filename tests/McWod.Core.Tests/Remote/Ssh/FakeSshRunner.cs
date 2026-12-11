using McWod.Remote.Ssh;

namespace McWod.Core.Tests.Remote.Ssh;

/// <summary>fake ssh: logs commands, answers one fixed reply unless scripted or overridden.</summary>
internal class FakeSshRunner(string output = "", int exit = 0) : ISshRunner
{
    private static readonly TimeSpan Short = TimeSpan.FromSeconds(30);

    public List<string> Sent { get; } = [];

    public string Output { get; set; } = output;

    /// <summary>Gets or sets stdout lines for StreamAsync.</summary>
    public string[] Lines { get; set; } = [];

    /// <summary>Gets replies in order before the fixed one, a throwing one = ssh trouble.</summary>
    public Queue<Func<SshResult>> Script { get; } = [];

    /// <summary>Gets every run fails with this.</summary>
    public Exception? Throw { get; init; }

    /// <summary>Gets timeout of the last run.</summary>
    public TimeSpan Limit { get; private set; }

    /// <summary>Gets what PipeAsync got on stdin.</summary>
    public byte[] Piped { get; private set; } = [];

    /// <summary>Gets or sets stdout bytes for ReadAsync.</summary>
    public byte[] Download { get; set; } = [];

    public Task<SshResult> RunAsync(string command, TimeSpan timeout, CancellationToken ct = default)
    {
        Sent.Add(command);
        Limit = timeout;
        return Throw is null ? Task.FromResult(Reply(command)) : Task.FromException<SshResult>(Throw);
    }

    public Task<SshResult> PipeAsync(string command, Stream input, TimeSpan timeout, CancellationToken ct = default)
    {
        using var copy = new MemoryStream();
        input.CopyTo(copy);
        Piped = copy.ToArray();
        return RunAsync(command, timeout, ct);
    }

    public Task<SshResult> ReadAsync(string command, Stream output, CancellationToken ct = default)
    {
        output.Write(Download);
        return RunAsync(command, Short, ct);
    }

    public virtual Task<SshResult> StreamAsync(string command, Action<string> line, CancellationToken ct = default)
    {
        Sent.Add(command);
        foreach (var l in Lines)
        {
            line(l);
        }

        return Task.FromResult(Reply(command));
    }

    public virtual SshResult Reply(string command) => Script.Count > 0 ? Script.Dequeue()() : new SshResult(exit, Output);
}
