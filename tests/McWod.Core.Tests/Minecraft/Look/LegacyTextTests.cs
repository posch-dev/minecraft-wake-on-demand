using System.Text.Json;
using McWod.Core.Config;
using McWod.Minecraft.Look;

namespace McWod.Core.Tests.Minecraft.Look;

public class LegacyTextTests
{
    private const string Rich = """{"text":"","extra":[{"text":"Hi ","color":"#FF8800","bold":true,"clickEvent":{"action":"open_url","value":"https://example.org"}},{"text":"there","color":"gold","hoverEvent":{"action":"show_text","contents":"tip"},"extra":[{"text":" you","insertion":"x","extra":[{"text":"!","color":"#00ff00"}]}]}]}""";

    [Fact]
    public void ColorsAndFormatsSplitIntoRuns()
    {
        var runs = LegacyText.Parse("a§6b§lc§7d§rE");
        Assert.Equal(
            [("a", null, string.Empty), ("b", "gold", string.Empty), ("c", "gold", "l"), ("d", "gray", string.Empty), ("E", null, string.Empty)],
            runs.Select(r => (r.Text, r.Color, r.Format)));
    }

    [Fact]
    public void LiteralBackslashNSplitsLines()
    {
        var lines = LegacyText.Lines("§aone\\ntwo");
        Assert.Equal(2, lines.Count);
        Assert.Equal("green", lines[1][0].Color);
        Assert.Equal("two", lines[1][0].Text);
    }

    [Fact]
    public void JsonIsValidAndKeepsFormats()
    {
        using var doc = JsonDocument.Parse(LegacyText.ToJson("§e§lWaking §7up"));
        var extra = doc.RootElement.GetProperty("extra");
        Assert.Equal("yellow", extra[0].GetProperty("color").GetString());
        Assert.True(extra[0].GetProperty("bold").GetBoolean());
        Assert.Equal("gray", extra[1].GetProperty("color").GetString());
        Assert.False(extra[1].TryGetProperty("bold", out _));
    }

    [Theory]
    [InlineData("§7Sleeping – join to wake")]
    [InlineData("§eWaking §lup\\n§aabout 40s")]
    [InlineData("plain")]
    public void RoundtripKeepsTheText(string typed) => Assert.Equal(typed, LegacyText.FromJson(LegacyText.ToJson(typed)));

    [Fact]
    public void ConfigDefaultsBecomeText()
    {
        Assert.Equal("§7McWOD: server asleep\\n§aJoin to wake it up", LegacyText.FromJson(MotdConfig.DefaultSleeping));
        Assert.Equal(string.Empty, LegacyText.FromJson("{broken"));
    }

    [Fact]
    public void HexColorsAreTypedAndParsed()
    {
        Assert.Equal("§#ff8800Hi §6there", LegacyText.FromJson("""{"text":"Hi ","color":"#FF8800","extra":[{"text":"there","color":"gold"}]}"""));
        Assert.Equal([("a", "#12ab34", string.Empty), ("b", "red", string.Empty)], LegacyText.Parse("§#12AB34a§cb").Select(r => (r.Text, r.Color, r.Format)));
        Assert.Equal(0xFF8800, LegacyText.Rgb("#ff8800"));
        Assert.Null(LegacyText.Rgb("#ff88"));
        Assert.Equal("12ag4ba", Assert.Single(LegacyText.Parse("§#12ag4ba")).Text);
    }

    [Fact]
    public void UnchangedTextGivesTheJsonBackByteForByte()
    {
        var typed = LegacyText.FromJson(Rich);
        Assert.Contains("§#ff8800", typed, StringComparison.Ordinal);
        Assert.Equal(Rich, LegacyText.ToJson(typed, Rich));
    }

    [Fact]
    public void EventsStayWithTheirTextWhenOtherTextChanges()
    {
        var typed = LegacyText.FromJson(Rich).Replace("Hi ", "Hello ", StringComparison.Ordinal);
        using var doc = JsonDocument.Parse(LegacyText.ToJson(typed, Rich));
        var pieces = doc.RootElement.GetProperty("extra").EnumerateArray().ToList();
        var click = pieces.Single(p => p.TryGetProperty("clickEvent", out _));
        Assert.Equal("Hello ", click.GetProperty("text").GetString());
        Assert.Equal("https://example.org", click.GetProperty("clickEvent").GetProperty("value").GetString());
        Assert.Equal("#ff8800", click.GetProperty("color").GetString());
        Assert.Equal("tip", pieces.Single(p => p.GetProperty("text").GetString() == "there").GetProperty("hoverEvent").GetProperty("contents").GetString());
        Assert.Equal("x", pieces.Single(p => p.GetProperty("text").GetString() == " you").GetProperty("insertion").GetString());
    }

    [Fact]
    public void RecolouringKeepsEventsAndDroppedTextLosesThem()
    {
        var typed = LegacyText.FromJson(Rich);
        using var recolored = JsonDocument.Parse(LegacyText.ToJson(typed.Replace("§#ff8800", "§#112233", StringComparison.Ordinal), Rich));
        var first = recolored.RootElement.GetProperty("extra")[0];
        Assert.Equal("#112233", first.GetProperty("color").GetString());
        Assert.True(first.TryGetProperty("clickEvent", out _));

        Assert.DoesNotContain("clickEvent", LegacyText.ToJson(typed.Replace("Hi ", string.Empty, StringComparison.Ordinal), Rich), StringComparison.Ordinal);
    }

    [Fact]
    public void ChangedCharKeepsTheEventOfTheReplacedPiece()
    {
        const string json = """{"text":"","extra":[{"text":"Join "},{"text":"discord","clickEvent":{"action":"open_url","value":"https://example.org"}}]}""";
        using var doc = JsonDocument.Parse(LegacyText.ToJson("Join Discord", json));
        var link = doc.RootElement.GetProperty("extra").EnumerateArray().Single(p => p.TryGetProperty("clickEvent", out _));
        Assert.Equal("Discord", link.GetProperty("text").GetString());
    }

    [Fact]
    public void ChildrenInheritTheParentColor() =>
        Assert.Equal("§6ab§rc", LegacyText.FromJson("""{"text":"a","color":"gold","extra":[{"text":"b"},{"text":"c","color":"nope"}]}"""));
}
