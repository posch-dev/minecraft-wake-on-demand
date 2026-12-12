using McWod.Remote.Backend;

namespace McWod.Core.Tests.Power.Server;

internal sealed class FakeBackend : IServerBackend
{
    public Action? OnStart { get; set; }

    public Action? OnStop { get; set; }

    public Exception? StartError { get; set; }

    public Exception? StopError { get; set; }

    public ServerStatus Status { get; set; } = ServerStatus.Running;

    public Func<string>? OnRcon { get; set; }

    public Exception? RconError { get; set; }

    public int Starts { get; private set; }

    public int Stops { get; private set; }

    public int Suspends { get; private set; }

    public List<string> RconCommands { get; } = [];

    public string Tail { get; set; } = string.Empty;

    public Task StartAsync(CancellationToken ct = default)
    {
        Starts++;
        OnStart?.Invoke();
        return StartError is null ? Task.CompletedTask : Task.FromException(StartError);
    }

    public Task StopAsync(CancellationToken ct = default)
    {
        Stops++;
        OnStop?.Invoke();
        return StopError is null ? Task.CompletedTask : Task.FromException(StopError);
    }

    public Task<ServerStatus> StatusAsync(CancellationToken ct = default) => Task.FromResult(Status);

    public Task<string> RconAsync(string command, CancellationToken ct = default)
    {
        RconCommands.Add(command);
        return RconError is null ? Task.FromResult(OnRcon?.Invoke() ?? string.Empty) : Task.FromException<string>(RconError);
    }

    public Task<string> LogTailAsync(CancellationToken ct = default) => Task.FromResult(Tail);

    public Task SuspendAsync(CancellationToken ct = default)
    {
        Suspends++;
        return Task.CompletedTask;
    }
}
