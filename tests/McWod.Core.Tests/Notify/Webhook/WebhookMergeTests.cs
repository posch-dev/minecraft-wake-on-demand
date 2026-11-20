using McWod.Core.Config;
using McWod.Notify.Webhook;

namespace McWod.Core.Tests.Notify.Webhook;

public class WebhookMergeTests
{
    private const string Base = "https://example.org/";

    [Fact]
    public void EditAddAndDeleteKeepWhatTheWebSavedMeanwhile()
    {
        List<WebhookConfig> opened = [Hook("a"), Hook("b"), Hook("c")];
        List<WebhookEdit> edits = [new(opened[0], Hook("a2")), new(opened[2], Hook("c")), new(null, Hook("new"))];

        var merged = WebhookEvents.Merge([Hook("a"), Hook("b"), Hook("c", "Gronkh"), Hook("web")], opened, edits);

        Assert.Equal(["a2", "c", "web", "new"], merged.Select(h => h.Url[Base.Length..]));
        Assert.Equal(["Gronkh"], merged[1].Players);
    }

    [Fact]
    public void SameTargetChangedOnBothSidesIsRefused()
    {
        List<WebhookConfig> opened = [Hook("a")];

        Assert.Throws<ConfigException>(() => WebhookEvents.Merge([Hook("a", "Gronkh")], opened, [new(opened[0], Hook("a2"))]));
        Assert.Throws<ConfigException>(() => WebhookEvents.Merge([Hook("a", "Gronkh")], opened, []));
    }

    private static WebhookConfig Hook(string path, params string[] players) => new() { Url = Base + path, Players = [.. players] };
}
