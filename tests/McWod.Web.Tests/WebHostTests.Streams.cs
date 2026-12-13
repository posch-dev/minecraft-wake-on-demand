using System.Net;
using System.Net.Http.Json;
using McWod.App.Control;
using McWod.App.WebLogin;

namespace McWod.Web.Tests;

/// <summary>live streams end with their login.</summary>
public sealed partial class WebHostTests
{
    [Theory]
    [InlineData("/api/events", "logout")]
    [InlineData("/api/console", "logout")]
    [InlineData("/api/events", "web-password")]
    [InlineData("/api/events", "expired")]
    public async Task StreamEndsWithItsSession(string path, string how)
    {
        var csrf = await LoginAsync();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var reader = await StreamAsync(http, path, cts.Token);

        switch (how)
        {
            case "logout":
                using (var res = await PostAsync("/api/auth/logout", null, csrf))
                {
                    Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
                }

                break;
            case "web-password":
                // the shell command, another process with its own store
                new WebLoginStore(Path.Combine(dir, "web-login.json"), time).SetPassword("Paluten forever");
                break;
            default:
                time.Advance(TimeSpan.FromDays(31));
                break;
        }

        await reader.ReadToEndAsync(cts.Token);
    }

    [Fact]
    public async Task PasswordChangeEndsOnlyTheOtherStreams()
    {
        var csrf = await LoginAsync();
        using var other = Client(new CookieContainer());
        using (var login = await other.PostAsJsonAsync("/api/auth/login", new { password = Password }))
        {
            login.EnsureSuccessStatusCode();
        }

        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var mine = await StreamAsync(http, "/api/events", cts.Token);
        using var theirs = await StreamAsync(other, "/api/events", cts.Token);
        using (var res = await PostAsync("/api/auth/password", new { current = Password, new_password = "Paluten forever" }, csrf))
        {
            Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        }

        await theirs.ReadToEndAsync(cts.Token);
        await events.Writer.WriteAsync(new ControlEvent { Event = "player_joined", Name = "Notch" }, cts.Token);
        await NextAsync(mine, "player_joined", cts.Token);
    }

    [Fact]
    public async Task OpenStreamEndsWhenThePasswordIsSwitchedOn()
    {
        live.Web.RequirePassword = false;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        using var reader = await StreamAsync(http, "/api/events", cts.Token);

        live.Web.RequirePassword = true;

        await reader.ReadToEndAsync(cts.Token);
    }

    private static async Task<StreamReader> StreamAsync(HttpClient client, string path, CancellationToken ct) =>
        new(await client.GetStreamAsync(new Uri(path, UriKind.Relative), ct));
}
