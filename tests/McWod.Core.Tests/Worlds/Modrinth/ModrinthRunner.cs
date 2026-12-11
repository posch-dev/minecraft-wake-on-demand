using McWod.Core.Tests.Remote.Ssh;
using McWod.Remote.Ssh;

namespace McWod.Core.Tests.Worlds.Modrinth;

internal sealed class ModrinthRunner : FakeSshRunner
{
    public string Packs { get; init; } = string.Empty;

    public string Props { get; set; } = "level-name=w\n";

    public string Jars { get; set; } = string.Empty;

    public string Status { get; set; } = "stopped";

    public string? Fail { get; set; }

    public override SshResult Reply(string command)
    {
        if (Fail is not null && command.StartsWith(Fail, StringComparison.Ordinal))
        {
            return new SshResult(1, "checksum mismatch");
        }

        var text = command switch
        {
            "props-get" => Props,
            "mp-list w mods" => "jar Fabric%20API.jar 3\njar mine.jar 1\n",
            "mp-list w mods sha512" => Jars,
            "status" => Status,
            "datapacks w" => Packs + "level\n",
            _ => "ok",
        };
        return new SshResult(0, text);
    }
}
