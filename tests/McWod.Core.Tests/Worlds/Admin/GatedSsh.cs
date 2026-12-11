using McWod.Core.Tests.Remote.Ssh;
using McWod.Remote.Ssh;

namespace McWod.Core.Tests.Worlds.Admin;

/// <summary>answers "no backup needed", but only after the gate opened.</summary>
internal sealed class GatedSsh(Task gate) : FakeSshRunner("no backup needed"), ISshRunner
{
    public override async Task<SshResult> StreamAsync(string command, Action<string> line, CancellationToken ct = default)
    {
        await gate;
        return await base.StreamAsync(command, line, ct);
    }

    public new async Task<SshResult> RunAsync(string command, TimeSpan timeout, CancellationToken ct = default)
    {
        await gate;
        return await base.RunAsync(command, timeout, ct);
    }
}
