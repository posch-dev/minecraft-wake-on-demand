using System.Diagnostics;
using McWod.Remote.Ssh;

namespace McWod.Core.Tests.Remote.Ssh;

// runs the commands in a local sh with HOME = temp dir, so the script itself is tested
internal sealed class SshSetupLocalSession(string home) : IPasswordSession
{
    public List<string> Commands { get; } = [];

    public List<(string Path, int Size)> Uploads { get; } = [];

    public async Task<SshResult> RunAsync(string command, CancellationToken ct = default)
    {
        Commands.Add(command);
        var psi = new ProcessStartInfo("/bin/sh", ["-c", command]) { RedirectStandardOutput = true, RedirectStandardError = true };
        psi.Environment["HOME"] = home;
        using var p = Process.Start(psi)!;
        var o = await p.StandardOutput.ReadToEndAsync(ct);
        var e = await p.StandardError.ReadToEndAsync(ct);
        await p.WaitForExitAsync(ct);
        return new SshResult(p.ExitCode, (o + e).Trim());
    }

    public Task UploadAsync(string path, byte[] content, CancellationToken ct = default)
    {
        Uploads.Add((path, content.Length));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return File.WriteAllBytesAsync(path, content, ct);
    }

    public void Dispose()
    {
    }
}
