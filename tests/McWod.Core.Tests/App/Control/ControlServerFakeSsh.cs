using McWod.Core.Tests.Remote.Ssh;
using McWod.Remote.Ssh;

namespace McWod.Core.Tests.App.Control;

internal sealed class ControlServerFakeSsh : FakeSshRunner
{
    public Dictionary<string, SshResult> Answers { get; } = [];

    public TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override SshResult Reply(string command) => Answers.GetValueOrDefault(command) ?? new SshResult(0, string.Empty);

    // like tail -F: lines, then wait until the connection is dropped
    public override async Task<SshResult> StreamAsync(string command, Action<string> line, CancellationToken ct = default)
    {
        if (Answers.TryGetValue(command, out var fail))
        {
            return fail;
        }

        foreach (var l in Lines)
        {
            line(l);
        }

        try
        {
            await Task.Delay(Timeout.Infinite, ct);
        }
        catch (OperationCanceledException)
        {
            Cancelled.TrySetResult();
        }

        return new SshResult(-1, string.Empty);
    }
}
