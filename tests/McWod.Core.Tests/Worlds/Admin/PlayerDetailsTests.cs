using McWod.Core;
using McWod.Core.Tests.Remote.Ssh;
using McWod.Remote.Ssh;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public class PlayerDetailsTests
{
    private const string NotchId = "069a79f4-44e9-4726-a5be-fca90e38aaf5";
    private const string DnerId = "61699b2e-d327-4a01-9f1e-0ea8c3f06bc6";

    private readonly Files _ssh = new();
    private readonly FakeBackend _rcon = new();
    private readonly PendingGameplay _store = new(null);

    [Fact]
    public async Task ColoursComeFromTheListsAndTheBanReasonStays()
    {
        _rcon.OnRcon = Rcon;
        var d = await Admin().Players.DetailsAsync(["Gronkh"], true, false, "1.21.6");

        Assert.Equal("#e66185", d.Single(p => p.Name == "Notch").Color);
        Assert.Equal("Griefing", d.Single(p => p.Name == "Notch").Reason);
        Assert.Equal("#cce653", d.Single(p => p.Name == "Dner").Color);
    }

    [Fact]
    public async Task OnlinePlayerGetsTheUuidFromList()
    {
        _rcon.OnRcon = Rcon;
        var d = await Admin().Players.DetailsAsync(["Gronkh"], true, true, "1.21.6");

        var only = Assert.Single(d);
        Assert.Equal("Gronkh", only.Name);
        Assert.Equal("#e66185", only.Color);
        Assert.DoesNotContain("whitelist", _ssh.Sent);
    }

    [Fact]
    public async Task SetColourWinsOverTheUuid()
    {
        _rcon.OnRcon = () => _rcon.RconCommands[^1].StartsWith("data get", StringComparison.Ordinal) ? "Gronkh has the following entity data: 16711680" : Rcon();
        var d = await Admin().Players.DetailsAsync(["Gronkh"], true, true, "1.21.6");

        Assert.Equal("#ff0000", Assert.Single(d).Color);
    }

    [Fact]
    public async Task AsleepTheLastReadCopyAnswers()
    {
        _rcon.OnRcon = Rcon;
        var admin = Admin();
        await admin.Players.DetailsAsync(["Gronkh"], true, false, "1.21.6");
        _ssh.Down = true;

        var d = await admin.Players.DetailsAsync([], false, false, "1.21.6");

        Assert.Equal("Griefing", d.Single(p => p.Name == "Notch").Reason);
        Assert.Equal("#e66185", d.Single(p => p.Name == "Gronkh").Color);
    }

    [Fact]
    public async Task BeforeTheLocatorBarTheColourIsTheOneOfTheUuid()
    {
        _rcon.OnRcon = Rcon;
        var d = await Admin().Players.DetailsAsync(["Gronkh"], true, false, "1.21.5");

        Assert.Equal(("#cce653", DnerId), (d.Single(p => p.Name == "Dner").Color, d.Single(p => p.Name == "Dner").Uuid));
        Assert.DoesNotContain(_rcon.RconCommands, c => c.StartsWith("data get", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ServerNotAnsweringKeepsWhatIsThere()
    {
        _ssh.Down = true;
        _rcon.RconError = new BackendException("rcon down");

        Assert.Empty(await Admin().Players.DetailsAsync(["Gronkh"], true, false, "1.21.6"));
    }

    private string Rcon() => _rcon.RconCommands[^1].StartsWith("minecraft:list", StringComparison.Ordinal) ? $"There are 1 of a max of 20 players online: Gronkh ({NotchId})" : "Found no elements matching locator_bar_icon.color";

    private ServerAdmin Admin() => new(_ssh, _rcon, _store);

    private sealed class Files : FakeSshRunner
    {
        public bool Down { get; set; }

        public override SshResult Reply(string command) => Down ? throw new SshFailedException("host asleep") : command switch
        {
            "whitelist" => new(0, $$"""[{"uuid":"{{DnerId}}","name":"Dner"}]"""),
            "bans" => new(0, $$"""[{"uuid":"{{NotchId}}","name":"Notch","reason":"Griefing"}]"""),
            "ops" => new(0, "[]"),
            _ => new(0, "ok"),
        };
    }
}
