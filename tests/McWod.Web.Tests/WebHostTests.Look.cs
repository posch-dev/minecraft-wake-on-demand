using System.Net;
using McWod.Core.Config;
using StbImageWriteSharp;

namespace McWod.Web.Tests;

/// <summary>Look page: badge + MOTD form, rendered icons, icon upload; all in the temp dir.</summary>
public sealed partial class WebHostTests
{
    [Fact]
    public async Task LookFormListsBadgeAndMotdRows()
    {
        await LoginAsync();

        var text = await http.GetStringAsync(new Uri("/api/look", UriKind.Relative));

        Assert.Contains("\"id\":\"badge\",\"group\":\"badge\",\"kind\":\"choice\"", text, StringComparison.Ordinal);
        Assert.Contains("\"id\":\"badge-corner\"", text, StringComparison.Ordinal);
        Assert.Contains("\"id\":\"motd-asleep\"", text, StringComparison.Ordinal);
        Assert.Contains("\"id\":\"icon-source\"", text, StringComparison.Ordinal);
        Assert.DoesNotContain("\"id\":\"icon\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LookSaveWritesBadgeAndMotd()
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/look/save", new { values = new Dictionary<string, string> { ["badge"] = "dots", ["motd-online"] = "§aOpen" } }, csrf);
        var saved = ConfigLoader.Load(ConfigPath, _ => null).Servers[0];

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Equal("dots", saved.Look.Badge);
        Assert.Contains("\"text\":\"Open\"", saved.Motd.Online, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LookPreviewColoursTheMotdLines()
    {
        var csrf = await LoginAsync();

        using var res = await PostAsync("/api/look/preview", new { values = new Dictionary<string, string> { ["motd-mode"] = "same", ["motd-online"] = "§cHot\\n§#00ff80ok" } }, csrf);
        var text = await res.Content.ReadAsStringAsync();

        Assert.Contains("\"base\":\"none\"", text, StringComparison.Ordinal);
        Assert.Contains("\"asleep\":[[{\"text\":\"Hot\",\"color\":\"#ff5555\",\"format\":\"\"}],[{\"text\":\"ok\",\"color\":\"#00ff80\"", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LookPreviewSaysWhichStatesHaveAPictureOfTheirOwn()
    {
        var csrf = await LoginAsync();
        var values = new { values = new Dictionary<string, string>() };
        using var before = await PostAsync("/api/look/preview", values, csrf);
        using var up = await UploadIconAsync(Png(64), csrf, "/api/look/icon/asleep");
        using var after = await PostAsync("/api/look/preview", values, csrf);

        Assert.Contains("\"own_asleep\":false,\"own_waking\":false", await before.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Contains("\"own_asleep\":true,\"own_waking\":false", await after.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task LookListsTheVariablesAndThePreviewFillsThem()
    {
        var csrf = await LoginAsync();

        var list = await http.GetStringAsync(new Uri("/api/look/variables", UriKind.Relative));
        using var res = await PostAsync("/api/look/preview", new { values = new Dictionary<string, string> { ["motd-mode"] = "same", ["motd-online"] = "{world} {nope}" } }, csrf);

        Assert.Contains("\"name\":\"world\",\"group\":\"World and server\",\"about\":\"Name of the world\",\"example\":\"survival\",\"value\":\"Notchland\"", list, StringComparison.Ordinal);
        Assert.Contains("\"text\":\"Notchland {nope}\"", await res.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task UploadedIconIsRenderedWithTheBadgeOfTheEdits()
    {
        var csrf = await LoginAsync();
        using var none = await http.GetAsync(new Uri("/api/look/icon/asleep", UriKind.Relative));

        using var up = await UploadIconAsync(Png(64), csrf);
        var asleep = await http.GetByteArrayAsync(new Uri("/api/look/icon/asleep", UriKind.Relative));
        var online = await http.GetByteArrayAsync(new Uri("/api/look/icon/online", UriKind.Relative));
        var none2 = await http.GetByteArrayAsync(new Uri("/api/look/icon/asleep?badge=none", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NotFound, none.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, up.StatusCode);
        Assert.Equal(Path.Combine(dir, "look-icon.png"), ConfigLoader.Load(ConfigPath, _ => null).Servers[0].Look.Icon);
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], asleep[..4]);
        Assert.NotEqual(asleep, online);
        Assert.Equal(online, none2);
    }

    [Theory]
    [InlineData(32, "The image is 32x32, the icon must be 64x64.")]
    [InlineData(0, "not a readable")]
    public async Task UploadChecksTheContent(int edge, string expected)
    {
        var csrf = await LoginAsync();

        using var res = await UploadIconAsync(edge == 0 ? [1, 2, 3, 4, 5, 6, 7, 8] : Png(edge), csrf);

        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Contains(expected, await res.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Empty(ConfigLoader.Load(ConfigPath, _ => null).Servers[0].Look.Icon);
    }

    [Fact]
    public async Task UploadOverTheLimitIsRefused()
    {
        var csrf = await LoginAsync();

        using var res = await UploadIconAsync(new byte[300 * 1024], csrf);

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, res.StatusCode);
    }

    [Fact]
    public async Task WorldSourceShowsTheWorldItemWithBadge()
    {
        await LoginAsync();
        worldIcon = Path.Combine(dir, "item.png");
        await File.WriteAllBytesAsync(worldIcon, Png(16));

        var world = await http.GetByteArrayAsync(new Uri("/api/look/icon/asleep?icon-source=world", UriKind.Relative));
        var plain = await http.GetByteArrayAsync(new Uri("/api/look/icon/asleep?icon-source=world&badge=none", UriKind.Relative));
        using var other = await http.GetAsync(new Uri("/api/look/icon/asleep", UriKind.Relative));

        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], world[..4]);
        Assert.NotEqual(world, plain);
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
    }

    [Fact]
    public async Task RemoveGoesBackToTheDefault()
    {
        var csrf = await LoginAsync();
        (await UploadIconAsync(Png(64), csrf)).Dispose();

        using var res = await PostAsync("/api/look/icon/remove", new { }, csrf);

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Empty(ConfigLoader.Load(ConfigPath, _ => null).Servers[0].Look.Icon);
        Assert.False(File.Exists(Path.Combine(dir, "look-icon.png")));
    }

    private static byte[] Png(int edge)
    {
        var rgba = new byte[edge * edge * 4];
        Array.Fill(rgba, (byte)200);
        using var ms = new MemoryStream();
        new ImageWriter().WritePng(rgba, edge, edge, ColorComponents.RedGreenBlueAlpha, ms);
        return ms.ToArray();
    }

    private async Task<HttpResponseMessage> UploadIconAsync(byte[] bytes, string csrf, string url = "/api/look/icon")
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url) { Content = new ByteArrayContent(bytes) };
        req.Headers.Add(LoginApi.CsrfHeader, csrf);
        return await http.SendAsync(req);
    }
}
