using McWod.Core;
using McWod.Remote.Ssh;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public class AdminShellOutputTests
{
    [Theory]
    [InlineData("mcwod: unknown command")]
    [InlineData("mcwod: wrong number of arguments")]
    public void OldWrapperSaysToStartOnce(string output)
    {
        var e = Assert.Throws<BackendException>(() => AdminShell.Output(new SshResult(2, output)));
        Assert.Contains("start the server once", e.Message, StringComparison.Ordinal);
    }
}
