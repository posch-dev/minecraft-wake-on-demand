using System.Diagnostics;

namespace McWod.Host.Install;

/// <summary>
/// The real system, backed by the local file system and processes.
/// </summary>
public sealed class SystemHost : ISystem
{
    /// <inheritdoc/>
    public bool IsRoot => Environment.IsPrivilegedProcess;

    /// <inheritdoc/>
    public string SelfPath => Environment.ProcessPath ?? string.Empty;

    /// <inheritdoc/>
    public bool Exists(string path) => File.Exists(path) || Directory.Exists(path);

    /// <inheritdoc/>
    public string? LinkTarget(string path) => new FileInfo(path).LinkTarget;

    /// <inheritdoc/>
    public void WriteFile(string path, string text)
    {
        // renamed over: a power loss leaves the old or the new file, and a running helper keeps reading its old copy
        File.WriteAllText(path + ".new", text);
        File.Move(path + ".new", path, true);
    }

    /// <inheritdoc/>
    public int Run(string file, params string[] args)
    {
        var psi = new ProcessStartInfo(file);
        foreach (var a in args)
        {
            psi.ArgumentList.Add(a);
        }

        try
        {
            using var p = Process.Start(psi)!;
            p.WaitForExit();
            return p.ExitCode;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return 127;
        }
    }
}
