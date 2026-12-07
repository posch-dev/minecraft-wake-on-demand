using System.IO.Compression;
using System.Net;
using McWod.Core.Config;
using McWod.Core.Look;
using McWod.Look;
using McWod.Minecraft.Server;
using Microsoft.Extensions.Logging.Abstractions;

namespace McWod.Core.Tests.Look;

public sealed class DefaultIconTests : IDisposable
{
    private const string VersionUrl = "https://example.test/26.3.json";
    private const string JarUrl = "https://example.test/client.jar";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"mcwod-defico-{Guid.NewGuid():N}");

    private string File_ => Path.Combine(_dir, DefaultIcon.FileName);

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public async Task TakesTheIconFromTheJarScaledTo64AndLeavesNoJar()
    {
        Assert.True(await Icon(Mojang()).FetchAsync());
        Assert.NotNull(IconImage.TryLoadFile(File_));
        Assert.Equal([Path.GetFileName(File_)], Directory.GetFiles(_dir).Select(Path.GetFileName));
    }

    [Fact]
    public async Task ParallelFetchesDoNotTrampleEachOther()
    {
        var api = Mojang();
        Assert.All(await Task.WhenAll(Icon(api).FetchAsync(), Icon(api).FetchAsync()), Assert.True);
        Assert.Equal([Path.GetFileName(File_)], Directory.GetFiles(_dir).Select(Path.GetFileName));
    }

    [Fact]
    public async Task MissingEntryAndNoNetworkCacheNothing()
    {
        Assert.False(await Icon(Mojang(Jar("other.png", TestPng.Solid(8)))).FetchAsync());
        Assert.False(await Icon(new MojangFake(_ => throw new HttpRequestException("offline"))).FetchAsync());
        Assert.False(await Icon(new MojangFake(_ => ([], HttpStatusCode.BadGateway))).FetchAsync());
        Assert.Empty(Directory.Exists(_dir) ? Directory.GetFiles(_dir) : []);
    }

    [Fact]
    public async Task AskingFetchesInTheBackgroundAndRetriesLaterOnly()
    {
        var down = new MojangFake(_ => ([], HttpStatusCode.BadGateway));
        var slow = Icon(down, TimeSpan.FromHours(1));
        Assert.Null(slow.CachedPath);
        await down.WaitForRequestsAsync(1);
        await Task.Delay(100);
        Assert.Null(slow.CachedPath);
        Assert.Single(down.Requests);

        var api = Mojang();
        var icon = Icon(api, TimeSpan.Zero);
        var done = new TaskCompletionSource();
        icon.Fetched += done.SetResult;
        Assert.Null(icon.CachedPath);
        await done.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(File_, icon.CachedPath);
    }

    [Fact]
    public async Task OwnIconWinsAndOnlineHasTheDefaultToo()
    {
        Assert.True(await Icon(Mojang()).FetchAsync());
        var own = Path.Combine(_dir, "own.png");
        await File.WriteAllBytesAsync(own, TestPng.Solid(64, green: 90));
        var icons = new StatusIcons(Icon(Mojang()));
        var plain = new LookConfig { Badge = "none" };
        Assert.NotNull(icons.Get(plain, IconState.Asleep));
        Assert.NotNull(icons.Get(plain, IconState.Online));
        Assert.NotEqual(icons.Get(plain, IconState.Asleep), icons.Get(new LookConfig { Icon = own, Badge = "none" }, IconState.Asleep));
        Assert.Null(icons.Get(new LookConfig { Icon = Path.Combine(_dir, "missing.png") }, IconState.Asleep));
    }

    private static byte[] Jar(string entry, byte[] content)
    {
        using var ms = new MemoryStream();
        using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var s = zip.CreateEntry(entry).Open();
            s.Write(content);
        }

        return ms.ToArray();
    }

    private static MojangFake Mojang(byte[]? jar = null)
    {
        jar ??= Jar(DefaultIcon.EntryName, TestPng.Solid(128));
        return new MojangFake(url => url switch
        {
            GameVersions.MojangUrl => ("""{"latest":{"release":"26.3"},"versions":[{"id":"26.3","type":"release","url":"https://example.test/26.3.json"}]}"""u8.ToArray(), HttpStatusCode.OK),
            VersionUrl => (System.Text.Encoding.UTF8.GetBytes($$$$"""{"id":"26.3","downloads":{"client":{"url":"{{{{JarUrl}}}}","size":{{{{jar.Length}}}}}}}"""), HttpStatusCode.OK),
            JarUrl => (jar, HttpStatusCode.OK),
            _ => ([], HttpStatusCode.NotFound),
        });
    }

    private DefaultIcon Icon(MojangFake api, TimeSpan? retry = null) => new(new HttpClient(api), File_, NullLogger.Instance, retry);
}
