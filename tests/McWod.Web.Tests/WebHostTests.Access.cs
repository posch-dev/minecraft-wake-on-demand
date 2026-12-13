using System.Net;
using System.Net.Http.Json;
using McWod.Core.Config;

namespace McWod.Web.Tests;

/// <summary>who may talk to the API without a login: every reachable_from + password combination.</summary>
public sealed partial class WebHostTests
{
    [Theory]
    [InlineData(WebConfig.Localhost, true)]
    [InlineData(WebConfig.Localhost, false)]
    [InlineData(WebConfig.Lan, false)]
    public async Task OpenNeedsNoLoginButStillTheCsrfToken(string reach, bool password)
    {
        (live.Web.ReachableFrom, live.Web.RequirePassword) = (reach, password);
        var csrf = await OpenCsrfAsync();

        Assert.Equal(HttpStatusCode.OK, await GetAsync("/api/status"));
        Assert.Equal(HttpStatusCode.OK, await GetAsync("/api/events"));
        using var noToken = await PostAsync("/api/actions/wake", null);
        using var ok = await PostAsync("/api/actions/wake", null, csrf);

        Assert.Equal(HttpStatusCode.Forbidden, noToken.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, ok.StatusCode);
        Assert.Contains("\"ok\":true", await ok.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        for (var i = 0; i < 100 && !asked.Contains("wake"); i++)
        {
            await Task.Delay(50);
        }

        Assert.Contains("wake", asked);
    }

    [Fact]
    public async Task LanWithPasswordStaysClosedAndSaysSo()
    {
        var state = await http.GetFromJsonAsync<Dictionary<string, object>>(new Uri("/api/auth", UriKind.Relative));

        Assert.Equal("False", state!["open"].ToString());
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync("/api/status"));
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync("/api/events"));
    }

    [Fact]
    public async Task PasswordSwitchIsLive()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync("/api/status"));
        live.Web.RequirePassword = false;
        Assert.Equal(HttpStatusCode.OK, await GetAsync("/api/status"));
        live.Web.RequirePassword = true;
        Assert.Equal(HttpStatusCode.Unauthorized, await GetAsync("/api/status"));
    }

    [Theory]
    [InlineData(WebConfig.Localhost, "localhost:28565", HttpStatusCode.OK)]
    [InlineData(WebConfig.Localhost, "127.0.0.1:28565", HttpStatusCode.OK)]
    [InlineData(WebConfig.Localhost, "[::1]:28565", HttpStatusCode.OK)]
    [InlineData(WebConfig.Localhost, "evil.example.org", HttpStatusCode.MisdirectedRequest)]
    [InlineData(WebConfig.Localhost, "192.168.1.50", HttpStatusCode.MisdirectedRequest)]
    [InlineData(WebConfig.Lan, "192.168.1.50:28565", HttpStatusCode.OK)]
    [InlineData(WebConfig.Lan, "mcwod-pi", HttpStatusCode.OK)]
    [InlineData(WebConfig.Lan, "mcwod.local", HttpStatusCode.OK)]
    [InlineData(WebConfig.Lan, "evil.example.org", HttpStatusCode.MisdirectedRequest)]
    public async Task OpenChecksTheHostHeader(string reach, string host, HttpStatusCode expected)
    {
        (live.Web.ReachableFrom, live.Web.RequirePassword) = (reach, false);

        Assert.Equal(expected, await GetAsync("/api/auth", host));
    }

    [Fact]
    public async Task HostIsNotCheckedWhereTheLoginProtects()
    {
        Assert.Equal(HttpStatusCode.OK, await GetAsync("/api/auth", "mcwod.example.duckdns.org"));
    }

    private async Task<string> OpenCsrfAsync()
    {
        var state = await http.GetFromJsonAsync<Dictionary<string, object>>(new Uri("/api/auth", UriKind.Relative));
        Assert.Equal("True", state!["open"].ToString());
        Assert.Equal("True", state["logged_in"].ToString());
        return state["csrf"].ToString()!;
    }

    private async Task<HttpStatusCode> GetAsync(string path, string? host = null)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, path);
        req.Headers.Host = host;
        using var res = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead);
        return res.StatusCode;
    }
}
