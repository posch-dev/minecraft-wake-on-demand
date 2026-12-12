using McWod.Minecraft.Server;
using McWod.Power.Server;

namespace McWod.Core.Tests.Power.Server;

internal sealed class FakeNet : IServerNetwork
{
    public bool HostUp { get; set; }

    public Func<bool>? HostUpFunc { get; set; }

    public Action? OnWake { get; set; }

    public ServerVersion? Status { get; set; }

    public string? StatusJson { get; set; }

    public int JsonFetches { get; private set; }

    public int Wols { get; private set; }

    public int Pings { get; private set; }

    public Task SendWakeAsync(CancellationToken ct = default)
    {
        Wols++;
        OnWake?.Invoke();
        return Task.CompletedTask;
    }

    public Task<bool> IsHostUpAsync(CancellationToken ct = default) => Task.FromResult(HostUpFunc?.Invoke() ?? HostUp);

    public Task<ServerVersion?> PingStatusAsync(CancellationToken ct = default)
    {
        Pings++;
        return Task.FromResult(Status);
    }

    public Task<string?> FetchStatusJsonAsync(CancellationToken ct = default)
    {
        JsonFetches++;
        return Task.FromResult(StatusJson);
    }
}
