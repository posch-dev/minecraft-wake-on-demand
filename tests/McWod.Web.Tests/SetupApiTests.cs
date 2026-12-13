using System.Net;
using System.Net.Http.Json;
using McWod.App.WebLogin;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Web.Tests;

public sealed class SetupApiTests : IAsyncLifetime
{
    private readonly string dir = Directory.CreateTempSubdirectory("mcwod-setup-web").FullName;
    private readonly FakeTimeProvider time = new(DateTimeOffset.UtcNow);
    private WebSetupStore setup = null!;
    private string token = null!;
    private WebApplication app = null!;
    private HttpClient http = null!;

    public async Task InitializeAsync()
    {
        setup = new WebSetupStore(Path.Combine(dir, "web-setup.json"));
        token = setup.Start(28565).Token;
        app = WebHost.BuildSetup(0, false, Path.Combine(dir, "config.yml"), setup, NullLoggerProvider.Instance, time);
        await app.StartAsync();
        http = Client();
    }

    public async Task DisposeAsync()
    {
        http.Dispose();
        await app.DisposeAsync();
        Directory.Delete(dir, true);
    }

    [Fact]
    public async Task AuthSaysSetupAndLockedBeforeTheToken()
    {
        var state = await http.GetFromJsonAsync<Dictionary<string, object>>(new Uri("/api/auth", UriKind.Relative));
        using var other = await http.GetAsync(new Uri("/api/status", UriKind.Relative));

        Assert.Equal("True", state!["setup"].ToString());
        Assert.Equal("False", state["logged_in"].ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, other.StatusCode);
    }

    [Fact]
    public async Task TokenAsTypedUnlocksWithStrictCookieAndCsrf()
    {
        using var res = await UnlockAsync(token.Replace("-", " ", StringComparison.Ordinal).ToLowerInvariant());
        var state = await res.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        using var other = await http.GetAsync(new Uri("/api/status", UriKind.Relative));
        using var noCsrf = await http.PostAsync(new Uri("/api/anything", UriKind.Relative), null);

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("True", state!["logged_in"].ToString());
        Assert.False(string.IsNullOrEmpty(state["csrf"].ToString()));
        var cookie = Assert.Single(res.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith(SetupApi.Cookie + "=", cookie, StringComparison.Ordinal);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, noCsrf.StatusCode);
    }

    [Fact]
    public async Task WrongTokensAreSlowedDownLikeTheLogin()
    {
        for (var i = 0; i < 4; i++)
        {
            using var wrong = await UnlockAsync("WXYZ-WXY" + (i + 2));
            Assert.Equal(HttpStatusCode.Forbidden, wrong.StatusCode);
        }

        using (var slowed = await UnlockAsync(token))
        {
            Assert.Equal(HttpStatusCode.TooManyRequests, slowed.StatusCode);
            Assert.Equal("Too many wrong tokens. Try again in 2 s.", await slowed.Content.ReadAsStringAsync());
        }

        time.Advance(TimeSpan.FromSeconds(2));
        using var ok = await UnlockAsync(token);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }

    [Fact]
    public async Task NewTokenEndsOpenSetupSessions()
    {
        using (await UnlockAsync(token))
        {
        }

        setup.Start(28565);
        var state = await http.GetFromJsonAsync<Dictionary<string, object>>(new Uri("/api/auth", UriKind.Relative));

        Assert.Equal("False", state!["logged_in"].ToString());
    }

    [Fact]
    public async Task WithoutSetupFileItPointsToTheCommand()
    {
        setup.End();
        using var res = await UnlockAsync(token);

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Contains("mcwod setup", await res.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    private HttpClient Client() =>
        new(new HttpClientHandler { CookieContainer = new CookieContainer() }) { BaseAddress = new Uri(app.Urls.First().Replace("0.0.0.0", "127.0.0.1", StringComparison.Ordinal)) };

    private Task<HttpResponseMessage> UnlockAsync(string t) =>
        http.PostAsJsonAsync(new Uri("/api/setup/unlock", UriKind.Relative), new { token = t });
}
