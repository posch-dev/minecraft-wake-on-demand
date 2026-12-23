using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using McWod.App.Control;
using McWod.App.Dashboard;
using McWod.App.Settings;
using McWod.App.WebLogin;
using McWod.Core.Config;
using McWod.Core.History;
using McWod.Notify.History;
using McWod.Worlds.Admin;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Web.Tests;

public sealed partial class WebHostTests : IAsyncLifetime
{
    private const string Password = "Gronkh is the best";
    private readonly List<string?> asked = [];
    private readonly string dir = Directory.CreateTempSubdirectory("mcwod-web").FullName;

    // real now, else the client drops the cookie as expired
    private readonly FakeTimeProvider time = new(DateTimeOffset.UtcNow);
    private readonly CookieContainer cookies = new();
    private readonly System.Threading.Channels.Channel<ControlEvent> events = System.Threading.Channels.Channel.CreateUnbounded<ControlEvent>();
    private readonly System.Threading.Channels.Channel<ControlEvent> console = System.Threading.Channels.Channel.CreateUnbounded<ControlEvent>();
    private readonly List<string> sent = [];
    private readonly McWodConfig live = new() { Servers = [new ServerConfig()] };
    private bool propsReadable = true;
    private int manyWorlds;
    private string? failing;
    private string? madeAnyway;
    private string? worldIcon;
    private Func<string?, CancellationToken, Task>? slow;
    private string state = "asleep";
    private bool pcAsleep;
    private bool worldSettings;
    private bool restoring;
    private bool backupRunning;
    private ServerSession? session;
    private long parkedBytes;
    private string[] lastArgs = [];
    private string lastOrigin = string.Empty;
    private WebLoginStore store = null!;
    private WebApplication app = null!;
    private HttpClient http = null!;

    private string ConfigPath => Path.Combine(dir, "config.yml");

    public async Task InitializeAsync()
    {
        store = new WebLoginStore(Path.Combine(dir, "web-login.json"), time);
        store.SetPassword(Password);
        var server = new ServerConfig { Ip = "192.168.1.50", Mac = "aa:bb:cc:dd:ee:ff" };
        server.Ssh.User = "minecraft";
        File.WriteAllText(ConfigPath, ConfigFile.ToYaml(new McWodConfig { Servers = [server] }));
        app = WebHost.Build(0, Handle, ct => events.Reader.ReadAllAsync(ct), ConsoleLines, live, ConfigPath, "0.0.0", NullLoggerProvider.Instance, store, time, DownloadAsync, () => worldIcon, mojang: new HttpClient(new OfflineMojang()));
        await app.StartAsync();
        http = Client(cookies);
    }

    public async Task DisposeAsync()
    {
        http.Dispose();
        await app.DisposeAsync();
        Directory.Delete(dir, true);
    }

