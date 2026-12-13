using System.Net;

namespace McWod.Web.Tests;

public sealed partial class WebHostTests
{
    [Fact]
    public async Task UninstallPlanAndStatusAreReadOnly()
    {
        await LoginAsync();
        var plan = await http.GetStringAsync(new Uri("/api/uninstall", UriKind.Relative));
        var status = await http.GetStringAsync(new Uri("/api/uninstall/status", UriKind.Relative));

        Assert.Contains("\"word\":\"uninstall\"", plan, StringComparison.Ordinal);
        Assert.Contains("keep backup survival /srv/backups/survival.tar.gz", plan, StringComparison.Ordinal);
        Assert.Contains("\"phase\":\"idle\"", status, StringComparison.Ordinal);
        Assert.Equal(["uninstall-plan", "uninstall-status"], asked);
    }

    [Fact]
    public async Task UninstallNeedsLoginAndCsrf()
    {
        using var anon = await PostAsync("/api/uninstall", new { word = "uninstall", password = Password });
        Assert.Equal(HttpStatusCode.Unauthorized, anon.StatusCode);

        await LoginAsync();
        using var noCsrf = await PostAsync("/api/uninstall", new { word = "uninstall", password = Password });
        Assert.Equal(HttpStatusCode.Forbidden, noCsrf.StatusCode);
        Assert.Empty(asked);
    }

    [Fact]
    public async Task UninstallChecksThePasswordAgainWithTheLoginBrake()
    {
        var csrf = await LoginAsync();
        for (var i = 0; i < 3; i++)
        {
            using var wrong = await PostAsync("/api/uninstall", new { word = "uninstall", password = "Notch" + i }, csrf);
            Assert.Equal(HttpStatusCode.Forbidden, wrong.StatusCode);
        }

        using var wait = await PostAsync("/api/uninstall", new { word = "uninstall", password = "Notch" }, csrf);
        Assert.Equal(HttpStatusCode.Forbidden, wait.StatusCode);
        using var slowed = await PostAsync("/api/uninstall", new { word = "uninstall", password = Password }, csrf);
        Assert.Equal(HttpStatusCode.TooManyRequests, slowed.StatusCode);
        Assert.Empty(asked);

        time.Advance(TimeSpan.FromSeconds(2));
        using var ok = await PostAsync("/api/uninstall", new { word = "uninstall", password = Password }, csrf);
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal(["uninstall uninstall"], sent);
    }
}
