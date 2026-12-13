using System.Net;
using McWod.Core.Config;

namespace McWod.Web.Tests;

/// <summary>Look page per world: own and standard values, saving for one world, unknown world.</summary>
public sealed partial class WebHostTests
{
    [Fact]
    public async Task LookWorldSaveKeepsConfigAndShowsOwnAndStandard()
    {
        var csrf = await LoginAsync();
        worldSettings = true;

        using var res = await PostAsync("/api/look/save", new { world = "Dner", values = new Dictionary<string, string> { ["motd-online"] = "§aDner", ["icon-source"] = "world" } }, csrf);
        var master = ConfigLoader.Load(ConfigPath, _ => null).Servers[0];
        var dner = await http.GetStringAsync(new Uri("/api/look?world=Dner", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        Assert.Equal(new McWod.Core.Config.MotdConfig().Online, master.Motd.Online);
        Assert.Equal("default", master.Look.EffectiveIconSource());
        Assert.Contains("\"id\":\"motd-online\"", dner, StringComparison.Ordinal);
        Assert.Contains("\"own\":true", dner, StringComparison.Ordinal);
        Assert.Contains("\"master\":\"default\"", dner, StringComparison.Ordinal);
    }

    [Fact]
    public async Task IconSourceDefaultSticksAfterAnUpload()
    {
        var csrf = await LoginAsync();
        worldSettings = true;
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/look/icon?world=Dner") { Content = new ByteArrayContent(Png(64)) };
        req.Headers.Add(LoginApi.CsrfHeader, csrf);
        using var up = await http.SendAsync(req);

        using var save = await PostAsync("/api/look/save", new { world = "Dner", values = new Dictionary<string, string> { ["icon-source"] = "default" } }, csrf);
        var seen = await http.GetStringAsync(new Uri("/api/look?world=Dner", UriKind.Relative));

        Assert.Equal(HttpStatusCode.NoContent, save.StatusCode);
        Assert.Contains("\"label\":\"Icon\",\"value\":\"default\"", seen, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LookWorldGetsItsOwnOnlineIcon()
    {
        var csrf = await LoginAsync();
        worldSettings = true;
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/look/icon?world=Dner") { Content = new ByteArrayContent(Png(64)) };
        req.Headers.Add(LoginApi.CsrfHeader, csrf);

        using var up = await http.SendAsync(req);
        var file = Path.Combine(Path.GetDirectoryName(ConfigPath)!, "look-icon-online-" + Convert.ToHexStringLower("Dner"u8.ToArray()) + ".png");
        var existed = File.Exists(file);
        using var down = await PostAsync("/api/look/icon/remove?world=Dner", new { }, csrf);

        Assert.Equal(HttpStatusCode.NoContent, up.StatusCode);
        Assert.True(existed);
        Assert.Equal(HttpStatusCode.NoContent, down.StatusCode);
        Assert.False(File.Exists(file));
        Assert.Equal(string.Empty, ConfigLoader.Load(ConfigPath, _ => null).Servers[0].Look.Icon);
    }

    [Fact]
    public async Task LookPreviewShowsTheIconOfTheWorld()
    {
        var csrf = await LoginAsync();
        worldSettings = true;
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/look/icon?world=Dner") { Content = new ByteArrayContent(Png(64)) };
        req.Headers.Add(LoginApi.CsrfHeader, csrf);
        using var up = await http.SendAsync(req);

        using var own = await PostAsync("/api/look/preview", new { values = new Dictionary<string, string>(), world = "Dner" }, csrf);
        using var master = await PostAsync("/api/look/preview", new { values = new Dictionary<string, string>(), world = "Notchland" }, csrf);

        Assert.Contains("\"base\":\"custom\"", await own.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.DoesNotContain("\"base\":\"custom\"", await master.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task LookUnknownWorldIsRefused()
    {
        await LoginAsync();
        worldSettings = true;

        using var res = await http.GetAsync(new Uri("/api/look?world=Nowhere", UriKind.Relative));

        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
    }

    [Fact]
    public async Task LookOfTheConfigCountsForEveryWorldAndStaysThere()
    {
        var csrf = await LoginAsync();
        worldSettings = true;
        var file = Path.Combine(Path.GetDirectoryName(ConfigPath)!, "look-icon.png");
        await File.WriteAllBytesAsync(file, Png(64));
        ConfigFile.Update(ConfigPath, c => c.Servers[0].Look.Icon = file);

        using var icon = await http.GetAsync(new Uri("/api/look/icon/online?world=Dner", UriKind.Relative));
        using var asleep = await http.GetAsync(new Uri("/api/look/icon/asleep?world=Notchland", UriKind.Relative));
        using var preview = await PostAsync("/api/look/preview", new { values = new Dictionary<string, string>(), world = "Dner" }, csrf);

        Assert.Equal(HttpStatusCode.OK, icon.StatusCode);
        Assert.Equal(HttpStatusCode.OK, asleep.StatusCode);
        Assert.Contains("\"base\":\"custom\"", await preview.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        Assert.Equal(file, ConfigLoader.Load(ConfigPath, _ => null).Servers[0].Look.Icon);
        Assert.True(File.Exists(file));
    }
}
