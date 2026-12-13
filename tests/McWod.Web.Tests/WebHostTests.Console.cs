using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace McWod.Web.Tests;

/// <summary>console completion and colours, log source.</summary>
public sealed partial class WebHostTests
{
    private static readonly string[] FormatLines = ["§6Gronkh§r joined", "plain"];

    [Fact]
    public async Task CompletionHasCommandsAndPlayerList()
    {
        await LoginAsync();

        var json = await http.GetFromJsonAsync<JsonElement>(new Uri("/api/console/complete", UriKind.Relative));

        Assert.Contains("say", json.GetProperty("commands").EnumerateArray().Select(e => e.GetString()));
        Assert.Equal(JsonValueKind.Array, json.GetProperty("players").ValueKind);
    }

    [Fact]
    public async Task FormatGivesRunsPerLineAndEmptyColourForPlain()
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/console/format", new { lines = FormatLines }, csrf);
        var json = JsonDocument.Parse(await res.Content.ReadAsStringAsync()).RootElement;

        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("#ffaa00", json[0][0].GetProperty("color").GetString());
        Assert.Equal("Gronkh", json[0][0].GetProperty("text").GetString());
        Assert.Equal(string.Empty, json[1][0].GetProperty("color").GetString());
    }

    [Fact]
    public async Task RequestsAreTheWebsForTheLogSource()
    {
        await LoginAsync();

        await http.GetStringAsync(new Uri("/api/log", UriKind.Relative));

        Assert.Equal("web", lastOrigin);
    }

    [Theory]
    [InlineData("source=web", true)]
    [InlineData("source=auto", false)]
    [InlineData("from=1970-01-01T00:00:00Z&to=1970-01-02T00:00:00Z", true)]
    [InlineData("from=1971-01-01T00:00:00Z", false)]
    public async Task LogExportHonoursSourceAndTimeRange(string query, bool kept)
    {
        await LoginAsync();

        var text = await http.GetStringAsync(new Uri("/api/log/export?settings=0&" + query, UriKind.Relative));

        Assert.Equal(kept, text.Contains("Notch joined", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("source=nope")]
    [InlineData("from=yesterday")]
    public async Task LogExportRefusesBadSourceOrTime(string query)
    {
        await LoginAsync();

        using var res = await http.GetAsync(new Uri("/api/log/export?" + query, UriKind.Relative));

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
    }
}
