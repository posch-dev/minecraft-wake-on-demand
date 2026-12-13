using McWod.App.Dashboard;

namespace McWod.Core.Tests.App.Dashboard;

public class ConsoleTextTests
{
    [Fact]
    public void LegacyCodesColourTheTextAfterThePrefix()
    {
        var runs = ConsoleText.Runs("[12:00:01] [Server thread/INFO]: §6Gronkh§r joined");

        Assert.Equal(["[12:00:01] [Server thread/INFO]: ", "Gronkh", " joined"], runs.Select(r => r.Text));
        Assert.Equal([null, "gold", null], runs.Select(r => r.Color));
    }

    [Fact]
    public void ChatJsonAfterThePrefixIsRead()
    {
        var runs = ConsoleText.Runs("[12:00:01] [Server thread/INFO]: {\"text\":\"Notch\",\"color\":\"red\",\"bold\":true}");

        Assert.Equal("Notch", runs[1].Text);
        Assert.Equal("red", runs[1].Color);
        Assert.Equal("l", runs[1].Format);
    }

    [Theory]
    [InlineData("plain line")]
    [InlineData("[12:00:01] [Server thread/INFO]: {not json")]
    public void PlainTextStaysOneRun(string line) => Assert.Equal(line, string.Concat(ConsoleText.Runs(line).Select(r => r.Text)));

    [Fact]
    public void EmptyLineHasNoRuns() => Assert.Empty(ConsoleText.Runs(string.Empty));
}
