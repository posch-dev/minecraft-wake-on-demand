using McWod.Host.Install;

namespace McWod.Core.Tests.Host.Install;

internal sealed class FakeSystem : ISystem
{
    public bool Root { get; set; } = true;

    public string Self { get; set; } = "/tmp/dl/mcwod";

    public HashSet<string> Existing { get; } = ["/run/systemd/system"];

    public HashSet<string> Missing { get; } = [];

    public string? Failing { get; set; }

    public List<string> Calls { get; } = [];

    public Dictionary<string, string> Written { get; } = [];

    public Dictionary<string, string> Links { get; } = [];

    public bool IsRoot => Root;

    public string SelfPath => Self;

    public string? LinkTarget(string path) => Links.GetValueOrDefault(path);

    public bool Exists(string path) => Existing.Contains(path);

    public void WriteFile(string path, string text) => Written[path] = text;

    public int Run(string file, params string[] args)
    {
        var line = $"{file} {string.Join(' ', args)}";
        Calls.Add(line);
        return Missing.Contains(file) || (Failing is not null && line.StartsWith(Failing, StringComparison.Ordinal)) ? 1 : 0;
    }
}
