using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using McWod.Core.Tests.Look;
using McWod.Look.Items;
using McWod.Minecraft.Server;
using Microsoft.Extensions.Logging.Abstractions;
using StbImageSharp;

namespace McWod.Core.Tests.Look.Items;

// own little jar, nothing from Mojang
public sealed class ItemTexturesTests : IDisposable
{
    private const string VersionUrl = "https://example.test/26.4.json";
    private const string IndexUrl = "https://example.test/index.json";
    private const string JarUrl = "https://example.test/client.jar";
    private static readonly byte[] Logo = TestPng.Solid(8, green: 50);

    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-items").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public async Task LoadsOnlyTheItemsThisVersionHasAndTheLogo()
    {
        var bow = TestPng.Solid(16);
        var textures = Textures(Mojang(Jar(("bow", bow), ("cake", TestPng.Solid(16, green: 9)), ("not_ours", bow))));
        Assert.Equal(ItemCatalog.All, ItemTextures.Usable(_dir));
        Assert.Null(textures.Find("bow"));

        Assert.True(await textures.FetchAsync());

        Assert.Equal(["bow", "cake"], ItemTextures.Usable(_dir).Select(i => i.Id));
        Assert.Equal(bow, await File.ReadAllBytesAsync(textures.Find("bow")!));
        Assert.Equal(Logo, await File.ReadAllBytesAsync(textures.Find(ItemTextures.Logo)!));
        Assert.Null(textures.Find("not_ours"));
        Assert.Null(textures.Find("../world-items/bow"));
    }

    [Fact]
    public async Task LeavesTheBigRestOfTheJarAlone()
    {
        var jar = Jar(("bow", TestPng.Solid(16)), ("filler", RandomNumberGenerator.GetBytes(3_000_000)));
        var api = Mojang(jar);

        Assert.True(await Textures(api).FetchAsync());

        // end + directory and the bow, 512 KB at most each
        Assert.InRange(api.Requests.Count(r => r == JarUrl), 1, 3);
    }

    [Fact]
    public async Task DyesLeatherAndKeepsItsOverlay()
    {
        var textures = Textures(Mojang(Jar(("leather_boots", Pixels([200, 200, 200, 255], [100, 100, 100, 255], [0, 0, 0, 0])), ("leather_boots_overlay", Pixels([0, 0, 0, 0], [7, 8, 9, 255], [0, 0, 0, 0])))));

        Assert.True(await textures.FetchAsync());

        var img = ImageResult.FromMemory(await File.ReadAllBytesAsync(textures.Find("leather_boots")!), ColorComponents.RedGreenBlueAlpha);
        Assert.Equal([125, 79, 50, 255, 7, 8, 9, 255, 0, 0, 0, 0], img.Data);
    }

    [Fact]
    public async Task FailedLoadsChangeNothing()
    {
        Assert.False(await Textures(new MojangFake(_ => throw new HttpRequestException("offline"))).FetchAsync());
        Assert.False(await Textures(Mojang(Jar(("not_ours", Logo)))).FetchAsync());
        Assert.False(await Textures(Mojang(new byte[100])).FetchAsync());
        Assert.False(await Textures(Mojang(Jar(("bow", Logo)), wholeFilesOnly: true)).FetchAsync());

        Assert.Equal(ItemCatalog.All, ItemTextures.Usable(_dir));
    }

    [Fact]
    public async Task MissingOnesLoadInTheBackgroundOnce()
    {
        var api = Mojang(Jar(("bow", Logo)));
        var textures = Textures(api);
        var done = new TaskCompletionSource();
        textures.Fetched += done.SetResult;

        textures.LoadMissing();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var asked = api.Requests.Count;
        textures.LoadMissing();

        Assert.NotNull(textures.Find("bow"));
        Assert.Equal(asked, api.Requests.Count);
    }

    private static byte[] Jar(params (string Id, byte[] Png)[] items)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (id, png) in items)
            {
                using var s = zip.CreateEntry($"{ItemTextures.JarFolder}{id}.png").Open();
                s.Write(png);
            }
        }

        return ms.ToArray();
    }

    private static byte[] Pixels(params byte[][] rgba)
    {
        using var ms = new MemoryStream();
        new StbImageWriteSharp.ImageWriter().WritePng([.. rgba.SelectMany(p => p)], rgba.Length, 1, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, ms);
        return ms.ToArray();
    }

    private static MojangFake Mojang(byte[] jar, bool wholeFilesOnly = false)
    {
        var hash = Convert.ToHexStringLower(CryptographicOperations.HashData(HashAlgorithmName.SHA1, Logo));
        return new MojangFake(url => url switch
        {
            GameVersions.MojangUrl => (Encoding.UTF8.GetBytes($$$"""{"latest":{"release":"26.4"},"versions":[{"id":"26.4","type":"release","url":"{{{VersionUrl}}}"}]}"""), HttpStatusCode.OK),
            VersionUrl => (Encoding.UTF8.GetBytes($$$"""{"id":"26.4","assetIndex":{"url":"{{{IndexUrl}}}"},"downloads":{"client":{"url":"{{{JarUrl}}}","size":{{{jar.Length}}} } } }"""), HttpStatusCode.OK),
            IndexUrl => (Encoding.UTF8.GetBytes($$$"""{"objects":{"{{{ItemTextures.LogoAsset}}}":{"hash":"{{{hash}}}"} } }"""), HttpStatusCode.OK),
            JarUrl => (jar, HttpStatusCode.OK),
            _ when url == $"{ItemTextures.AssetUrl}{hash[..2]}/{hash}" => (Logo, HttpStatusCode.OK),
            _ => ([], HttpStatusCode.NotFound),
        })
        {
            WholeFilesOnly = wholeFilesOnly,
        };
    }

    private ItemTextures Textures(MojangFake api) => new(new HttpClient(api), _dir, NullLogger.Instance, TimeSpan.Zero);
}
