using System.Text;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Power.Server;

// whitelist, ops and bans of the server: written while it is stopped, a world switch does not touch them
public sealed partial class WrapperTests
{
    private const string NewWhitelist = "[{\"name\":\"Paluten\"}]";
    private const string NewBans = "[{\"name\":\"Dner\",\"reason\":\"a \\\\ [b] $c\"}]";
    private const string OldList = "[{\"name\":\"Zombey\"}]";

    private static readonly string[] ListFiles = ["whitelist.json", "ops.json", "banned-players.json"];
    private static readonly byte[] NewLists = Encoding.ASCII.GetBytes($"whitelist {NewWhitelist}\nops []\nbans {NewBans}\n");

    private string[] PlayerLists => [.. ListFiles.Select(f => File.ReadAllText(Path.Combine(Data, f)).TrimEnd())];

    [Fact]
    public void SwitchLeavesTheListsAlone()
    {
        TwoWorldsWithLists();

        Assert.Equal(0, Run("world-select b max-players=5", "false").Code);

        Assert.All(PlayerLists, l => Assert.Equal(OldList, l));
        Assert.Contains("level-name=b\nmax-players=5", File.ReadAllText(Path.Combine(Data, "server.properties")), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(-5)]
    public void ListsCutOnTheWayAreNotWritten(int more)
    {
        TwoWorldsWithLists();
        Assert.Contains("incomplete", Run($"lists-set {NewLists.Length + more}", "false", stdin: NewLists).Err, StringComparison.Ordinal);
        AssertNothingChanged();
        Assert.Equal(0, Run("start", "false").Code);
    }

    [Fact]
    public void ListsThatCanNotBeWrittenAreTriedAgain()
    {
        TwoWorldsWithLists();
        var mv = Path.Combine(dir, "mv");
        File.WriteAllText(mv, "#!/bin/sh\ncase $2 in */ops.json) exit 1 ;; esac\nexec /bin/mv \"$@\"\n");
        File.SetUnixFileMode(mv, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Assert.Equal(1, Run($"lists-set {NewLists.Length}", "false", stdin: NewLists).Code);

        File.Delete(mv);
        Assert.Equal(0, Run($"lists-set {NewLists.Length}", "false", stdin: NewLists).Code);
        Assert.Equal([NewWhitelist, "[]", NewBans], PlayerLists);
    }

    [Fact]
    public void ListsSetNeedsAStoppedServer()
    {
        TwoWorldsWithLists();
        Assert.Contains("stop the server", Run($"lists-set {NewLists.Length}", "true", stdin: NewLists).Err, StringComparison.Ordinal);
        AssertNothingChanged();

        Assert.Equal(0, Run($"lists-set {NewLists.Length}", "false", stdin: NewLists).Code);
        Assert.Equal([NewWhitelist, "[]", NewBans], PlayerLists);
    }

    [Theory]
    [InlineData("lists-set")]
    [InlineData("lists-set 0")]
    [InlineData("lists-set 99999999")]
    [InlineData("lists-set ../x")]
    [InlineData("world-select b lists=x")]
    public void BadListSizesAreRefused(string cmd)
    {
        TwoWorldsWithLists();
        Assert.Equal(2, Run(cmd, "false", stdin: NewLists).Code);
        AssertNothingChanged();
    }

    private void TwoWorldsWithLists()
    {
        World("a");
        World("b");
        File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=a\n");
        foreach (var f in ListFiles)
        {
            File.WriteAllText(Path.Combine(Data, f), OldList);
        }
    }

    private void AssertNothingChanged()
    {
        Assert.All(PlayerLists, l => Assert.Equal(OldList, l));
        Assert.Equal("level-name=a\n", File.ReadAllText(Path.Combine(Data, "server.properties")));
    }
}
