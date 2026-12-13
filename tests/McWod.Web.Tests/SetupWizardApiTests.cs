using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using McWod.App.WebLogin;
using McWod.Core.Config;
using McWod.Host.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging.Abstractions;

namespace McWod.Web.Tests;

public sealed class SetupWizardApiTests : IAsyncLifetime
{
    private readonly string dir = Directory.CreateTempSubdirectory("mcwod-setup-wizard").FullName;
    private readonly object good = new { ip = "127.0.0.1", mac = "aa:bb:cc:dd:ee:ff", ssh_user = "me" };
    private string config = null!;
    private WebApplication app = null!;
    private HttpClient http = null!;

    public async Task InitializeAsync()
    {
        config = Path.Combine(dir, "config.yml");
        var setup = new WebSetupStore(Path.Combine(dir, "web-setup.json"));
        var token = setup.Start(31000).Token;
        app = WebHost.BuildSetup(0, false, config, setup, NullLoggerProvider.Instance, TimeProvider.System);
        await app.StartAsync();
        http = Client();
        using var res = await http.PostAsJsonAsync(new Uri("/api/setup/unlock", UriKind.Relative), new { token });
        http.DefaultRequestHeaders.Add("X-CSRF-Token", (await res.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("csrf").GetString());
    }

    public async Task DisposeAsync()
    {
        http.Dispose();
        await app.DisposeAsync();
        Directory.Delete(dir, true);
    }

    [Fact]
    public async Task ValidateNamesTheBadFields()
    {
        using var res = await Post("validate", new { draft = new { ip = "nope", mac = "aa:bb:cc:dd:ee:ff", ssh_user = "me" } });
        var problems = await res.Content.ReadFromJsonAsync<Dictionary<string, string>>();

        Assert.Equal("not an IPv4 address", problems!["ip"]);
        Assert.False(problems.ContainsKey("mac"));
    }

    [Fact]
    public async Task SaveWritesConfigOnTheSetupPortAndLogsIn()
    {
        using var res = await Post("save", new { draft = good, password = "correct horse" });
        var cfg = ConfigLoader.Load(config);
        var login = new WebLoginStore(WebLoginStore.PathNextTo(config), TimeProvider.System);

        Assert.Equal("null", await res.Content.ReadAsStringAsync());
        Assert.Equal(31000, cfg.Web.Port);
        Assert.Equal("127.0.0.1", cfg.Servers[0].Ip);
        Assert.True(login.CheckPassword("correct horse"));
        Assert.Contains(res.Headers.GetValues("Set-Cookie"), c => c.StartsWith("mcwod_session=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ShortPasswordWritesNothing()
    {
        using var res = await Post("save", new { draft = good, password = "short" });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.False(File.Exists(config));
        Assert.False(File.Exists(WebLoginStore.PathNextTo(config)));
    }

    [Fact]
    public async Task UnwritableConfigSaysWhy()
    {
        Directory.CreateDirectory(config);
        using var res = await Post("save", new { draft = good, password = "correct horse" });

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Contains("cannot write", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task ExistingConfigIsOnlyReplacedAfterAYes()
    {
        OldConfig();
        var existing = await http.GetFromJsonAsync<string>(new Uri("/api/setup/existing", UriKind.Relative));
        using var noYes = await Post("save", new { draft = good, password = "correct horse" });

        Assert.Equal(config, existing);
        Assert.Equal(HttpStatusCode.Conflict, noYes.StatusCode);
        Assert.Contains("already exists", await noYes.Content.ReadAsStringAsync());
        Assert.Equal("old", await File.ReadAllTextAsync(config));
        Assert.False(File.Exists(WebLoginStore.PathNextTo(config)));

        using var yes = await Post("save", new { draft = good, password = "correct horse", replace = true });

        var old = await yes.Content.ReadFromJsonAsync<string>();
        Assert.StartsWith(config + ".", old, StringComparison.Ordinal);
        Assert.Equal("old", await File.ReadAllTextAsync(old!));
        Assert.Equal("127.0.0.1", ConfigLoader.Load(config).Servers[0].Ip);
    }

    [Fact]
    public async Task KeepEndsTheSetupWithTheOldConfig()
    {
        var setup = new WebSetupStore(Path.Combine(dir, "web-setup.json"));
        Assert.Null(await http.GetFromJsonAsync<string>(new Uri("/api/setup/existing", UriKind.Relative)));
        using var none = await Post("keep", new { });
        OldConfig();
        Assert.True(setup.Active(config));
        using var keep = await Post("keep", new { });

        Assert.Equal(HttpStatusCode.Conflict, none.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, keep.StatusCode);
        Assert.False(setup.Active(config));
        Assert.Equal("old", await File.ReadAllTextAsync(config));
    }

    [Fact]
    public async Task IncompleteDraftIsNotSaved()
    {
        using var res = await Post("save", new { draft = new { ip = "127.0.0.1" }, password = "correct horse" });

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.False(File.Exists(config));
    }

    [Fact]
    public async Task CallsNeedTheirFieldsFirst()
    {
        using var detect = await Post("detect", new { draft = new { ip = "nope" } });
        using var noPassword = await Post("ssh", new { draft = good });

        Assert.Equal(HttpStatusCode.BadRequest, detect.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noPassword.StatusCode);
    }

    [Fact]
    public async Task DetectJobEndsWithTheReasonWhenNothingAnswers()
    {
        // own app with a held search, a real ping to loopback is done before the 2nd call
        var found = new TaskCompletionSource<string?>();
        await using var held = WebApplication.CreateSlimBuilder().Build();
        held.Urls.Add("http://127.0.0.1:0");
        SetupWizardApi.Map(held, config, new WebSetupStore(Path.Combine(dir, "web-setup.json")), TimeProvider.System, _ => found.Task);
        await held.StartAsync();
        using var page = new HttpClient { BaseAddress = new Uri(held.Urls.First()) };
        using var start = await page.PostAsJsonAsync(new Uri("/api/setup/detect", UriKind.Relative), new { draft = new { ip = "127.0.0.2" } });
        using var second = await page.PostAsJsonAsync(new Uri("/api/setup/scan", UriKind.Relative), new { });
        found.SetResult(null);
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        JsonElement job;
        do
        {
            job = await page.GetFromJsonAsync<JsonElement>(new Uri("/api/setup/job", UriKind.Relative), cts.Token);
        }
        while (job.GetProperty("running").GetBoolean());

        Assert.Equal(HttpStatusCode.OK, start.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal("detect", job.GetProperty("kind").GetString());
        Assert.Equal(ArpTable.NotFound, job.GetProperty("error").GetString());
    }

    [Fact]
    public async Task CheckReportsAProblemInsteadOfRunning()
    {
        using var res = await Post("check", new { draft = new { ip = "127.0.0.1" } });
        var reply = await res.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("A step is incomplete, go back and fix it.", reply.GetProperty("problem").GetString());
        Assert.Equal(0, reply.GetProperty("lines").GetArrayLength());
    }

    [Fact]
    public async Task ProgressSurvivesAReloadAndAnotherDevice()
    {
        using var put = await Post("progress", new { step = 2, signed_in = "127.0.0.1 me", draft = new { ip = "127.0.0.1", ssh_user = "me" } });
        using var other = Client();
        using var unlock = await other.PostAsJsonAsync(new Uri("/api/setup/unlock", UriKind.Relative), new { token = new WebSetupStore(Path.Combine(dir, "web-setup.json")).Read()!.Token });
        other.DefaultRequestHeaders.Add("X-CSRF-Token", (await unlock.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("csrf").GetString());
        var p = await other.GetFromJsonAsync<JsonElement>(new Uri("/api/setup/progress", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NoContent, put.StatusCode);
        Assert.Equal(2, p.GetProperty("step").GetInt32());
        Assert.Equal("127.0.0.1 me", p.GetProperty("signed_in").GetString());
        Assert.Equal("me", p.GetProperty("draft").GetProperty("ssh_user").GetString());
    }

    [Fact]
    public async Task AfterTheSaveNothingKeepsTheSetupModeOn()
    {
        using var save = await Post("save", new { draft = good, password = "correct horse" });
        var written = await File.ReadAllTextAsync(config);
        using var progress = await Post("progress", new { step = 3, draft = good });
        using var again = await Post("save", new { draft = new { ip = "127.0.0.2", mac = "aa:bb:cc:dd:ee:ff", ssh_user = "me" }, password = "battery staple", replace = true });

        Assert.Equal(HttpStatusCode.Conflict, progress.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(written, await File.ReadAllTextAsync(config));
        Assert.True(new WebLoginStore(WebLoginStore.PathNextTo(config), TimeProvider.System).CheckPassword("correct horse"));
        Assert.False(new WebSetupStore(Path.Combine(dir, "web-setup.json")).Active(config));
    }

    // older than the token, like before mcwod setup
    private void OldConfig()
    {
        File.WriteAllText(config, "old");
        File.SetLastWriteTimeUtc(config, DateTime.UtcNow.AddHours(-1));
    }

    private HttpClient Client() =>
        new(new HttpClientHandler { CookieContainer = new CookieContainer() }) { BaseAddress = new Uri(app.Urls.First().Replace("0.0.0.0", "127.0.0.1", StringComparison.Ordinal)) };

    private Task<HttpResponseMessage> Post(string what, object body) =>
        http.PostAsJsonAsync(new Uri("/api/setup/" + what, UriKind.Relative), body);
}
