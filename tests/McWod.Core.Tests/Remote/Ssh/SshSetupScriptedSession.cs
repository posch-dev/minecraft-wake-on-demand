using McWod.Remote.Ssh;

namespace McWod.Core.Tests.Remote.Ssh;

internal sealed class SshSetupScriptedSession(params SshResult[] results) : IPasswordSession
{
    private int _i;

    public List<string> Commands { get; } = [];

    public Task<SshResult> RunAsync(string command, CancellationToken ct = default)
    {
        Commands.Add(command);
        return Task.FromResult(results[_i++]);
    }

    public Task UploadAsync(string path, byte[] content, CancellationToken ct = default) => Task.CompletedTask;

    public void Dispose()
    {
    }
}
