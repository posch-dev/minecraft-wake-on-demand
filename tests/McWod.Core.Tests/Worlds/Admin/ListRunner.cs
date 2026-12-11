using McWod.Core.Tests.Remote.Ssh;
using McWod.Remote.Ssh;

namespace McWod.Core.Tests.Worlds.Admin;

internal sealed class ListRunner : FakeSshRunner
{
    private const string Json = """[{"name":"Gronkh"},{"name":"Notch"}]""";

    public bool Down { get; set; }

    public string Answer { get; set; } = "ok";

    public override SshResult Reply(string command) => Down ? throw new SshFailedException("host asleep")
        : command is "whitelist" or "ops" or "bans" ? new(0, Json)
        : command == "props-get" ? new(0, "white-list=false\n")
        : new(0, Answer);
}
