using McWod.App.Control;

namespace McWod.Core.Tests.App.Control;

public class SupervisorTests
{
    [Theory]
    [InlineData("abc", null, true)]
    [InlineData("", "/.dockerenv", true)]
    [InlineData(null, "/run/.containerenv", true)]
    [InlineData("", null, false)]
    public void FindsSystemdOrContainer(string? invocation, string? file, bool expected) =>
        Assert.Equal(expected, Supervisor.Present(_ => invocation, p => p == file));
}
