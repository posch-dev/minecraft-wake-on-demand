using McWod.Remote.Backend;

namespace McWod.Core.Tests.Look;

/// <summary>answers rcon per command, an unknown one like vanilla.</summary>
internal sealed class MotdRcon : IServerBackend
{
    private readonly FakeBackend _rest = new();

    public Dictionary<string, string> Answers { get; } = [];

    public int Asked { get; private set; }

    public Task StartAsync(CancellationToken ct = default) => _rest.StartAsync(ct);

    public Task StopAsync(CancellationToken ct = default) => _rest.StopAsync(ct);

    public Task<ServerStatus> StatusAsync(CancellationToken ct = default) => _rest.StatusAsync(ct);

    public Task SuspendAsync(CancellationToken ct = default) => _rest.SuspendAsync(ct);

    public Task<string> RconAsync(string command, CancellationToken ct = default)
    {
        Asked++;
        return Task.FromResult(Answers.GetValueOrDefault(command, "Unknown or incomplete command, see below for error"));
    }
}
