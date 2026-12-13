using McWod.App.Control;
using McWod.App.Settings;
using McWod.Core.Config;

namespace McWod.Core.Tests.App.Settings;

public sealed class SettingsHistoryTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-sh").FullName;

    private string Cfg => Path.Combine(_dir, "config.yml");

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void FormSaveIsNotedWithOldAndNewNewestFirst()
    {
        var f = new McwodForm(Config());
        f.Apply(new Dictionary<string, string> { ["idle"] = "15", ["wol"] = "unicast" });
        SettingsHistory.Record(Cfg, f);
        var g = new McwodForm(Config());
        g.Apply(new Dictionary<string, string> { ["web-port"] = "8080" });
        SettingsHistory.Record(Cfg, g);

        var list = SettingsHistory.Read(Cfg);

        Assert.Equal(["web-port", "idle", "wol"], list.Select(c => c.Id).Take(1).Concat(list.Skip(1).Select(c => c.Id).Order()));
        var idle = list.Single(c => c.Id == "idle");
        Assert.Equal(("mcwod", "Sleep after (min)", "10", "15", ConfigFile.Source), (idle.Area, idle.Label, idle.Old, idle.New, idle.Source));
        Assert.True(idle.Revertable);
    }

    [Fact]
    public void OldTuiLinesReadAsCli()
    {
        File.WriteAllText(Path.Combine(_dir, "settings-history.jsonl"), """{"time":"2026-11-20T11:00:00+00:00","area":"mcwod","id":"idle","label":"Sleep after (min)","old":"10","new":"15","source":"tui"}""" + "\n");
        Assert.Equal("cli", Assert.Single(SettingsHistory.Read(Cfg)).Source);
    }

    [Fact]
    public void SecretOnlySaysChangedAndCannotBeReverted()
    {
        var f = new McwodForm(Config());
        f.Apply(new Dictionary<string, string> { ["duck-token"] = "abc123" });
        SettingsHistory.Record(Cfg, f);

        var token = Assert.Single(SettingsHistory.Read(Cfg));

        Assert.True(token.Secret);
        Assert.Null(token.Old);
        Assert.Null(token.New);
        Assert.False(token.Revertable);
        Assert.DoesNotContain("abc123", File.ReadAllText(Path.Combine(_dir, "settings-history.jsonl")), StringComparison.Ordinal);
    }

    [Fact]
    public void WebhookSaveNotesFieldsAndHidesTheUrl()
    {
        File.WriteAllText(Cfg, ConfigFile.ToYaml(Config()));

        SettingsHistory.UpdateWebhooks(Cfg, _ => [new WebhookConfig { Url = "https://example.org/hook", Events = ["player_join"] }]);

        var list = SettingsHistory.Read(Cfg);
        var url = list.Single(c => c.Id == "webhooks[0].url");
        Assert.Equal(("Webhook 1 url", true, null), (url.Label, url.Secret, url.New));
        Assert.Equal("player_join", list.Single(c => c.Id == "webhooks[0].events").New);
        Assert.All(list, c => Assert.False(c.Revertable));
    }

    [Fact]
    public void WebhookSaveWorksOnTheListInTheFile()
    {
        var c = Config();
        c.Webhooks = [new WebhookConfig { Url = "https://example.org/web" }];
        File.WriteAllText(Cfg, ConfigFile.ToYaml(c));

        SettingsHistory.UpdateWebhooks(Cfg, now => [.. now, new WebhookConfig { Url = "https://example.org/cli" }]);

        Assert.Equal(["https://example.org/web", "https://example.org/cli"], ConfigLoader.Load(Cfg, _ => null).Webhooks.Select(h => h.Url));
        Assert.DoesNotContain(SettingsHistory.Read(Cfg), h => h.Id.StartsWith("webhooks[0]", StringComparison.Ordinal));
    }

    [Fact]
    public void ParallelSavesKeepEveryLine()
    {
        Parallel.For(0, 20, i =>
        {
            var f = new McwodForm(Config());
            f.Apply(new Dictionary<string, string> { ["web-port"] = (8000 + i).ToString(System.Globalization.CultureInfo.InvariantCulture) });
            SettingsHistory.Record(Cfg, f);
        });

        Assert.Equal(20, SettingsHistory.Read(Cfg).Select(c => c.New).Distinct().Count());
    }

    [Fact]
    public void KeepsTheNewest500AndSkipsBrokenLines()
    {
        File.WriteAllText(Path.Combine(_dir, "settings-history.jsonl"), "not json\n");
        for (var i = 0; i < 501; i++)
        {
            var f = new McwodForm(Config());
            f.Apply(new Dictionary<string, string> { ["boot"] = (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture) });
            SettingsHistory.Record(Cfg, f);
        }

        var list = SettingsHistory.Read(Cfg);

        Assert.Equal(500, list.Count);
        Assert.Equal("501", list[0].New);
    }

    [Fact]
    public void UnreadableFileStaysAndTheSaveGoesThrough()
    {
        // no file rights for root and on Windows
        if (OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess)
        {
            return;
        }

        var history = Path.Combine(_dir, "settings-history.jsonl");
        File.WriteAllText(Cfg, ConfigFile.ToYaml(Config()));
        SettingsHistory.UpdateWebhooks(Cfg, _ => [new WebhookConfig { Url = "https://example.org/a" }]);
        var before = File.ReadAllText(history);
        File.SetUnixFileMode(history, UnixFileMode.None);
        var failed = new System.Collections.Concurrent.ConcurrentQueue<string>();
        SettingsHistory.Failed += failed.Enqueue;

        SettingsHistory.UpdateWebhooks(Cfg, _ => [new WebhookConfig { Url = "https://example.org/b" }]);

        SettingsHistory.Failed -= failed.Enqueue;
        Assert.Throws<ConfigException>(() => SettingsHistory.Read(Cfg));
        File.SetUnixFileMode(history, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        Assert.Equal(before, File.ReadAllText(history));
        Assert.Single(failed, m => m.Contains(history, StringComparison.Ordinal));
        Assert.Equal("https://example.org/b", ConfigLoader.Load(Cfg, _ => null).Webhooks[0].Url);
    }

    [Fact]
    public void NothingChangedWritesNoFile()
    {
        SettingsHistory.Record(Cfg, new McwodForm(Config()));

        Assert.Empty(SettingsHistory.Read(Cfg));
        Assert.False(File.Exists(Path.Combine(_dir, "settings-history.jsonl")));
    }

    [Fact]
    public void SavedRestartFieldWaitsWithTheValueFromTheStart()
    {
        var start = DateTimeOffset.UtcNow.AddSeconds(-1);
        var cfg = Config();
        Save(cfg, ("web-port", "8080"), ("idle", "15"), ("duck-token", "abc123"));
        Save(cfg, ("web-port", "9090"));

        var fields = SettingsHistory.WithWaiting(Cfg, new McwodForm(cfg), start).ToDictionary(f => f.Id);

        Assert.Equal((true, "28565"), (fields["web-port"].Waiting, fields["web-port"].Live));
        Assert.Equal((true, null), (fields["duck-token"].Waiting, fields["duck-token"].Live));
        Assert.False(fields["idle"].Waiting);
        Assert.False(fields["mac"].Waiting);
        Assert.DoesNotContain(SettingsHistory.WithWaiting(Cfg, new McwodForm(cfg), DateTimeOffset.UtcNow.AddSeconds(1)), f => f.Waiting);
        Assert.DoesNotContain(SettingsHistory.WithWaiting(Cfg, new McwodForm(cfg), null), f => f.Waiting);

        Save(cfg, ("web-port", "28565"));
        Assert.False(SettingsHistory.WithWaiting(Cfg, new McwodForm(cfg), start).Single(f => f.Id == "web-port").Waiting);
    }

    [Fact]
    public void OnlyChangesThatReachThePlayedWorldWait()
    {
        var start = DateTimeOffset.UtcNow.AddSeconds(-1);
        var worlds = new WorldSettingsReply
        {
            Ok = true,
            Current = "Gronkh",
            Worlds = ["Gronkh", "Notch"],
            Defaults = new() { ["max-players"] = "20", ["view-distance"] = "10" },
            Own = new() { ["Gronkh"] = new() { ["max-players"] = "5" } },
        };
        ServerForm Form(string target) => new(new Dictionary<string, string> { ["env.VERSION"] = "1.21.9", ["level-name"] = "Gronkh", ["max-players"] = "5", ["view-distance"] = "10" }, new StatusReply { State = "online", Version = "1.21.9" }, null, null, worlds, target);
        void SaveFor(string target, string id, string value)
        {
            var f = Form(target);
            f.Apply(new Dictionary<string, string> { [id] = value });
            SettingsHistory.Record(Cfg, f);
        }

        SaveFor("Notch", "view-distance", "16");
        Assert.DoesNotContain(SettingsHistory.WithWaiting(Cfg, Form("Gronkh"), start), f => f.Waiting);

        SaveFor("Gronkh", "view-distance", "12");
        worlds.Own["Gronkh"]["view-distance"] = "12";
        var waiting = Assert.Single(SettingsHistory.WithWaiting(Cfg, Form("Gronkh"), start), f => f.Waiting);
        Assert.Equal(("view-distance", "10"), (waiting.Id, waiting.Live));
        Assert.DoesNotContain(SettingsHistory.WithWaiting(Cfg, Form("Notch"), start), f => f.Waiting);
    }

    private static McWodConfig Config() => new() { Servers = [new ServerConfig { Mac = "AA:BB:CC:DD:EE:FF", Ip = "192.168.1.50", Ssh = new SshConfig { User = "me" } }] };

    private void Save(McWodConfig cfg, params (string Id, string Value)[] edits)
    {
        var f = new McwodForm(cfg);
        f.Apply(edits.ToDictionary(e => e.Id, e => e.Value));
        SettingsHistory.Record(Cfg, f);
        f.Write(cfg);
    }
}
