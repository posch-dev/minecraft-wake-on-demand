using McWod.Core.Tests.Remote.Ssh;
using McWod.Remote.Ssh;

namespace McWod.Core.Tests.Worlds.Admin;

internal sealed class DatapackRunner : FakeSshRunner
{
    public string? Packs { get; init; }

    public override SshResult Reply(string command)
    {
        var text = command switch
        {
            "props-get" => "level-name=w\n",
            "datapacks w" when Packs is not null => Packs,
            "datapacks w" or "datapacks other" => $"pack a.zip 1\npack b.zip 2\npack c.zip 3\npack new.zip 4\nlevel {Convert.ToBase64String(DatapackTests.Nbt(["vanilla", "file/a.zip", "file/c.zip"], ["file/b.zip"]))}\n",
            _ => "ok",
        };
        return new SshResult(0, text);
    }
}
