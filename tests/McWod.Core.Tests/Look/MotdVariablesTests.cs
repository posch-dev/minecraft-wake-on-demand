using System.Text.Json;
using McWod.Look;

namespace McWod.Core.Tests.Look;

public sealed class MotdVariablesTests
{
    private static readonly Dictionary<string, string> Values = new() { ["world"] = "a\"b\\c", ["until"] = "14:00" };

    [Fact]
    public void ValuesGoInAsText()
    {
        using var doc = JsonDocument.Parse(Fill("""{"text":"In {world}","extra":["{world}",{"text":"x","hoverEvent":{"value":"{until}"}}],"bold":true,"n":1}"""));
        var root = doc.RootElement;

        Assert.Equal("In a\"b\\c", root.GetProperty("text").GetString());
        Assert.Equal("a\"b\\c", root.GetProperty("extra")[0].GetString());
        Assert.Equal("14:00", root.GetProperty("extra")[1].GetProperty("hoverEvent").GetProperty("value").GetString());
        Assert.True(root.GetProperty("bold").GetBoolean());
        Assert.Equal(1, root.GetProperty("n").GetInt32());
    }

    [Theory]
    [InlineData("""{"text":"{nope} {World} {} { world }"}""")]
    [InlineData("""{"text":"{world} \ud800"}""")]
    public void OtherTextStaysAsItIs(string json) => Assert.Equal(json, Fill(json));

    [Fact]
    public void TextWithoutVariablesAsksForNothing() =>
        Assert.Equal("{\"text\":\"hi\"}", MotdVariables.Fill("{\"text\":\"hi\"}", () => throw new InvalidOperationException("asked")));

    [Fact]
    public void DoubledKeysAndAPlainStringWork()
    {
        Assert.Equal("""{"text":"14:00","text":"14:00"}""", Fill("""{"text":"{until}","text":"{until}"}"""));
        Assert.Equal("\"14:00\"", Fill("\"{until}\""));
    }

    [Fact]
    public void UntilOfTheTextWinsOverTheValue() => Assert.Equal("""{"text":"18:00"}""", Fill("""{"text":"{until}"}""", "18:00"));

    [Fact]
    public void AValueIsNotReadAsAVariable() =>
        Assert.Equal("{until}", MotdVariables.FillText("{world}", new Dictionary<string, string> { ["world"] = "{until}", ["until"] = "x" }));

    [Fact]
    public void RandomPicksOneOfTheTexts()
    {
        var seen = Enumerable.Range(0, 200).Select(_ => Fill("""{"text":"{random:Hi|Servus, all|Hey}!"}""")).Order().Distinct();

        Assert.Equal(["""{"text":"Hey!"}""", """{"text":"Hi!"}""", """{"text":"Servus, all!"}"""], seen);
        Assert.Equal("{random}", MotdVariables.FillText("{random}", Values));
    }

    [Fact]
    public void ClockValues()
    {
        var values = MotdVariables.Values(new MotdFacts { Now = new DateTimeOffset(2026, 11, 20, 9, 5, 0, TimeSpan.Zero) });

        Assert.Equal(("09:05", "20 Nov 2026", "Friday"), (values["time"], values["date"], values["weekday"]));
    }

    [Fact]
    public void NothingKnownGivesAFallbackForEveryVariable()
    {
        var values = MotdVariables.Values(new MotdFacts());

        Assert.Equal(MotdVariables.All.Count, values.Count);
        Assert.All(values.Values, v => Assert.NotEmpty(v));
        Assert.Equal("the world", values["world"]);
        Assert.Equal("further notice", values["until"]);
    }

    [Theory]
    [InlineData("1.21.4", null, "1.21.4", "Minecraft")]
    [InlineData("Paper 1.21.4", null, "1.21.4", "Paper")]
    [InlineData("Paper 1.21.4", "FABRIC", "1.21.4", "Fabric")]
    [InlineData("25w14craftmine", null, "25w14craftmine", "Minecraft")]
    public void VersionAndType(string reported, string? type, string version, string shown)
    {
        var values = MotdVariables.Values(new MotdFacts { Version = reported, Memory = new MotdMemory { Props = type is null ? [] : new() { ["env.TYPE"] = type } } });

        Assert.Equal((version, shown), (values["version"], values["type"]));
    }

    [Fact]
    public void PvpSavedForTheNextStartWinsThenTheGameruleThenTheProperty()
    {
        var f = new MotdFacts { Memory = new MotdMemory { Props = new() { ["pvp"] = "true" } } };

        Assert.Equal("on", MotdVariables.Values(f)["pvp"]);
        f = f with { WorldValues = new MotdWorld { Pvp = false } };
        Assert.Equal("off", MotdVariables.Values(f)["pvp"]);
        Assert.Equal("on", MotdVariables.Values(f with { SavedPvp = "true" })["pvp"]);
    }

    private static string Fill(string json, string? until = null) => MotdVariables.Fill(json, () => Values, until);
}
