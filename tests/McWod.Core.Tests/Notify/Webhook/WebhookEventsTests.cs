using McWod.Core.Config;
using McWod.Core.Events;
using McWod.Notify.Webhook;

namespace McWod.Core.Tests.Notify.Webhook;

public sealed class WebhookEventsTests
{
    [Fact]
    public void EveryEventIsInExactlyOneGroup()
    {
        var all = WebhookEvents.Groups.SelectMany(g => g.Events).ToList();
        Assert.Equal(all.Count, all.Distinct().Count());
        Assert.True(WebhookText.EventNames.ToHashSet().SetEquals(all));
    }

    [Fact]
    public void EmptyListMeansDefaultsWithoutBackupDone()
    {
        var sel = WebhookEvents.Selected(new WebhookConfig());
        Assert.DoesNotContain("backup_done", sel);
        Assert.Equal(WebhookText.EventNames.Count - 1, sel.Count);
        Assert.Empty(WebhookEvents.ToList(sel));
    }

    [Fact]
    public void PickedListRoundtrips()
    {
        var sel = WebhookEvents.Selected(new WebhookConfig { Events = ["server_online", "backup_done"] });
        Assert.Equal(["server_online", "backup_done"], WebhookEvents.ToList(sel));
        sel.Add("wake_failed");
        Assert.Equal(["server_online", "wake_failed", "backup_done"], WebhookEvents.ToList(sel));
    }

    [Fact]
    public void NothingPickedHasItsOwnMarker()
    {
        Assert.Equal([WebhookEvents.None], WebhookEvents.ToList(new HashSet<string>()));
        Assert.Empty(WebhookEvents.Selected(new WebhookConfig { Events = [WebhookEvents.None] }));
    }

    [Fact]
    public void FieldsDefaultIsAnEmptyList()
    {
        var f = WebhookText.FieldsOf(new WebhookConfig());
        Assert.Empty(WebhookText.FieldsToList(f));
        f.Add("ip");
        Assert.Equal(["who", "duration", "players", "time", "retry", "reason", "ip"], WebhookText.FieldsToList(f));
    }

    [Fact]
    public void ExpandSpellsDefaultsOutAndCollapseTakesThemBack()
    {
        var spelled = WebhookEvents.Expand(new WebhookConfig());

        Assert.Equal(WebhookText.EventNames.Count - 1, spelled.Events.Count);
        Assert.Equal(WebhookText.DefaultFields.Count, spelled.Fields.Count);
        var back = WebhookEvents.Collapse(spelled);
        Assert.Empty(back.Events);
        Assert.Empty(back.Fields);
    }

    [Fact]
    public void CollapseKeepsNoneAndDropsUnknownEvents()
    {
        var none = WebhookEvents.Collapse(new WebhookConfig { Events = ["nope"] });

        Assert.Equal([WebhookEvents.None], none.Events);
    }

    [Fact]
    public void SaveProblemNamesTheHookWithoutEventsAndTestNeedsHttp()
    {
        WebhookConfig[] hooks = [new() { Events = ["server_online"] }, new() { Events = [WebhookEvents.None] }];

        Assert.Null(WebhookEvents.SaveProblem(hooks[..1]));
        Assert.StartsWith("Webhook 2: pick at least one event", WebhookEvents.SaveProblem(hooks), StringComparison.Ordinal);
        Assert.Equal("example.org", WebhookNotifier.TestTarget("https://example.org/hook")?.Host);
        Assert.Null(WebhookNotifier.TestTarget("ftp://example.org/hook"));
        Assert.Null(WebhookNotifier.TestTarget("not a url"));
    }
}
