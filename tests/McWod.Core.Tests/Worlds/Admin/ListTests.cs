using McWod.Core;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public class ListTests
{
    private readonly FakeBackend _rcon = new() { OnRcon = () => "ok" };
    private readonly ListRunner _ssh = new();

    [Fact]
    public async Task ReadRemembersTheListForTheSleep()
    {
        var admin = Admin();
        Assert.Equal(["Gronkh", "Notch"], (await Read(admin, "whitelist", true)).Names);
        _ssh.Down = true;
        Assert.Equal(["Gronkh", "Notch"], (await Read(admin, "whitelist", false)).Names);
        Assert.Equal(["Gronkh", "Notch"], (await Read(admin, "whitelist", true)).Names);
    }

    [Fact]
    public async Task NeverReadAndUnreachableThrows()
    {
        _ssh.Down = true;
        await Assert.ThrowsAsync<BackendException>(() => Read(Admin(), "bans", false));
    }

    [Fact]
    public async Task SleepingChangesShowAtOnceAndApplyAtStart()
    {
        var admin = Admin();
        await Read(admin, "whitelist", true);
        Assert.Contains("next start", await admin.Lists.ChangeAsync("whitelist", ["add", "Dner"], false), StringComparison.Ordinal);
        await admin.Lists.ChangeAsync("whitelist", ["remove", "notch"], false);
        var (names, pending) = await Read(admin, "whitelist", false);
        Assert.Equal(["Gronkh", "Dner"], names);
        Assert.Equal(["+Dner", "-Notch"], pending);
        Assert.Empty(_rcon.RconCommands);

        await admin.ApplyPendingAsync("1.21.4");
        Assert.Equal(["whitelist add Dner", "whitelist remove Notch"], _ssh.Sent.Where(c => c.StartsWith("whitelist ", StringComparison.Ordinal) && c != "whitelist on").ToList());
        var after = await Read(admin, "whitelist", false);
        Assert.Empty(after.Pending);
        Assert.Equal(["Gronkh", "Dner"], after.Names);
    }

    [Fact]
    public async Task UndoingAWaitingChangeLeavesNothing()
    {
        var admin = Admin();
        await Read(admin, "bans", true);
        await admin.Lists.ChangeAsync("bans", ["add", "Zombey", "Griefing the base"], false);
        Assert.Equal(["+Zombey"], (await Read(admin, "bans", false)).Pending);
        await admin.Lists.ChangeAsync("bans", ["remove", "ZOMBEY"], false);
        Assert.Empty((await Read(admin, "bans", false)).Pending);
        await admin.Lists.ChangeAsync("bans", ["add", "gronkh"], false);
        Assert.Empty((await Read(admin, "bans", false)).Pending);
    }

    [Fact]
    public async Task WaitingBanKeepsItsReason()
    {
        var admin = Admin();
        await admin.Lists.ChangeAsync("bans", ["add", "Zombey", "Griefing the base"], false);
        await admin.ApplyPendingAsync("1.21.4");
        Assert.Contains("bans add Zombey Griefing the base", _ssh.Sent);
    }

    [Fact]
    public async Task SwitchWaitsForTheStartToo()
    {
        var admin = Admin();
        Assert.False(await admin.Lists.WhitelistOnAsync(true));
        await admin.Lists.ChangeAsync("whitelist", ["on"], false);
        Assert.True(await admin.Lists.WhitelistOnAsync(false));
        await admin.Lists.ChangeAsync("whitelist", ["off"], false);
        Assert.False(await admin.Lists.WhitelistOnAsync(false));
        await admin.Lists.ChangeAsync("whitelist", ["on"], false);
        await admin.ApplyPendingAsync("1.21.4");
        Assert.Contains("whitelist on", _ssh.Sent);
        _ssh.Down = true;
        Assert.True(await admin.Lists.WhitelistOnAsync(false));
    }

    [Fact]
    public async Task OnlineGoesStraightToTheWrapper()
    {
        var admin = Admin();
        await admin.Lists.ChangeAsync("bans", ["add", "Zombey", "Griefing the base"], true);
        Assert.Contains("bans add Zombey Griefing the base", _ssh.Sent);
    }

    [Theory]
    [InlineData("whitelist", new[] { "add" })]
    [InlineData("whitelist", new[] { "add", "a b" })]
    [InlineData("whitelist", new[] { "add", "Dner", "why" })]
    [InlineData("bans", new[] { "add", "Dner", "no;pe" })]
    [InlineData("bans", new[] { "remove", "Dner", "why" })]
    [InlineData("bans", new[] { "on" })]
    public async Task BadArgsAreRefused(string list, string[] args)
    {
        await Assert.ThrowsAsync<BackendException>(() => Admin().Lists.ChangeAsync(list, args, false));
        await Assert.ThrowsAsync<BackendException>(() => Admin().Lists.ChangeAsync(list, args, true));
        Assert.Empty(_ssh.Sent);
    }

    [Fact]
    public async Task RefusedNameIsDroppedAtStart()
    {
        var admin = Admin();
        await admin.Lists.ChangeAsync("whitelist", ["add", "Dner"], false);
        _ssh.Answer = "That player does not exist";
        await admin.ApplyPendingAsync("1.21.4");
        Assert.Empty((await Read(admin, "whitelist", false)).Pending);
    }

    [Fact]
    public void ParsesListFiles()
    {
        Assert.Equal(["Notch", "Ungespielt"], ListFile.Parse("[{\"uuid\":\"1\",\"name\":\"Notch\"},{\"name\":\"Ungespielt\",\"level\":4}]").Select(e => e.Name));
        Assert.Throws<BackendException>(() => ListFile.Parse("mcwod: nope"));
    }

    // the way the web reads a list: all three at once
    private static async Task<(string[] Names, string[] Pending)> Read(ServerAdmin admin, string list, bool online)
    {
        var all = await admin.Lists.AllAsync(online);
        return (all.Names[list], all.Waiting[list]);
    }

    private ServerAdmin Admin() => new(_ssh, _rcon, new PendingGameplay(null));
}
