using McWod.Core.Config;

namespace McWod.Core.Tests.Config;

public class SettingChangesTests
{
    [Fact]
    public void NothingChangedNothingListed()
    {
        Assert.Empty(SettingChanges.Diff(SettingChanges.Flatten(Cfg()), SettingChanges.Flatten(Cfg())));
    }

    [Fact]
    public void ValuesAndListsShowOldAndNew()
    {
        var a = Cfg();
        var b = Cfg();
        b.Servers[0].Sleep.IdleMinutes = 15;
        b.Servers[0].WakeList = ["Gronkh", "Notch"];
        Assert.Equal(["servers[0].sleep.idle_minutes: 10 → 15", "servers[0].wake_list: \"\" → Gronkh, Notch"], SettingChanges.Diff(SettingChanges.Flatten(a), SettingChanges.Flatten(b)));
    }

    [Fact]
    public void SecretsOnlySayChanged()
    {
        var a = Cfg();
        var b = Cfg();
        b.DuckDns.Token = "SECRET-TOKEN";
        b.Webhooks = [new WebhookConfig { Url = "https://hooks.example.test/SECRET-ID", Token = "SECRET-NTFY" }];
        var diff = SettingChanges.Diff(SettingChanges.Flatten(a), SettingChanges.Flatten(b));
        Assert.Contains("duckdns.token changed", diff);
        Assert.Contains("webhooks[0].url changed", diff);
        Assert.Contains("webhooks[0].token changed", diff);
        Assert.DoesNotContain(diff, l => l.Contains("SECRET", StringComparison.Ordinal));
    }

    private static McWodConfig Cfg() => new() { Servers = [new ServerConfig { Ip = "192.168.1.50" }] };
}
