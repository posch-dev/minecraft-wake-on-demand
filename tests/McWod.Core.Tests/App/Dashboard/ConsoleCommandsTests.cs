using McWod.App.Dashboard;

namespace McWod.Core.Tests.App.Dashboard;

public class ConsoleCommandsTests
{
    [Theory]
    [InlineData("1.7.10", "tick", false)]
    [InlineData("1.7.10", "say", true)]
    [InlineData("1.7.10", "teleport", false)]
    [InlineData("1.12.2", "advancement", true)]
    [InlineData("1.20.4", "transfer", false)]
    [InlineData("Paper 1.21.4", "transfer", true)]
    [InlineData("26.1", "tick", true)]
    [InlineData(null, "transfer", true)]
    public void ListFollowsTheVersion(string? version, string command, bool present) => Assert.Equal(present, ConsoleCommands.For(version).Contains(command));

    [Fact]
    public void NamesAreSortedWithoutSlash()
    {
        var all = ConsoleCommands.For(null);

        Assert.Equal(all.Order(StringComparer.Ordinal), all);
        Assert.DoesNotContain(all, c => c.StartsWith('/'));
    }
}
