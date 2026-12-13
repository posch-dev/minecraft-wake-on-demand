using System.Net;

namespace McWod.Web.Tests;

/// <summary>log and console downloads.</summary>
public sealed partial class WebHostTests
{
    [Fact]
    public async Task LogExportIsAFileWithHeaderAndHonoursTheView()
    {
        await LoginAsync();

        using var res = await http.GetAsync(new Uri("/api/log/export?filter=player&level=info&search=Notch", UriKind.Relative));
        var text = await res.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Matches(@"^attachment; filename=""mcwod-log-\d{8}-\d{6}\.log""$", res.Content.Headers.ContentDisposition!.ToString());
        Assert.StartsWith("McWOD export", text, StringComparison.Ordinal);
        Assert.Contains("filter player, level info, search \"Notch\"", text, StringComparison.Ordinal);
        Assert.Contains("[INFO] Notch joined", text, StringComparison.Ordinal);
        Assert.Contains("RAM            unknown (server asleep)", text, StringComparison.Ordinal);
        Assert.DoesNotContain("192.168.1.50", text, StringComparison.Ordinal);
        Assert.Equal(["events", "status"], asked.Where(a => a is "status" or "events"));
        Assert.Contains("events 5000", sent);
    }

    [Fact]
    public async Task LogExportWithoutSettingsIsJustTheLines()
    {
        await LoginAsync();

        var text = await http.GetStringAsync(new Uri("/api/log/export?scope=all&settings=0", UriKind.Relative));

        Assert.Matches(@"^1970-01-01 \d\d:\d\d:\d\d \[INFO\] Notch joined\n$", text);
        Assert.DoesNotContain("status", asked);
    }

    [Theory]
    [InlineData("filter=nope")]
    [InlineData("level=loud")]
    public async Task LogExportRefusesUnknownFilterOrLevel(string query)
    {
        await LoginAsync();

        using var res = await http.GetAsync(new Uri("/api/log/export?" + query, UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }

    [Fact]
    public async Task ConsoleExportCensorsTheLinesOnlyWithSettings()
    {
        var csrf = await LoginAsync();
        var lines = new[] { "[12:00:01] [Server thread/INFO]: Gronkh joined from 10.0.0.7" };

        using var with = await PostAsync("/api/console/export", new { lines, settings = true }, csrf);
        using var bare = await PostAsync("/api/console/export", new { lines, settings = false }, csrf);

        Assert.Contains("Gronkh joined from <hidden>", await with.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(lines[0] + "\n", await bare.Content.ReadAsStringAsync());
        Assert.Contains("mcwod-console-", bare.Content.Headers.ContentDisposition!.FileName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExportNeedsLogin()
    {
        using var res = await http.GetAsync(new Uri("/api/log/export", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
    }
}
