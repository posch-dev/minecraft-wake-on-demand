using McWod.Notify.History;
using McWod.Players;

namespace McWod.Core.Tests.Players;

public sealed class PlayerRosterTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 20, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NameIsMergedIgnoringCase()
    {
        var e = Merge(ops: ["gronkh"], history: [Total("Gronkh", 2)]).Single();

        Assert.Equal("Gronkh", e.Name);
        Assert.True(e.Op);
        Assert.NotNull(e.Total);
    }

    [Fact]
    public void OnlineFirstThenLastSeen()
    {
        var names = Merge(online: ["Notch"], history: [Total("DrDonut", 1), Total("Technoblade", 2), Total("Notch", 3)]).Select(e => e.Name).ToList();

        Assert.Equal(["Notch", "DrDonut", "Technoblade"], names);
    }

    [Fact]
    public void NamesWithoutHistoryGoLastByName()
    {
        var names = Merge(whitelist: ["Zombey", "Dner"], history: [Total("Rotpilz", 1)]).Select(e => e.Name).ToList();

        Assert.Equal(["Rotpilz", "Dner", "Zombey"], names);
        Assert.Null(Merge(whitelist: ["Zombey"]).Single().Total);
    }

    [Fact]
    public void FlagsFromEachList()
    {
        var all = Merge(online: ["Stegi"], whitelist: ["Stegi", "Paluten"], ops: ["Stegi"], bans: ["Paluten"]);

        Assert.Contains(all, x => x.Name == "Stegi" && x.Online && x.Whitelisted && x.Op && !x.Banned);
        Assert.Contains(all, x => x.Name == "Paluten" && !x.Online && x.Whitelisted && !x.Op && x.Banned);
    }

    [Fact]
    public void OtherNamesAreListedWithoutAnyFlag()
    {
        var e = PlayerRoster.Merge([], [], [], [], [], ["Zombey"]).Single();

        Assert.Equal(("Zombey", false, false), (e.Name, e.Whitelisted, e.Banned));
    }

    [Fact]
    public void EmptyInputsGiveNoEntries()
    {
        Assert.Empty(Merge());
    }

    private static IReadOnlyList<PlayerEntry> Merge(IEnumerable<string>? online = null, IEnumerable<string>? whitelist = null, IEnumerable<string>? ops = null, IEnumerable<string>? bans = null, IEnumerable<PlayerTotal>? history = null) =>
        PlayerRoster.Merge(online ?? [], whitelist ?? [], ops ?? [], bans ?? [], history ?? []);

    private static PlayerTotal Total(string name, int daysAgo) => new()
    {
        Name = name,
        FirstSeen = Now.AddDays(-30),
        LastSeen = Now.AddDays(-daysAgo),
        Sessions = 3,
        Seconds = 3600,
    };
}
