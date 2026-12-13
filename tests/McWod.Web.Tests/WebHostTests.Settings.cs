using System.Net;
using System.Text.Json.Nodes;
using McWod.Core.Config;

namespace McWod.Web.Tests;

/// <summary>McWOD and Webhooks pages, both edit config.yml in the temp dir.</summary>
public sealed partial class WebHostTests
{
    private static readonly string[] Players = ["players"];

    [Fact]
    public async Task BrokenConfigIsAnswered409ByTheMiddleware()
    {
        await LoginAsync();
        await File.WriteAllTextAsync(ConfigPath, "servers: [");

        using var res = await http.GetAsync(new Uri("/api/players", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.False(string.IsNullOrWhiteSpace(await res.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task NullBodyIsA400NotA500()
    {
        var csrf = await LoginAsync();
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/mcwod/save") { Content = new StringContent("null", System.Text.Encoding.UTF8, "application/json") };
        req.Headers.Add(LoginApi.CsrfHeader, csrf);

        using var res = await http.SendAsync(req);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task McwodFormListsTheConfig()
    {
        await LoginAsync();

        var text = await http.GetStringAsync(new Uri("/api/mcwod", UriKind.Relative));

        Assert.Contains("\"ready\":true", text, StringComparison.Ordinal);
        Assert.Contains("\"id\":\"ip\",\"group\":\"server-pc\",\"kind\":\"text\",\"label\":\"Server PC IP\",\"value\":\"192.168.1.50\"", text, StringComparison.Ordinal);
        Assert.Contains("\"id\":\"duck-token\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PaletteListsSettingsOfAllPagesAndTheActions()
    {
        await LoginAsync();

        var text = await http.GetStringAsync(new Uri("/api/palette", UriKind.Relative));

        Assert.Contains("{\"page\":\"mcwod\",\"id\":\"ip\",\"label\":\"Server PC IP\",\"group\":", text, StringComparison.Ordinal);
        Assert.Contains("\"page\":\"look\",\"id\":\"badge\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\"page\":\"mcwod\",\"id\":\"sleep-backup\"", text, StringComparison.Ordinal);
        Assert.Contains("{\"id\":\"backup-now\",\"label\":\"Backup now\"}", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task PaletteNeedsTheLogin()
    {
        using var res = await http.GetAsync(new Uri("/api/palette", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task McwodSaveWritesTheFileAndRestartsOnRequest()
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/mcwod/save", new { values = Edit("web-port", "8080"), restart = true }, csrf);

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Equal(8080, ConfigLoader.Load(ConfigPath, _ => null).Web.Port);
        Assert.Contains("restart-mcwod", sent);
    }

    [Fact]
    public async Task SavedChangesShowUpInTheHistory()
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/mcwod/save", new { values = Edit("boot", "99") }, csrf);
        var text = await http.GetStringAsync(new Uri("/api/settings-history", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Contains("\"area\":\"mcwod\",\"id\":\"boot\",\"label\":\"Boot timeout (s)\",\"old\":\"90\",\"new\":\"99\"", text, StringComparison.Ordinal);
        Assert.Contains("\"revertable\":true", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnreadableHistorySaysSoAndDoesNotBlockTheSave()
    {
        // no file rights for root and on Windows
        if (OperatingSystem.IsWindows() || Environment.IsPrivilegedProcess)
        {
            return;
        }

        var csrf = await LoginAsync();
        var history = Path.Combine(dir, "settings-history.jsonl");
        await File.WriteAllTextAsync(history, "{}\n");
        File.SetUnixFileMode(history, UnixFileMode.None);

        using var save = await PostAsync("/api/mcwod/save", new { values = Edit("boot", "99") }, csrf);
        using var read = await http.GetAsync(new Uri("/api/settings-history", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NoContent, save.StatusCode);
        Assert.Equal(99, ConfigLoader.Load(ConfigPath, _ => null).Servers[0].Timeouts.Boot);
        Assert.Equal(HttpStatusCode.Conflict, read.StatusCode);
        Assert.Contains("cannot read the change history", await read.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task McwodSaveRefusesABadNumberAndCheckNamesTheRange()
    {
        var csrf = await LoginAsync();

        using var check = await PostAsync("/api/mcwod/check", new { values = Edit("boot", "99999") }, csrf);
        using var save = await PostAsync("/api/mcwod/save", new { values = Edit("boot", "99999") }, csrf);

        Assert.Contains("\"errors\":{\"boot\":\"1 to 3600\"}", await check.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, save.StatusCode);
        Assert.Equal("Boot timeout (s): 1 to 3600", await save.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task McwodSaveWithoutChangesLeavesTheRestartOut()
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/mcwod/save", new { values = Edit("web-port", "28565"), restart = true }, csrf);

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.DoesNotContain("restart-mcwod", sent);
    }

    [Fact]
    public async Task McwodSaveOfAnOlderPageKeepsNamesSavedSince()
    {
        var csrf = await LoginAsync();
        ConfigFile.Update(ConfigPath, c => c.Watcher.AllowedHostnames = ["a.example.org", "web.example.org"]);

        using var res = await PostAsync("/api/mcwod/save", new { values = Edit("hostnames", "c.example.org"), loaded = Edit("hostnames", "a.example.org") }, csrf);

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Equal(["web.example.org", "c.example.org"], ConfigLoader.Load(ConfigPath, _ => null).Watcher.AllowedHostnames);
    }

    [Fact]
    public async Task TransferHostIsSavedWithoutAnySwitch()
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/mcwod/save", new { values = new Dictionary<string, string> { ["transfer-host"] = "mc.example.org" } }, csrf);

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.DoesNotContain("accepts-transfers", string.Join('\n', sent), StringComparison.Ordinal);
        Assert.Equal("mc.example.org", ConfigLoader.Load(ConfigPath, _ => null).Transfer.Host);
    }

    [Fact]
    public async Task McwodSaveRefusesWhatTheConfigRejects()
    {
        var csrf = await LoginAsync();

        using var bad = await PostAsync("/api/mcwod/save", new { values = Edit("duckdns", "true") }, csrf);

        Assert.Equal(HttpStatusCode.Conflict, bad.StatusCode);
        Assert.False(ConfigLoader.Load(ConfigPath, _ => null).DuckDns.Enabled);
    }

    [Fact]
    public async Task WebhooksSaveCollapsesDefaultsAndListsThemSpelledOut()
    {
        var csrf = await LoginAsync();
        var hook = new { enabled = true, url = "https://example.org/hook", format = "ntfy", style = "unicode", token = string.Empty, players = Array.Empty<string>(), fields = new[] { "who", "duration", "players", "time", "retry", "reason" }, events = new[] { "player_join", "server_online" } };

        using var put = await PutAsync("/api/webhooks", new { opened = Array.Empty<object>(), edits = new[] { new { now = hook } } }, csrf);
        var saved = ConfigLoader.Load(ConfigPath, _ => null).Webhooks.Single();
        var text = await http.GetStringAsync(new Uri("/api/webhooks", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NoContent, put.StatusCode);
        Assert.Empty(saved.Fields);
        Assert.Equal(["server_online", "player_join"], saved.Events);
        Assert.Contains("\"fields\":[\"who\",\"duration\",\"players\",\"time\",\"retry\",\"reason\"]", text, StringComparison.Ordinal);
        Assert.Contains("\"name\":\"Players\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WebhooksSaveNeedsAnEventPerHook()
    {
        var csrf = await LoginAsync();

        using var put = await PutAsync("/api/webhooks", new { opened = Array.Empty<object>(), edits = new[] { new { now = new { url = "https://example.org/hook", events = Array.Empty<string>() } } } }, csrf);

        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
        Assert.Contains("Webhook 1", await put.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Empty(ConfigLoader.Load(ConfigPath, _ => null).Webhooks);
    }

    [Fact]
    public async Task WebhooksSaveWritesOnlyTheEditsAndRefusesATargetChangedSince()
    {
        // b: hand-written order, the page sends it back sorted
        var csrf = await LoginAsync();
        ConfigFile.Update(ConfigPath, c => c.Webhooks = [Hook("a"), Hook("b", "player_join", "server_online"), Hook("c")]);
        await File.WriteAllTextAsync(ConfigPath, (await File.ReadAllTextAsync(ConfigPath)).Replace("token: ''", "token:", StringComparison.Ordinal).Replace("token: \"\"", "token:", StringComparison.Ordinal));
        var opened = JsonNode.Parse(await http.GetStringAsync(new Uri("/api/webhooks", UriKind.Relative)))!["hooks"]!.AsArray();
        var edited = opened[1]!.DeepClone();
        edited["players"] = new JsonArray("Gronkh");
        ConfigFile.Update(ConfigPath, c => c.Webhooks.Add(Hook("cli")));
        var body = new { opened, edits = new[] { new { was = 0, now = opened[0]!.DeepClone() }, new { was = 1, now = edited } } };

        using var first = await PutAsync("/api/webhooks", body, csrf);
        var saved = ConfigLoader.Load(ConfigPath, _ => null).Webhooks;
        using var again = await PutAsync("/api/webhooks", body, csrf);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(["a", "b", "cli"], saved.Select(h => h.Url[^1] == 'i' ? "cli" : h.Url[^1..]));
        Assert.Equal(["Gronkh"], saved[1].Players);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Contains("Webhook 2 was changed or deleted elsewhere", await again.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(3, ConfigLoader.Load(ConfigPath, _ => null).Webhooks.Count);
    }

    [Theory]
    [InlineData("""{"hooks":[]}""")]
    [InlineData("""{"opened":[],"edits":[{"was":0,"now":{"url":"https://example.org/x"}}]}""")]
    public async Task WebhooksSaveRefusesABodyThatDoesNotFit(string body)
    {
        var csrf = await LoginAsync();
        ConfigFile.Update(ConfigPath, c => c.Webhooks = [Hook("a")]);

        using var put = await PutAsync("/api/webhooks", JsonNode.Parse(body)!, csrf);

        Assert.Equal(HttpStatusCode.BadRequest, put.StatusCode);
        Assert.Single(ConfigLoader.Load(ConfigPath, _ => null).Webhooks);
    }

    [Fact]
    public async Task WebhookPreviewShowsTheStyledMessage()
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/webhooks/preview", new { hook = new { format = "discord", style = "text", fields = Players }, @event = "player_join" }, csrf);

        Assert.Equal("""{"text":"Gronkh joined (3/20 online)"}""", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task WebhookTestRefusesAnUrlThatIsNotHttp()
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/webhooks/test", new { hook = new { url = "ftp://example.org/x" } }, csrf);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task SavingTheMcwodPageSendsTheDashboardAgain()
    {
        var csrf = await LoginAsync();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var events = await http.GetAsync(new Uri("/api/events", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, cts.Token);
        using var reader = new StreamReader(await events.Content.ReadAsStreamAsync(cts.Token));
        await NextAsync(reader, "dashboard", cts.Token);

        using var res = await PostAsync("/api/mcwod/save", new { values = Edit("boot", "99") }, csrf);

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        await NextAsync(reader, "dashboard", cts.Token);
    }

    private static Dictionary<string, string> Edit(string id, string value) => new() { [id] = value };

    private static WebhookConfig Hook(string path, params string[] events) => new() { Url = "https://example.org/" + path, Events = [.. events] };

    private async Task<HttpResponseMessage> PutAsync(string path, object body, string csrf)
    {
        using var req = new HttpRequestMessage(HttpMethod.Put, path) { Content = System.Net.Http.Json.JsonContent.Create(body) };
        req.Headers.Add(LoginApi.CsrfHeader, csrf);
        return await http.SendAsync(req);
    }
}
