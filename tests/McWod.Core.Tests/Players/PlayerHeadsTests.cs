using System.Net;
using System.Text;
using McWod.Core.Tests.Look;
using McWod.Players;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using StbImageSharp;
using StbImageWriteSharp;

namespace McWod.Core.Tests.Players;

public sealed class PlayerHeadsTests : IDisposable
{
    private const string Account = "069a79f4-44e9-4726-a5be-fca90e38aaf5";
    private const string Cracked = "b50ad385-829d-3141-a216-7e7d7539ba7f";
    private static readonly byte[] Face = [200, 150, 100, 255];
    private static readonly byte[] Hat = [10, 20, 30, 255];

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"mcwod-heads-{Guid.NewGuid():N}");
    private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public async Task CutsTheHeadOutOfTheSkinAndKeepsIt()
    {
        var api = Mojang(Skin(64, Hat));
        var heads = Heads(api);

        var file = await heads.FileAsync(Account);

        Assert.Equal(Hat, Pixel(await File.ReadAllBytesAsync(file!), 0));
        Assert.Equal([PlayerHeads.ProfileUrl + "069a79f444e94726a5befca90e38aaf5", PlayerHeads.SkinUrl + "abc123"], api.Requests);
        Assert.Equal(file, await heads.FileAsync(Account));
        Assert.Equal(2, api.Requests.Count);
    }

    [Fact]
    public async Task CrackedPlayersAreNeverAskedFor()
    {
        var api = Mojang(Skin(64, Hat));

        Assert.Null(await Heads(api).FileAsync(Cracked));
        Assert.Null(await Heads(api).FileAsync("../config"));
        Assert.Empty(api.Requests);
    }

    [Fact]
    public async Task WithoutNetworkItWaitsBeforeTheNextTry()
    {
        var api = new MojangFake(_ => ([], HttpStatusCode.ServiceUnavailable));
        var heads = Heads(api);

        Assert.Null(await heads.FileAsync(Account));
        Assert.Null(await heads.FileAsync(Account));
        Assert.Single(api.Requests);

        _time.Advance(TimeSpan.FromMinutes(11));
        Assert.Null(await heads.FileAsync(Account));
        Assert.Equal(2, api.Requests.Count);
    }

    [Fact]
    public async Task OldHeadStaysWhenTheRefreshFails()
    {
        var up = true;
        var good = Mojang(Skin(64, Hat));
        var api = new MojangFake(url => up ? good.Answer(url) : ([], HttpStatusCode.ServiceUnavailable));
        var heads = Heads(api);
        var file = await heads.FileAsync(Account);
        up = false;
        _time.Advance(TimeSpan.FromDays(2));

        Assert.Equal(file, await heads.FileAsync(Account));
        Assert.Equal(3, api.Requests.Count);
    }

    [Fact]
    public async Task AccountWithoutASkinHasNoHead()
    {
        var api = new MojangFake(url => (Profile("{}"), HttpStatusCode.OK));

        Assert.Null(await Heads(api).FileAsync(Account));
    }

    [Fact]
    public void HatLiesOverTheFace()
    {
        Assert.Equal(Hat, Pixel(PlayerHeads.Cut(Skin(64, Hat)), 5));
        Assert.Equal(Face, Pixel(PlayerHeads.Cut(Skin(64, [1, 2, 3, 0])), 5));
    }

    [Fact]
    public void SolidHatBlockOfAnOldSkinIsLeftOut() => Assert.Equal(Face, Pixel(PlayerHeads.Cut(Skin(32, [0, 0, 0, 255])), 5));

    [Fact]
    public void OtherPicturesAreRefused() => Assert.Throws<InvalidDataException>(() => PlayerHeads.Cut(TestPng.Solid(16)));

    private static MojangFake Mojang(byte[] skin) => new(url => url.StartsWith(PlayerHeads.ProfileUrl, StringComparison.Ordinal)
        ? (Profile("""{"SKIN":{"url":"http://textures.minecraft.net/texture/abc123"}}"""), HttpStatusCode.OK)
        : (skin, HttpStatusCode.OK));

    private static byte[] Profile(string textures) =>
        Encoding.UTF8.GetBytes($$"""{"id":"x","properties":[{"name":"textures","value":"{{Convert.ToBase64String(Encoding.UTF8.GetBytes($$"""{"textures":{{textures}}}"""))}}"}]}""");

    private static byte[] Skin(int height, byte[] hat)
    {
        var rgba = new byte[64 * height * 4];
        for (var y = 8; y < 16; y++)
        {
            for (var x = 0; x < 8; x++)
            {
                Face.CopyTo(rgba, ((y * 64) + 8 + x) * 4);
                hat.CopyTo(rgba, ((y * 64) + 40 + x) * 4);
            }
        }

        using var ms = new MemoryStream();
        new ImageWriter().WritePng(rgba, 64, height, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, ms);
        return ms.ToArray();
    }

    private static byte[] Pixel(byte[] png, int at)
    {
        var img = ImageResult.FromMemory(png, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        Assert.Equal((8, 8), (img.Width, img.Height));
        return img.Data[(at * 4)..((at + 1) * 4)];
    }

    private PlayerHeads Heads(MojangFake api) => new(new HttpClient(api), _dir, _time, NullLogger.Instance);
}
