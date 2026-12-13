using System.Net;
using McWod.App.Control;
using McWod.Core.Config;
using McWod.Worlds.Admin;

namespace McWod.Web.Tests;

/// <summary>Players page: roster with colour and reason, list changes through the control commands, wake lists in config.yml.</summary>
public sealed partial class WebHostTests
{
    [Fact]
    public async Task PlayersShowRightsHeadAndBanReason()
    {
        await LoginAsync();

        var text = await http.GetStringAsync(new Uri("/api/players", UriKind.Relative));

        Assert.Contains("\"whitelist_on\":true", text, StringComparison.Ordinal);
        Assert.Contains("\"rcon_lock\":\"only while the server is running\"", text, StringComparison.Ordinal);
        Assert.Contains("{\"name\":\"Gronkh\",\"online\":false,\"whitelist\":{\"on\":true,\"waiting\":false}", text, StringComparison.Ordinal);
        Assert.Contains("\"uuid\":\"069a79f4-44e9-4726-a5be-fca90e38aaf5\",\"color\":\"#e66185\"", text, StringComparison.Ordinal);

        // a cracked uuid has no head
        Assert.Contains("\"reason\":\"Griefing at spawn\",\"seconds\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WaitingChangeIsWhatTheSwitchShows()
    {
        await LoginAsync();

        var text = await http.GetStringAsync(new Uri("/api/players", UriKind.Relative));

        // the names already hold what waits, -Gronkh is off but not in the file yet
        var ops = System.Text.Json.JsonDocument.Parse(text).RootElement.GetProperty("players").EnumerateArray().First(p => p.GetProperty("name").GetString() == "Gronkh").GetProperty("op");
        Assert.False(ops.GetProperty("on").GetBoolean());
        Assert.True(ops.GetProperty("waiting").GetBoolean());
    }

    [Fact]
    public async Task PlayersShowsNothingWhenTheListsCannotBeRead()
    {
        await LoginAsync();
        failing = "player-lists";

        var text = await http.GetStringAsync(new Uri("/api/players", UriKind.Relative));

        Assert.Contains("\"players\":[]", text, StringComparison.Ordinal);
        Assert.Contains("\"read_error\":\"disk full\"", text, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("whitelist-add", "Dner", "", "whitelist add Dner")]
    [InlineData("whitelist-remove", "Dner", "", "whitelist remove Dner")]
    [InlineData("op", "Dner", "", "ops add Dner")]
    [InlineData("deop", "Dner", "", "ops remove Dner")]
    [InlineData("ban", "Zombey", "Griefing the base", "bans add Zombey Griefing the base")]
    [InlineData("pardon", "Zombey", "", "bans remove Zombey")]
    public async Task PlayerActionRunsTheControlCommand(string action, string name, string reason, string expected)
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/players/action", Act(action, name, reason), csrf);

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(expected, sent[^1]);
    }

    [Fact]
    public async Task OnlyKickNeedsTheRunningServer()
    {
        var csrf = await LoginAsync();
        var before = sent.Count;

        using var res = await PostAsync("/api/players/action", Act("kick", "Notch"), csrf);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("Only while the server is running.", await res.Content.ReadAsStringAsync());
        Assert.Equal(before, sent.Count);
    }

    [Theory]
    [InlineData("ban", "not a name!", "")]
    [InlineData("ban", "Notch", "bad|reason")]
    [InlineData("whitelist-add", "", "")]
    [InlineData("whitelist-add", "Notch", "reason")]
    public async Task BadNameOrReasonIsRefused(string action, string name, string reason)
    {
        var csrf = await LoginAsync();
        var before = sent.Count;

        using var res = await PostAsync("/api/players/action", Act(action, name, reason), csrf);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal(before, sent.Count);
    }

    [Fact]
    public async Task UnknownActionIsRefused()
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/players/action", Act("format-disk", "Notch"), csrf);

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task ServerRefusalComesBackAsTheText()
    {
        var csrf = await LoginAsync();
        failing = "whitelist";

        using var res = await PostAsync("/api/players/action", Act("whitelist-add", "Notch"), csrf);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("disk full", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task WakeRightIsYesNoOrDefault()
    {
        var csrf = await LoginAsync();

        using (await PostAsync("/api/players/action", Act("wake-yes", "Gronkh"), csrf))
        using (await PostAsync("/api/players/action", Act("wake-yes", "gronkh"), csrf))
        using (await PostAsync("/api/players/action", Act("wake-yes", "Zombey"), csrf))
        using (await PostAsync("/api/players/action", Act("wake-no", "ZOMBEY"), csrf))
        using (await PostAsync("/api/players/action", Act("wake-no", "Notch"), csrf))
        using (await PostAsync("/api/players/action", Act("wake-default", "notch"), csrf))
        {
        }

        var server = ConfigLoader.Load(ConfigPath, _ => null).Servers[0];
        Assert.Equal(["gronkh"], server.WakeList);
        Assert.Equal(["ZOMBEY"], server.WakeBlacklist);

        // only on a wake list is enough to be listed
        var text = await http.GetStringAsync(new Uri("/api/players", UriKind.Relative));
        Assert.Contains("\"wake_listed\":true", text, StringComparison.Ordinal);
        Assert.Contains("{\"name\":\"ZOMBEY\",\"online\":false", text, StringComparison.Ordinal);
        Assert.Contains("\"wake\":false", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HeadComesFromTheCacheAndCrackedHasNone()
    {
        await LoginAsync();
        Directory.CreateDirectory(Path.Combine(dir, "heads"));
        await File.WriteAllBytesAsync(Path.Combine(dir, "heads", "069a79f444e94726a5befca90e38aaf5.png"), [1, 2, 3]);

        using var head = await http.GetAsync(new Uri("/api/heads/069a79f4-44e9-4726-a5be-fca90e38aaf5", UriKind.Relative));
        using var cracked = await http.GetAsync(new Uri("/api/heads/b50ad385-829d-3141-a216-7e7d7539ba7f", UriKind.Relative));

        Assert.Equal("image/png", head.Content.Headers.ContentType!.MediaType);
        Assert.Equal([1, 2, 3], await head.Content.ReadAsByteArrayAsync());
        Assert.Equal(HttpStatusCode.NotFound, cracked.StatusCode);
    }

    [Fact]
    public async Task PlayerActionsNeedTheCsrfToken()
    {
        await LoginAsync();

        using var res = await PostAsync("/api/players/action", Act("whitelist-add", "Notch"), null);

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    private static object Act(string action, string name = "", string reason = "") => new { action, name, reason };

    private static PlayerListsReply PlayerLists() => new()
    {
        Ok = true,
        Names = new() { ["whitelist"] = ["Gronkh", "Dner"], ["ops"] = [], ["bans"] = ["Notch"] },
        Waiting = new() { ["whitelist"] = ["+Dner"], ["ops"] = ["-Gronkh"], ["bans"] = [] },
        Reasons = new() { ["Notch"] = "Griefing at spawn" },
        WhitelistOn = true,
    };
}
