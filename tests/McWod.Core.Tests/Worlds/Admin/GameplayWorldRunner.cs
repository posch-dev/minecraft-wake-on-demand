using McWod.Core.Tests.Remote.Ssh;
using McWod.Remote.Ssh;

namespace McWod.Core.Tests.Worlds.Admin;

internal sealed class GameplayWorldRunner : FakeSshRunner
{
    public string World { get; set; } = "world";

    public override SshResult Reply(string command) => new(0, command == "props-get" ? $"level-name={World}\n" : "ok");
}