    [Fact]
    public async Task StatusNeedsLogin()
    {
        using var res = await http.GetAsync(new Uri("/api/status", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Empty(asked);
    }

    [Fact]
    public async Task StatusGoesThroughTheControlHandler()
    {
        await LoginAsync();
        using var res = await http.GetAsync(new Uri("/api/status", UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("application/json", res.Content.Headers.ContentType?.MediaType);
        Assert.Equal("""{"type":"status","ok":true,"state":"asleep","players":["Gronkh"]}""", await res.Content.ReadAsStringAsync());
        Assert.Equal(["status"], asked);
    }

    [Fact]
    public async Task LoginSetsAStrictHttpOnlyCookie()
    {
        var before = await http.GetFromJsonAsync<Dictionary<string, object>>(new Uri("/api/auth", UriKind.Relative));
        using var res = await PostAsync("/api/auth/login", new { password = Password });

        Assert.Equal("False", before!["logged_in"].ToString());
        Assert.False(before.ContainsKey("csrf"));
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var set = Assert.Single(res.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith(LoginApi.Cookie + "=", set, StringComparison.Ordinal);
        Assert.Contains("httponly", set, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", set, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("expires=", set, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UseAfterADayRenewsTheCookieOnce()
    {
        await LoginAsync();
        time.Advance(TimeSpan.FromHours(25));

        using var first = await http.GetAsync(new Uri("/api/auth", UriKind.Relative));
        using var second = await http.GetAsync(new Uri("/api/auth", UriKind.Relative));

        Assert.StartsWith(LoginApi.Cookie + "=", Assert.Single(first.Headers.GetValues("Set-Cookie")), StringComparison.Ordinal);
        Assert.False(second.Headers.Contains("Set-Cookie"));
    }

    [Fact]
    public async Task WrongPasswordIsRefusedThenSlowedDown()
    {
        for (var i = 0; i < 4; i++)
        {
            using var wrong = await PostAsync("/api/auth/login", new { password = "Notch" + i });
            Assert.Equal(HttpStatusCode.Forbidden, wrong.StatusCode);
        }

        using (var slowed = await PostAsync("/api/auth/login", new { password = Password }))
        {
            Assert.Equal(HttpStatusCode.TooManyRequests, slowed.StatusCode);
            Assert.Equal("2", slowed.Headers.GetValues("Retry-After").Single());
        }

        time.Advance(TimeSpan.FromSeconds(2));
        using var ok = await PostAsync("/api/auth/login", new { password = Password });
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }

    [Fact]
    public async Task ParallelWrongPasswordsAreSlowedDownToo()
    {
        var all = await Task.WhenAll(Enumerable.Range(0, 40).Select(async i =>
        {
            using var res = await PostAsync("/api/auth/login", new { password = "Notch" + i });
            return res.StatusCode;
        }));

        // 3 free + the one that starts the wait
        Assert.InRange(all.Count(s => s == HttpStatusCode.Forbidden), 1, 4);
        Assert.All(all, s => Assert.True(s is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests));
    }

    [Fact]
    public async Task WithoutPasswordFileLoginPointsToTheCommand()
    {
        File.Delete(Path.Combine(dir, "web-login.json"));

        using var res = await PostAsync("/api/auth/login", new { password = Password });

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Contains("mcwod web-password", await res.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task WritesNeedTheCsrfToken()
    {
        var csrf = await LoginAsync();

        using (var without = await PostAsync("/api/auth/logout", null))
        {
            Assert.Equal(HttpStatusCode.Forbidden, without.StatusCode);
        }

        using (var with = await PostAsync("/api/auth/logout", null, csrf))
        {
            Assert.Equal(HttpStatusCode.NoContent, with.StatusCode);
        }

        using var after = await http.GetAsync(new Uri("/api/status", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
    }

    [Fact]
    public async Task OtherSiteCannotPost()
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login") { Content = JsonContent.Create(new { password = Password }) };
        req.Headers.Add("Origin", "http://example.duckdns.org");

        using var res = await http.SendAsync(req);

        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
    }

    [Fact]
    public async Task PasswordChangeEndsOtherSessions()
    {
        var csrf = await LoginAsync();
        using var other = Client(new CookieContainer());
        using (var login = await other.PostAsJsonAsync("/api/auth/login", new { password = Password }))
        {
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        }

        using (var shortOne = await PostAsync("/api/auth/password", new { current = Password, new_password = "Dner" }, csrf))
        {
            Assert.Equal(HttpStatusCode.BadRequest, shortOne.StatusCode);
        }

        using (var wrong = await PostAsync("/api/auth/password", new { current = "Zombey123", new_password = "Paluten forever" }, csrf))
        {
            Assert.Equal(HttpStatusCode.Forbidden, wrong.StatusCode);
        }

        using (var ok = await PostAsync("/api/auth/password", new { current = Password, new_password = "Paluten forever" }, csrf))
        {
            Assert.Equal(HttpStatusCode.NoContent, ok.StatusCode);
        }

        Assert.True(store.CheckPassword("Paluten forever"));
        using var mine = await http.GetAsync(new Uri("/api/status", UriKind.Relative));
        using var theirs = await other.GetAsync(new Uri("/api/status", UriKind.Relative));
        Assert.Equal(HttpStatusCode.OK, mine.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, theirs.StatusCode);
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/api/status")]
    public async Task SecurityHeadersEverywhere(string path)
    {
        using var res = await http.GetAsync(new Uri(path, UriKind.Relative));

        Assert.Contains("frame-ancestors 'none'", res.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("no-referrer", res.Headers.GetValues("Referrer-Policy").Single());
    }

    [Theory]
    [InlineData("/")]
    [InlineData("/index.html")]
    [InlineData("/dashboard")]
    [InlineData("/worlds/new")]
    public async Task PagesGetIndexHtml(string path)
    {
        using var res = await http.GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("text/html", res.Content.Headers.ContentType?.MediaType);
        Assert.Contains("<title>McWOD</title>", await res.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("/assets/missing.js")]
    [InlineData("/api/nope")]
    public async Task MissingFilesAndApiAre404(string path)
    {
        await LoginAsync();
        using var res = await http.GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Empty(asked);
    }

    [Fact]
    public async Task StreamStartsWithTheDashboardAndForwardsControlEvents()
    {
        await LoginAsync();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var res = await http.GetAsync(new Uri("/api/events", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, cts.Token);
        using var reader = new StreamReader(await res.Content.ReadAsStreamAsync(cts.Token));

        var dashboard = await NextAsync(reader, "dashboard", cts.Token);
        await events.Writer.WriteAsync(new ControlEvent { Event = "player_joined", Name = "Notch" }, cts.Token);
        var joined = await NextAsync(reader, "player_joined", cts.Token);

        Assert.Equal("text/event-stream", res.Content.Headers.ContentType?.MediaType);
        Assert.Contains("\"layout\":\"Idle\"", dashboard, StringComparison.Ordinal);
        Assert.Contains("\"stop\":\"only while the server is running\"", dashboard, StringComparison.Ordinal);
        Assert.DoesNotContain("\"wake\":", dashboard, StringComparison.Ordinal);
        Assert.Contains("\"players\":[{\"name\":\"Gronkh\",\"new\":false,\"uuid\":\"069a79f4-44e9-4726-a5be-fca90e38aaf5\",\"color\":\"#e66185\"}]", dashboard, StringComparison.Ordinal);
        Assert.Equal("""{"event":"player_joined","name":"Notch"}""", joined);
    }

    [Fact]
    public async Task StreamNeedsLogin()
    {
        using var res = await http.GetAsync(new Uri("/api/events", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead);

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task LockedActionIsRefusedWithTheReason()
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/actions/stop", null, csrf);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("Only while the server is running.", await res.Content.ReadAsStringAsync());
        Assert.Equal(["status"], asked);
    }

    [Theory]
    [InlineData("/api/actions/wake", "wake")]
    [InlineData("/api/actions/wake-force", "wake")]
    [InlineData("/api/actions/wake-resume", "wake-resume")]
    [InlineData("/api/actions/wake-suspend/300", "wake-suspend")]
    public async Task ActionRunsTheControlCommand(string path, string cmd)
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync(path, null, csrf);

        Assert.True(res.IsSuccessStatusCode);
        for (var i = 0; i < 100 && asked.Count < 2; i++)
        {
            await Task.Delay(50);
        }

        // a wake answers before it ends; no browser stream was open, so the lock check asks for the live state
        Assert.Equal(["status", cmd], asked);
    }

    [Fact]
    public async Task FailedActionIsAConflictWithTheReason()
    {
        var csrf = await LoginAsync();
        state = "online";
        failing = "sleep";

        using var res = await PostAsync("/api/actions/sleep", null, csrf);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("disk full", await res.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task WakeAnswersAtOnceWhileItRuns()
    {
        var csrf = await LoginAsync();
        slow = (c, ct) => c == "wake" ? Task.Delay(Timeout.Infinite, ct) : Task.CompletedTask;

        using var res = await PostAsync("/api/actions/wake", null, csrf).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(HttpStatusCode.Accepted, res.StatusCode);
    }

    [Theory]
    [InlineData("/api/actions/format-disk")]
    [InlineData("/api/actions/wake-suspend/7")]
    public async Task UnknownActionIs404(string path)
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync(path, null, csrf);

        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
        Assert.Equal(["status"], asked);
    }

    [Fact]
    public async Task ConsoleStreamsLinesAndEnds()
    {
        await LoginAsync();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var res = await http.GetAsync(new Uri("/api/console", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, cts.Token);
        using var reader = new StreamReader(await res.Content.ReadAsStreamAsync(cts.Token));

        await console.Writer.WriteAsync(new ControlEvent { Event = "console", Line = "Done (1.2s)!" }, cts.Token);
        await console.Writer.WriteAsync(new ControlEvent { Event = "console_end", Line = "ssh lost" }, cts.Token);
        console.Writer.Complete();

        Assert.Equal("""{"event":"console","line":"Done (1.2s)!"}""", await NextAsync(reader, "console", cts.Token));
        Assert.Equal("""{"event":"console_end","line":"ssh lost"}""", await NextAsync(reader, "console_end", cts.Token));
    }

    [Fact]
    public async Task ConsoleNeedsLogin()
    {
        using var res = await http.GetAsync(new Uri("/api/console", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead);

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }

    [Fact]
    public async Task RconSendsTheCommandWithoutSlash()
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/rcon", new { command = " /time set day " }, csrf);

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(["rcon"], asked);
        Assert.Equal(["time set day"], lastArgs);
    }

    [Theory]
    [InlineData("""{"command":"  "}""")]
    [InlineData("nonsense")]
    public async Task RconRefusesEmptyOrBrokenBodies(string body)
    {
        var csrf = await LoginAsync();
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/rcon") { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") };
        req.Headers.Add(LoginApi.CsrfHeader, csrf);

        using var res = await http.SendAsync(req);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Empty(asked);
    }

    [Fact]
    public async Task ServerFormListsFieldsAndGroups()
    {
        await LoginAsync();

        var text = await http.GetStringAsync(new Uri("/api/server", UriKind.Relative));

        Assert.Contains("\"ready\":true", text, StringComparison.Ordinal);
        Assert.Contains("\"title\":\"Gameplay (world Notchland)\"", text, StringComparison.Ordinal);
        Assert.Contains("\"id\":\"view-distance\",\"group\":\"performance\",\"kind\":\"number\",\"label\":\"View distance\",\"value\":\"10\",\"min\":3,\"max\":32", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SavedServerSettingWaitsUntilTheNextStart()
    {
        var csrf = await LoginAsync();
        state = "online";
        session = new ServerSession { Start = DateTimeOffset.UtcNow.AddSeconds(5), BootSeconds = 60 };
        using var res = await PostAsync("/api/server/save", new { values = Edit("view-distance", "16") }, csrf);

        // the fake still reports 10, so the running 10 is what was typed over: pretend an older value ran
        File.WriteAllText(Path.Combine(dir, "settings-history.jsonl"), File.ReadAllText(Path.Combine(dir, "settings-history.jsonl")).Replace("\"old\":\"10\"", "\"old\":\"12\"", StringComparison.Ordinal));
        var waiting = await http.GetStringAsync(new Uri("/api/server", UriKind.Relative));
        session.Start = DateTimeOffset.UtcNow.AddMinutes(5);
        var restarted = await http.GetStringAsync(new Uri("/api/server", UriKind.Relative));

        Assert.Contains("\"waiting\":true,\"live\":\"12\"", waiting, StringComparison.Ordinal);
        Assert.DoesNotContain("\"waiting\":true", restarted, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ServerFormIsReadAndSavedForAWorld()
    {
        var csrf = await LoginAsync();
        worldSettings = true;

        using var master = await http.GetAsync(new Uri("/api/server?world=*", UriKind.Relative));
        Assert.Equal(HttpStatusCode.Conflict, master.StatusCode);
        using var res = await PostAsync("/api/server/save", new { values = new Dictionary<string, string> { ["difficulty"] = "hard" }, world = "Dner", reset = new List<string> { "view-distance" } }, csrf);

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Equal(["gameplay-reset view-distance Dner", "gameplay-set difficulty hard Dner"], sent.Where(s => s.StartsWith("gameplay-", StringComparison.Ordinal)).Order());
        Assert.All(SettingsHistory.Read(ConfigPath), c => Assert.Equal("Dner", c.World));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task UnknownWorldIsNotSavedSomewhereElse(bool readable)
    {
        var csrf = await LoginAsync();
        worldSettings = readable;

        using var res = await PostAsync("/api/server/save", new { values = new Dictionary<string, string> { ["difficulty"] = "hard" }, world = "Zombey" }, csrf);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.DoesNotContain(sent, s => s.Contains("-set ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ServerFormWaitsWhenPropsCannotBeRead()
    {
        await LoginAsync();
        propsReadable = false;

        var text = await http.GetStringAsync(new Uri("/api/server", UriKind.Relative));

        Assert.Contains("\"ready\":false", text, StringComparison.Ordinal);
        Assert.Contains("wake it once", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ServerCheckReportsChangesRiskAndBackupNote()
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/server/check", new { values = new Dictionary<string, string> { ["type"] = "Fabric", ["view-distance"] = "12" } }, csrf);
        var text = await res.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Contains("\"changes\":[\"Type: Paper -\\u003E Fabric\",\"View distance: 10 -\\u003E 12\"]", text, StringComparison.Ordinal);
        Assert.Contains("\"type\":\"may break the world\"", text, StringComparison.Ordinal);
        Assert.Contains("Last backup: none found.", text, StringComparison.Ordinal);
        Assert.DoesNotContain("props-set", sent);
    }

    [Fact]
    public async Task TypeChangeWarnsAboutAddonsWithoutAVersionAndSaveNeedsTheYes()
    {
        var csrf = await LoginAsync();
        var values = new Dictionary<string, string> { ["type"] = "Fabric", ["version"] = "1.21.4" };

        using var check = await PostAsync("/api/server/check", new { values }, csrf);
        using var refused = await PostAsync("/api/server/save", new { values }, csrf);

        var text = await check.Content.ReadAsStringAsync();
        Assert.Contains("not be loaded any more: veinminer.jar", text, StringComparison.Ordinal);
        Assert.Contains("\"addons\":true", text, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("addon-breaking Notchland 1.21.4 FABRIC", sent);
        Assert.DoesNotContain(sent, s => s.StartsWith("set-type", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AddonPlanListsWhatAnAddWouldInstall()
    {
        await LoginAsync();

        var plan = await http.GetStringAsync(new Uri("/api/worlds/addon-plan?world=Notchland&slug=veinminer", UriKind.Relative));

        Assert.Equal("[\"fabric-api 0.9\",\"veinminer 2.0\"]", plan);
        Assert.Contains("addon-plan Notchland veinminer", sent);
    }

    [Fact]
    public async Task AddonSearchAndAddGoToTheWorld()
    {
        var csrf = await LoginAsync();

        using var found = await http.GetAsync(new Uri("/api/worlds/addon-search?world=Notchland&q=vein", UriKind.Relative));
        using var added = await PostAsync("/api/worlds/addons/add", new { world = "Notchland", slug = "veinminer" }, csrf);

        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        Assert.Contains("addon-browse Notchland downloads - 0 vein", sent);
        Assert.Contains("addon-add Notchland veinminer", sent);
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
    }

    [Fact]
    public async Task ServerSaveSendsTheCommandsThenRestarts()
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/server/save", new { values = new Dictionary<string, string> { ["view-distance"] = "16" }, restart = true }, csrf);

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Equal(["props-set view-distance 16", "restart"], sent.Where(s => s.StartsWith("props-set", StringComparison.Ordinal) || s == "restart"));
    }

    [Fact]
    public async Task VersionChangeDuringABackupIsRefusedNotDropped()
    {
        var csrf = await LoginAsync();
        backupRunning = true;

        using var res = await PostAsync("/api/server/save", new { values = new Dictionary<string, string> { ["version"] = "1.21.5", ["view-distance"] = "16" } }, csrf);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("Version: wait for the backup", await res.Content.ReadAsStringAsync());
        Assert.DoesNotContain(sent, s => s.StartsWith("props-set", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ServerSaveStopsAtTheFirstFailureWithItsText()
    {
        var csrf = await LoginAsync();
        failing = "props-set";

        using var res = await PostAsync("/api/server/save", new { values = new Dictionary<string, string> { ["view-distance"] = "16" }, restart = true }, csrf);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("""{"error":"View distance: disk full","saved":[]}""", await res.Content.ReadAsStringAsync());
        Assert.DoesNotContain("restart", sent);
        Assert.Equal("[]", await http.GetStringAsync(new Uri("/api/settings-history", UriKind.Relative)));
    }

    [Fact]
    public async Task ServerSaveThatStopsHalfWayKeepsWhatWentThroughInTheHistory()
    {
        var csrf = await LoginAsync();
        failing = "props-set view-distance 16";

        using var res = await PostAsync("/api/server/save", new { values = new Dictionary<string, string> { ["difficulty"] = "hard", ["view-distance"] = "16", ["simulation-distance"] = "8" } }, csrf);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("""{"error":"View distance: disk full\nSaved: Difficulty\nNot saved: View distance, Simulation distance","saved":["difficulty"]}""", await res.Content.ReadAsStringAsync());
        var history = SettingsHistory.Read(ConfigPath);
        Assert.Equal(("difficulty", "hard"), (Assert.Single(history).Id, history[0].New));
    }

    [Fact]
    public async Task ServerVersionsRefuseAnUnknownType()
    {
        await LoginAsync();

        using var res = await http.GetAsync(new Uri("/api/server/versions?type=Dream", UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task WorldsAreListedAndLockedWhileTheServerRuns()
    {
        await LoginAsync();
        var asleep = await http.GetStringAsync(new Uri("/api/worlds", UriKind.Relative));
        state = "online";
        var online = await http.GetStringAsync(new Uri("/api/worlds", UriKind.Relative));

        Assert.Contains("\"worlds\":[{\"name\":\"Notchland\"", asleep, StringComparison.Ordinal);
        Assert.Contains("\"locks\":{}", asleep, StringComparison.Ordinal);
        Assert.Contains("\"details\":{\"Notchland\":{\"hardcore\":false", asleep, StringComparison.Ordinal);
        Assert.Contains("\"use\":\"stop the server first\"", online, StringComparison.Ordinal);
        Assert.Contains("\"pack-swap\":\"only while the server is asleep\"", online, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ManyWorldsAreReadFourAtATime()
    {
        await LoginAsync();
        manyWorlds = 12;
        int now = 0, most = 0;
        slow = async (cmd, ct) =>
        {
            if (cmd != "datapacks")
            {
                return;
            }

            most = Math.Max(most, Interlocked.Increment(ref now));
            await Task.Delay(50, ct);
            Interlocked.Decrement(ref now);
        };

        var json = await http.GetStringAsync(new Uri("/api/worlds", UriKind.Relative));

        Assert.Equal(14, sent.Count(s => s.StartsWith("datapacks ", StringComparison.Ordinal)));
        Assert.Contains("\"Extra11\":{", json, StringComparison.Ordinal);
        Assert.InRange(most, 2, WorldsApi.Parallel);
    }

    [Fact]
    public async Task NewWorldSetsThePropsThenCreatesIt()
    {
        var csrf = await LoginAsync();

        using var bad = await PostAsync("/api/worlds/new", new { name = "../x", seed = string.Empty, type = "normal", structures = true }, csrf);
        using var wrong = await PostAsync("/api/worlds/new", new { name = "Gronkh", seed = string.Empty, type = "void", structures = true }, csrf);
        Assert.DoesNotContain("world-create Gronkh", sent);
        using var ok = await PostAsync("/api/worlds/new", new { name = "Gronkh", seed = "42", type = "flat", structures = false, hardcore = true }, csrf);

        Assert.Equal([HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.OK], [bad.StatusCode, wrong.StatusCode, ok.StatusCode]);
        Assert.Equal(["props-set level-type flat", "props-set generate-structures false", "world-create Gronkh 42 hardcore=true"], sent.Where(s => s.Contains("-set ", StringComparison.Ordinal) || s.StartsWith("world-create", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task NewWorldChecksTypeAndVersionBeforeAnyProp()
    {
        var csrf = await LoginAsync();

        using var a = await PostAsync("/api/worlds/new", new { name = "Gronkh", seed = string.Empty, type = "flat", structures = false, server_type = "Bukkit" }, csrf);
        using var b = await PostAsync("/api/worlds/new", new { name = "Gronkh", seed = string.Empty, type = "flat", structures = false, version = "x y" }, csrf);
        using var ok = await PostAsync("/api/worlds/new", new { name = "Notch", seed = string.Empty, type = "Flat", structures = true, server_type = "Vanilla" }, csrf);

        Assert.Equal([HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.OK], [a.StatusCode, b.StatusCode, ok.StatusCode]);
        Assert.Equal(["props-set level-type flat", "props-set generate-structures true", "world-create Notch mc-type=VANILLA"], sent.Where(s => s.Contains("-set ", StringComparison.Ordinal) || s.StartsWith("world-create", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task NewWorldPassesItsValuesAndAFailureNamesTheField()
    {
        var csrf = await LoginAsync();

        using var ok = await PostAsync("/api/worlds/new", new { name = "Gronkh", seed = string.Empty, type = "normal", structures = true, settings = new Dictionary<string, string> { ["max-players"] = "8" }, version = "1.21.9", server_type = "FABRIC" }, csrf);
        failing = "world-create";
        using var bad = await PostAsync("/api/worlds/new", new { name = "Zombey", seed = string.Empty, type = "normal", structures = true }, csrf);

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Contains("world-create Gronkh max-players=8 mc-version=1.21.9 mc-type=FABRIC", sent);
        Assert.Equal(HttpStatusCode.Conflict, bad.StatusCode);
        Assert.False(bad.Headers.Contains("X-Error-Field"));
    }

    [Theory]
    [InlineData("difficulty", "bogus")]
    [InlineData("keep-inventory", "maybe")]
    [InlineData("fire-spread-radius", "5")]
    public async Task NewWorldWithABadSettingChangesNothing(string key, string value)
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/worlds/new", new { name = "Gronkh", seed = string.Empty, type = "flat", structures = false, settings = new Dictionary<string, string> { [key] = value } }, csrf);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal(key, Assert.Single(res.Headers.GetValues("X-Error-Field")));
        Assert.DoesNotContain(sent, s => s.StartsWith("props-set", StringComparison.Ordinal) || s.StartsWith("world-create", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Gronkh", true)]
    [InlineData("Zombey", false)]
    public async Task NewWorldThatFailsLatePutsTheOldPropsBackUnlessItWasMade(string name, bool back)
    {
        var csrf = await LoginAsync();
        failing = "world-create";
        madeAnyway = "Zombey";

        using var res = await PostAsync("/api/worlds/new", new { name, seed = string.Empty, type = "flat", structures = false }, csrf);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        string[] old = back ? ["props-set level-type minecraft:amplified", "props-set generate-structures true"] : [];
        Assert.Equal(["props-set level-type flat", "props-set generate-structures false", .. old], sent.Where(s => s.StartsWith("props-set", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task NewWorldFieldsAreTheGameSettingsOfThatVersion()
    {
        await LoginAsync();

        var old = await http.GetStringAsync(new Uri("/api/worlds/new-fields?version=1.19.4", UriKind.Relative));
        var now = await http.GetStringAsync(new Uri("/api/worlds/new-fields?version=1.21.9", UriKind.Relative));
        using var bad = await http.GetAsync(new Uri("/api/worlds/new-fields?version=x%20y", UriKind.Relative));

        Assert.Contains("\"lock\":\"from 1.20.5\"", old[old.IndexOf("accepts-transfers", StringComparison.Ordinal)..][..400], StringComparison.Ordinal);
        Assert.Contains("accepts-transfers", now, StringComparison.Ordinal);
        Assert.Contains("\"id\":\"gameplay:pvp\"", now, StringComparison.Ordinal);
        Assert.DoesNotContain("level-name", now, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    [Fact]
    public async Task OnlyAnotherWorldCanBeDeleted()
    {
        var csrf = await LoginAsync();

        using var active = await PostAsync("/api/worlds/delete", new { name = "Notchland" }, csrf);
        using var other = await PostAsync("/api/worlds/delete", new { name = "Dner" }, csrf);

        Assert.Equal([HttpStatusCode.Conflict, HttpStatusCode.OK], [active.StatusCode, other.StatusCode]);
        Assert.Equal(["world-delete Dner"], sent.Where(s => s.StartsWith("world-delete", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task RenameSendsBothNamesToTheCore()
    {
        var csrf = await LoginAsync();

        using var ok = await PostAsync("/api/worlds/rename", new { name = "Notchland", to = "Dnerland" }, csrf);

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Contains("world-rename Notchland Dnerland", sent);
    }

    [Fact]
    public async Task ModrinthBrowseDefaultsToPopularAndPassesPaging()
    {
        await LoginAsync();

        using var plain = await http.GetAsync(new Uri("/api/worlds/modrinth", UriKind.Relative));
        using var paged = await http.GetAsync(new Uri("/api/worlds/modrinth?q=vein+miner&sort=newest&category=magic&offset=20", UriKind.Relative));

        Assert.Equal(["modrinth-browse downloads - 0 ", "modrinth-browse newest magic 20 vein miner"], sent.Where(s => s.StartsWith("modrinth", StringComparison.Ordinal)));
        Assert.Contains("\"icon_url\":\"https://cdn.modrinth.com/i.png\"", await plain.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, paged.StatusCode);
    }

    [Fact]
    public async Task LinkWithoutAZipNameIsRefused()
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/worlds/packs/add-url", new { world = "Notchland", url = "https://example.org/download" }, csrf);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.DoesNotContain(sent, s => s.StartsWith("datapack-add", StringComparison.Ordinal));
    }

    [Fact]
    public async Task UploadIsCheckedThenHandedOverAsAParkedFile()
    {
        var csrf = await LoginAsync();
        using var zip = new MemoryStream();
        using (var z = new ZipArchive(zip, ZipArchiveMode.Create, true))
        {
            z.CreateEntry("pack.mcmeta");
        }

        using var ok = await UploadAsync("a.zip", zip.ToArray(), csrf);
        var handed = sent.Single(s => s.StartsWith("datapack-upload", StringComparison.Ordinal));
        using var text = await UploadAsync("b.zip", "hello"u8.ToArray(), csrf);

        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(zip.Length, parkedBytes);
        Assert.False(File.Exists(handed.Split(' ')[^1]));
        Assert.Equal(HttpStatusCode.BadRequest, text.StatusCode);
        Assert.Single(sent, s => s.StartsWith("datapack-upload", StringComparison.Ordinal));
    }

    [Fact]
    public async Task LogHistoryCarriesGroupAndSymbol()
    {
        await LoginAsync();

        var text = await http.GetStringAsync(new Uri("/api/log", UriKind.Relative));

        Assert.Equal(["events"], asked);
        Assert.Equal(["5000"], lastArgs);
        Assert.Contains("\"event\":\"player_joined\",\"player\":\"Notch\"", text, StringComparison.Ordinal);
        Assert.Contains("\"group\":\"player\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LogEventsComeAsLogLines()
    {
        await LoginAsync();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var res = await http.GetAsync(new Uri("/api/events", UriKind.Relative), HttpCompletionOption.ResponseHeadersRead, cts.Token);
        using var reader = new StreamReader(await res.Content.ReadAsStreamAsync(cts.Token));
        await NextAsync(reader, "dashboard", cts.Token);

        await events.Writer.WriteAsync(new ControlEvent { Event = "log", Log = new LogEntry { Time = DateTimeOffset.UnixEpoch, Event = "wake_started", Text = "waking up" } }, cts.Token);

        Assert.Contains("\"group\":\"wake\"", await NextAsync(reader, "log_line", cts.Token), StringComparison.Ordinal);
    }

    // data line of the next frame with this event name
    private static async Task<string> NextAsync(StreamReader reader, string name, CancellationToken ct)
    {
        while (await reader.ReadLineAsync(ct) is { } line)
        {
            if (line == "event: " + name)
            {
                return (await reader.ReadLineAsync(ct))!["data: ".Length..];
            }
        }

        throw new EndOfStreamException(name);
    }

    private IAsyncEnumerable<ControlEvent> ConsoleLines(CancellationToken ct) => console.Reader.ReadAllAsync(ct);

    private HttpClient Client(CookieContainer jar) =>
        new(new HttpClientHandler { CookieContainer = jar }) { BaseAddress = new Uri(app.Urls.First().Replace("0.0.0.0", "127.0.0.1", StringComparison.Ordinal)) };

    private async Task<HttpResponseMessage> UploadAsync(string name, byte[] body, string csrf)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/worlds/packs/upload?world=Notchland&name={name}") { Content = new ByteArrayContent(body) };
        req.Headers.Add(LoginApi.CsrfHeader, csrf);
        return await http.SendAsync(req);
    }

    private async Task<string> LoginAsync()
    {
        using var res = await PostAsync("/api/auth/login", new { password = Password });
        res.EnsureSuccessStatusCode();
        var state = await res.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        return state!["csrf"].ToString()!;
    }

    private async Task<HttpResponseMessage> PostAsync(string path, object? body, string? csrf = null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, path) { Content = body is null ? null : JsonContent.Create(body) };
        if (csrf is not null)
        {
            req.Headers.Add(LoginApi.CsrfHeader, csrf);
        }

        return await http.SendAsync(req);
    }

    private async Task<ControlResponse> Handle(string? cmd, string[] args, CancellationToken ct)
    {
        if (slow is not null)
        {
            await slow(cmd, ct);
        }

        return await Reply(cmd, args);
    }

    private Task<ControlResponse> Reply(string? cmd, string[] args)
    {
        string line;
        lock (asked)
        {
            asked.Add(cmd);
            lastOrigin = EventOrigin.Name;
            lastArgs = args;
            sent.Add(line = string.Join(' ', [cmd, .. args]));
        }

        if (failing is not null && (cmd == failing || line == failing))
        {
            return Task.FromResult<ControlResponse>(new ControlResponse { Error = "disk full" });
        }

        if (cmd == "props")
        {
            return Task.FromResult(propsReadable ? new PropsReply { Ok = true, Props = new() { ["env.VERSION"] = "1.21.4", ["env.TYPE"] = "PAPER", ["view-distance"] = "10", ["level-name"] = "Notchland", ["level-type"] = "minecraft:amplified" } } : new ControlResponse { Error = "asleep" });
        }

        if (cmd == "history" && session is not null)
        {
            return Task.FromResult<ControlResponse>(new HistoryReply { Ok = true, History = new() { LastSession = session } });
        }

        if (cmd == "gameplay")
        {
            return Task.FromResult<ControlResponse>(new GameplayReply { Ok = true, Values = new() { ["pvp"] = "true" } });
        }

        if (cmd == "world-settings")
        {
            return Task.FromResult(worldSettings ? new WorldSettingsReply { Ok = true, Current = "Notchland", Worlds = ["Notchland", "Dner"], Defaults = new() { ["view-distance"] = "10", ["difficulty"] = "easy" }, Own = new() { ["Notchland"] = [], ["Dner"] = new() { ["view-distance"] = "16" } } } : new ControlResponse { Error = "asleep" });
        }

        if (cmd is "whitelist" or "ops" or "bans")
        {
            return Task.FromResult<ControlResponse>(new TextReply { Ok = true, Message = "done" });
        }

        if (cmd == "player-lists")
        {
            return Task.FromResult<ControlResponse>(PlayerLists());
        }

        if (cmd == "motd-variables")
        {
            return Task.FromResult<ControlResponse>(new MotdVariablesReply { Ok = true, Variables = [new("world", "World and server", "Name of the world", "survival", "Notchland")] });
        }

        if (cmd == "player-details")
        {
            return Task.FromResult<ControlResponse>(new PlayerDetailsReply { Ok = true, Details = [new("Gronkh", "#e66185", null, "069a79f4-44e9-4726-a5be-fca90e38aaf5"), new("Notch", null, "Griefing", "b50ad385-829d-3141-a216-7e7d7539ba7f")] });
        }

        if (cmd is "uninstall-plan" or "uninstall" or "uninstall-status")
        {
            return Task.FromResult<ControlResponse>(new UninstallReply { Ok = true, Phase = cmd == "uninstall" ? "server" : "idle", Word = "uninstall", ServerPlan = ["keep backup survival /srv/backups/survival.tar.gz"], DevicePlan = ["delete service mcwod"] });
        }

        if (cmd == "events")
        {
            return Task.FromResult<ControlResponse>(new EventsReply { Ok = true, Events = [new LogEntry { Time = DateTimeOffset.UnixEpoch, Event = "player_joined", Player = "Notch", Text = "Notch joined", Source = "web" }] });
        }

        if (cmd == "trend")
        {
            return Task.FromResult<ControlResponse>(new TrendReply { Ok = true, Trend = new HistoryTrend { Range = args[0], Players = [new PlayerTrend { Name = "Gronkh", Seconds = 3600, Sessions = 2 }] } });
        }

        if (cmd == "worlds")
        {
            return Task.FromResult<ControlResponse>(new WorldsReply { Ok = true, Worlds = [new() { Name = "Notchland", Selected = true }, new() { Name = "Dner" }, .. Enumerable.Range(0, manyWorlds).Select(i => new WorldInfo { Name = $"Extra{i}" }), .. madeAnyway is { } made && sent.Any(s => s.StartsWith($"world-create {made}", StringComparison.Ordinal)) ? new WorldInfo[] { new() { Name = made } } : []], Backups = [new() { File = "Notchland-20260102-120000.tar.gz", World = "Notchland", SizeBytes = 2048, Created = DateTimeOffset.UnixEpoch.AddDays(1) }] });
        }

        if (cmd == "backups")
        {
            return Task.FromResult<ControlResponse>(new BackupsReply { Ok = true, Settings = new() { Enabled = true, IntervalHours = 6, KeepDays = 7 }, Backups = [new() { File = "server-20260101-120000.tar.gz", World = "server", SizeBytes = 1024, Created = DateTimeOffset.UnixEpoch }] });
        }

        if (cmd == "modrinth-browse")
        {
            return Task.FromResult<ControlResponse>(new ModrinthReply { Ok = true, Hits = [new() { Slug = "veinminer", Name = "VeinMiner", Author = "Notch", IconUrl = "https://cdn.modrinth.com/i.png" }] });
        }

        if (cmd == "addon-breaking")
        {
            return Task.FromResult<ControlResponse>(new AddonsReply { Ok = true, Addons = [new() { Name = "veinminer.jar", ModrinthSlug = "veinminer" }] });
        }

        if (cmd == "addon-plan")
        {
            return Task.FromResult<ControlResponse>(new TextReply { Ok = true, Message = "fabric-api 0.9\nveinminer 2.0" });
        }

        if (cmd == "addon-browse")
        {
            return Task.FromResult<ControlResponse>(new ModrinthReply { Ok = true, Hits = [] });
        }

        if (cmd == "datapack-upload")
        {
            parkedBytes = DatapackUpload.IsParked(args[2]) ? new FileInfo(args[2]).Length : -1;
        }

        return Task.FromResult<ControlResponse>(new StatusReply { Ok = true, State = state, Players = ["Gronkh"], Restoring = restoring ? true : null, BackupRunning = backupRunning ? true : null, PcAsleep = pcAsleep && args is ["pc"] ? true : null });
    }
}
