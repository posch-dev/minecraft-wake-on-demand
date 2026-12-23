namespace McWod.Core.Tests.Remote.Ssh;

internal sealed class FakeConnection : IDisposable
{
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public bool Alive { get; set; } = true;

    public Task Closed => _closed.Task;

    public void Dispose() => _closed.TrySetResult();
}
