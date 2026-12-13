using McWod.App.Control;
using McWod.App.Export;
using McWod.Core.Config;
using McWod.Notify.History;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.App.Export;

public class LogExportTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 12, 30, 0, TimeSpan.Zero);

    [Fact]
    public void CensorBlanksNetworkAndPersonalValues()
    {
        var censor = new Censor(["192.168.1.50", "gronkh"]);
        Assert.Equal("Notch joined from <hidden>:25565 at 12:34:56", censor.Apply("Notch joined from 10.0.0.7:25565 at 12:34:56"));
        Assert.Equal("ssh <hidden>@<hidden>", censor.Apply("ssh gronkh@192.168.1.50"));
        Assert.Equal("mac <hidden> v6 <hidden>", censor.Apply("mac aa:bb:cc:dd:ee:ff v6 fe80:0:0:0:1:2:3:4"));
        Assert.Equal("host <hidden> and /home/<hidden>/mc and C:\\Users\\<hidden>\\x", censor.Apply("host play.example.duckdns.org and /home/notch/mc and C:\\Users\\Notch\\x"));
        Assert.Equal("version 1.21.4 level.dat ok", censor.Apply("version 1.21.4 level.dat ok"));
    }

    [Fact]
    public void HeaderHidesPrivateValuesAndNeverPrintsSecrets()
    {
        var head = ExportHead.Build(Config(), new ExportFacts("online", "PAPER", "1.21.4", 8, "world", 3L << 30, "42", "abcdef012345"), "1.2.3", Now, "all events");
        var text = string.Join('\n', head.Lines);
        foreach (var private_ in new[] { "192.168.1.50", "AA:BB:CC:DD:EE:FF", "gronkh", "example", "tok-secret-123", "hook-secret", "secret-path" })
        {
            Assert.DoesNotContain(private_, text, StringComparison.Ordinal);
        }

        Assert.Contains("LAN address    <hidden>", text, StringComparison.Ordinal);
        Assert.Contains("PAPER 1.21.4", text, StringComparison.Ordinal);
        Assert.Contains("8 GB", text, StringComparison.Ordinal);
        Assert.Contains("Seed           42", text, StringComparison.Ordinal);
        Assert.Contains("abcdef012345", text, StringComparison.Ordinal);
        Assert.Contains("token set", text, StringComparison.Ordinal);
    }

    [Fact]
    public void BareDuckDnsNameWebhookHostAndSearchTextAreHidden()
    {
        var c = Config();
        c.DuckDns.Domain = "gronkhcraft";
        c.Webhooks[0].Url = "https://ntfy.mynet.test/topic";
        var head = ExportHead.Build(c, new ExportFacts(), "1", Now, "filter all, level info, search \"192.168.1.50 gronkhcraft\"");
        var text = LogExport.Log([new LogEntry { Time = Now, Event = "setting_changed", Text = "Setting duckdns.domain: \"\" → gronkhcraft; Webhook to ntfy.mynet.test failed" }], head);
        foreach (var private_ in new[] { "192.168.1.50", "gronkhcraft", "ntfy.mynet.test" })
        {
            Assert.DoesNotContain(private_, text, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AsleepServerGivesUnknownNotAGuess()
    {
        var text = string.Join('\n', ExportHead.Build(Config(), new ExportFacts("sleeping"), "1", Now, "x").Lines);
        Assert.Contains("RAM            unknown (server asleep)", text, StringComparison.Ordinal);
        Assert.Contains("Fingerprint    unknown (server asleep)", text, StringComparison.Ordinal);
        Assert.Contains("State          sleeping", text, StringComparison.Ordinal);
    }

    [Fact]
    public void LogWithHeaderCensorsLinesWithoutHeaderKeepsThem()
    {
        var e = new LogEntry { Time = Now, Event = "wake_denied_list", Text = "denied 10.0.0.7 (Notch)" };
        var head = ExportHead.Build(Config(), new ExportFacts(), "1", Now, "all events");
        var with = LogExport.Log([e], head);
        Assert.Contains("[WARNING] denied <hidden> (Notch)", with, StringComparison.Ordinal);
        Assert.StartsWith("McWOD export", with, StringComparison.Ordinal);
        var bare = LogExport.Log([e], null);
        Assert.Matches(@"^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d \[WARNING\] denied 10\.0\.0\.7 \(Notch\)\n$", bare);
    }

    [Fact]
    public void ConsoleLinesStayAsTheyAreAndFileNamesAreStamped()
    {
        Assert.Equal("[12:00:01] [Server thread/INFO]: Done\n", LogExport.Console(["[12:00:01] [Server thread/INFO]: Done"], null));
        Assert.Matches(@"^mcwod-console-\d{8}-\d{6}\.log$", LogExport.FileName("console", Now));
        Assert.Equal("filter wake, level info, search \"Notch\"", LogExport.ViewText(false, "wake", "info", "Notch"));
        Assert.Equal("filter all, level info, source web, from 2026-12-11 10:00", LogExport.ViewText(false, "all", "info", string.Empty, "web", new DateTimeOffset(2026, 12, 11, 10, 0, 0, TimeZoneInfo.Local.GetUtcOffset(new DateTime(2026, 12, 11))), null));
    }

    [Fact]
    public async Task FactsAreReadOnlyWhenOnline()
    {
        var calls = new List<string?>();
        var asleep = false;
        Task<McWod.App.Control.ControlResponse> Handle(string? cmd, string[] a, CancellationToken ct)
        {
            calls.Add(cmd);
            return Task.FromResult<McWod.App.Control.ControlResponse>(cmd switch
            {
                "status" => new McWod.App.Control.StatusReply { Ok = true, State = asleep ? "sleeping" : "online", Version = "1.21.4" },
                "props" => new McWod.App.Control.PropsReply { Ok = true, Props = new() { ["env.TYPE"] = "PAPER", ["env.VERSION"] = "1.21.4", ["env.MEMORY"] = "6G", ["level-name"] = "w" } },
                "worlds" => new McWod.App.Control.WorldsReply { Ok = true, Worlds = [new McWod.Worlds.Admin.WorldInfo { Name = "w", SizeBytes = 5, Selected = true }] },
                _ => new McWod.App.Control.TextReply { Ok = true, Message = "abc" },
            });
        }

        var up = await ExportFacts.ReadAsync(Handle, default);
        Assert.Equal(new ExportFacts("online", "PAPER", "1.21.4", 6, "w", 5, null, "abc"), up);
        asleep = true;
        calls.Clear();
        Assert.Equal(new ExportFacts("sleeping"), await ExportFacts.ReadAsync(Handle, default));
        Assert.Equal(["status"], calls);
    }

    private static McWodConfig Config()
    {
        var c = new McWodConfig();
        c.Servers.Add(new ServerConfig { Ip = "192.168.1.50", Mac = "AA:BB:CC:DD:EE:FF", Ssh = { User = "gronkh" } });
        c.Watcher.AllowedHostnames.Add("play.example.duckdns.org");
        c.DuckDns = new DuckDnsConfig { Enabled = true, Domain = "example", Token = "tok-secret-123" };
        c.Webhooks.Add(new WebhookConfig { Url = "https://hooks.example.org/secret-path", Token = "hook-secret" });
        return c;
    }
}
