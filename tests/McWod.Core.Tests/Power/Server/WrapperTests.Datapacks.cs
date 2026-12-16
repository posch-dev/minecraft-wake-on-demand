using System.IO.Compression;
using System.Net;

namespace McWod.Core.Tests.Power.Server;

// datapacks: list, add, upload, modrinth, remove
public sealed partial class WrapperTests
{
    [Fact]
    public void DatapacksListsOnlyDirectPacks()
    {
        World("w");
        var dp = Directory.CreateDirectory(Path.Combine(Data, "w", "datapacks")).FullName;
        File.WriteAllText(Path.Combine(dp, "a.zip"), "x");
        File.WriteAllText(Path.Combine(dp, "My Pack.zip"), "x");
        File.WriteAllText(Path.Combine(dp, ".b.zip.part"), "x");
        File.WriteAllText(Path.Combine(dp, "readme.txt"), "x");
        Directory.CreateDirectory(Path.Combine(dp, "folder"));
        var lines = Run("datapacks w", "false").Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(["pack My%20Pack.zip", "pack a.zip", "pack folder", "level"], lines.Select(l => l.StartsWith("level", StringComparison.Ordinal) ? "level" : string.Join(' ', l.Split(' ').Take(2))));
        Assert.Equal("level " + Convert.ToBase64String("w"u8), lines[^1]);
        World("empty");
        Assert.StartsWith("level ", Run("datapacks empty", "false").Out, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("datapacks ../w")]
    [InlineData("datapack-add w a.zip ftp://example.org/a.zip")]
    [InlineData("datapack-add w a.zip https://example.org/a b")]
    [InlineData("datapack-add w a%2Fb.zip https://example.org/a.zip")]
    [InlineData("datapack-add w a%20%20b.zip https://example.org/a.zip")]
    [InlineData("datapack-add w %20a.zip https://example.org/a.zip")]
    [InlineData("datapack-add w a.zip%20 https://example.org/a.zip")]
    [InlineData("datapack-add w a.%20..%2F.zip https://example.org/a.zip")]
    [InlineData("datapack-remove w a%20..%2F..%2Fw")]
    [InlineData("datapack-remove w a%20b%2F")]
    [InlineData("datapack-add w a.jar https://example.org/a.zip")]
    [InlineData("datapack-add w ../a.zip https://example.org/a.zip")]
    [InlineData("datapack-add w a/b.zip https://example.org/a.zip")]
    [InlineData("datapack-add w .a.zip https://example.org/a.zip")]
    [InlineData("datapack-add w a.zip")]
    [InlineData("datapack-remove w ../w")]
    [InlineData("datapack-remove w a/b.zip")]
    [InlineData("datapack-remove w ..")]
    [InlineData("datapack-remove w -rf")]
    [InlineData("datapack-remove w")]
    public void DatapackArgsAreChecked(string cmd)
    {
        World("w");
        Assert.Equal(2, Run(cmd, "false").Code);
    }

    [Fact]
    public async Task DatapackAddDownloadsChecksAndRefuses()
    {
        World("w");
        var (http, port) = StartHttp();
        using var closeHttp = http;
        using var zip = new MemoryStream();
        using (var z = new ZipArchive(zip, ZipArchiveMode.Create, true))
        {
            z.CreateEntry("pack.mcmeta");
        }

        var good = zip.ToArray();
        var serve = Task.Run(async () =>
        {
            while (http.IsListening)
            {
                var c = await http.GetContextAsync().ConfigureAwait(true);
                var body = c.Request.Url!.AbsolutePath switch { "/ok.zip" => good, "/text" => "hello"u8.ToArray(), _ => [] };
                c.Response.StatusCode = c.Request.Url.AbsolutePath == "/gone" ? 404 : 200;
                await c.Response.OutputStream.WriteAsync(body);
                c.Response.Close();
            }
        });
        var url = $"http://127.0.0.1:{port}";
        var packs = Path.Combine(Data, "w", "datapacks");
        Assert.Equal(0, Run($"datapack-add w My%20[1.21]%20Pack%20(v2),%20it's!.zip {url}/ok.zip", "true").Code);
        Assert.Equal(good, File.ReadAllBytes(Path.Combine(packs, "My [1.21] Pack (v2), it's!.zip")));
        Assert.Equal(0, Run($"datapack-add w a.zip {url}/ok.zip", "true").Code);
        Assert.Equal(good, File.ReadAllBytes(Path.Combine(packs, "a.zip")));
        Assert.Contains("exists", Run($"datapack-add w a.zip {url}/ok.zip", "true").Err, StringComparison.Ordinal);
        Assert.Contains("not a zip", Run($"datapack-add w b.zip {url}/text", "true").Err, StringComparison.Ordinal);
        Assert.Contains("download failed", Run($"datapack-add w c.zip {url}/gone", "true").Err, StringComparison.Ordinal);
        Assert.Equal(["My [1.21] Pack (v2), it's!.zip", "a.zip"], Directory.GetFileSystemEntries(packs).Select(Path.GetFileName).Order());
        http.Stop();
        await Task.WhenAny(serve, Task.Delay(1000));
    }

    [Theory]
    [InlineData("datapack-upload w a.zip")]
    [InlineData("datapack-upload w a.zip 0")]
    [InlineData("datapack-upload w a.zip 52428801")]
    [InlineData("datapack-upload w a.zip 1x")]
    [InlineData("datapack-upload w ../a.zip 5")]
    [InlineData("datapack-upload w a.jar 5")]
    [InlineData("datapack-upload ../w a.zip 5")]
    public void DatapackUploadArgsAreChecked(string cmd)
    {
        World("w");
        Assert.Equal(2, Run(cmd, "false", stdin: [1, 2, 3, 4, 5]).Code);
    }

    [Fact]
    public void DatapackUploadTakesTheZipFromStdin()
    {
        World("w");
        using var zip = new MemoryStream();
        using (var z = new ZipArchive(zip, ZipArchiveMode.Create, true))
        {
            z.CreateEntry("pack.mcmeta");
        }

        var good = zip.ToArray();
        var packs = Path.Combine(Data, "w", "datapacks");
        Assert.Equal(0, Run($"datapack-upload w My%20Pack.zip {good.Length}", "true", stdin: [.. good, 9, 9]).Code);
        Assert.Equal(good, File.ReadAllBytes(Path.Combine(packs, "My Pack.zip")));
        Assert.Contains("exists", Run($"datapack-upload w My%20Pack.zip {good.Length}", "true", stdin: good).Err, StringComparison.Ordinal);
        Assert.Contains("incomplete", Run($"datapack-upload w b.zip {good.Length + 1}", "true", stdin: good).Err, StringComparison.Ordinal);
        Assert.Contains("not a zip", Run("datapack-upload w c.zip 5", "true", stdin: "hello"u8.ToArray()).Err, StringComparison.Ordinal);
        Assert.Equal(["My Pack.zip"], Directory.GetFileSystemEntries(packs).Select(Path.GetFileName));
    }

    [Theory]
    [InlineData("datapack-modrinth w a.zip http://cdn.modrinth.com/a.zip HASH")]
    [InlineData("datapack-modrinth w a.zip https://cdn.modrinth.com.evil.example/a.zip HASH")]
    [InlineData("datapack-modrinth w a.zip https://evil.example/cdn.modrinth.com/a.zip HASH")]
    [InlineData("datapack-modrinth w a.zip https://cdn.modrinth.com@evil.example/a.zip HASH")]
    [InlineData("datapack-modrinth w a.zip https://cdn.modrinth.com/a.zip?x=1 HASH")]
    [InlineData("datapack-modrinth w a.zip https://cdn.modrinth.com/a.zip abc")]
    [InlineData("datapack-modrinth w a.zip https://cdn.modrinth.com/a.zip")]
    [InlineData("datapack-modrinth w a.jar https://cdn.modrinth.com/a.zip HASH")]
    [InlineData("datapack-modrinth w ../a.zip https://cdn.modrinth.com/a.zip HASH")]
    public void DatapackModrinthArgsAreChecked(string cmd)
    {
        World("w");
        Assert.Equal(2, Run(cmd.Replace("HASH", new string('a', 128), StringComparison.Ordinal), "false").Code);
    }

    [Fact]
    public void DatapackModrinthChecksTheHashAndFollowsNoRedirects()
    {
        World("w");
        using var zip = new MemoryStream();
        using (var z = new ZipArchive(zip, ZipArchiveMode.Create, true))
        {
            z.CreateEntry("pack.mcmeta");
        }

        var src = Path.Combine(dir, "src.zip");
        File.WriteAllBytes(src, zip.ToArray());
        var good = Convert.ToHexStringLower(System.Security.Cryptography.SHA512.HashData(zip.ToArray()));
        var curl = Path.Combine(dir, "curl");
        File.WriteAllText(curl, $"#!/bin/sh\nprintf '%s\\n' \"$*\" > \"$FAKE_LOG.curl\"\nwhile [ $# -gt 0 ]; do [ \"$1\" = -o ] && cp '{src}' \"$2\"; shift; done\n");
        File.SetUnixFileMode(curl, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var packs = Path.Combine(Data, "w", "datapacks");
        var url = "https://cdn.modrinth.com/data/P/versions/V/Vein%20Miner.zip";

        var bad = Run($"datapack-modrinth w Vein%20Miner.zip {url} {new string('0', 128)}", "true");
        Assert.Contains("checksum mismatch", bad.Err, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFileSystemEntries(packs));

        Assert.Equal(0, Run($"datapack-modrinth w Vein%20Miner.zip {url} {good}", "true").Code);
        Assert.Equal(["Vein Miner.zip"], Directory.GetFileSystemEntries(packs).Select(Path.GetFileName));
        var args = File.ReadAllText(Path.Combine(dir, "log.curl"));
        Assert.Contains("--proto =https", args, StringComparison.Ordinal);
        Assert.DoesNotContain("-L", args, StringComparison.Ordinal);
        Assert.Contains(url, args, StringComparison.Ordinal);
        Assert.Contains("exists", Run($"datapack-modrinth w Vein%20Miner.zip {url} {good}", "true").Err, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("mp-modrinth w datapacks a.jar https://cdn.modrinth.com/a.jar HASH")]
    [InlineData("mp-modrinth w mods a.zip https://cdn.modrinth.com/a.jar HASH")]
    [InlineData("mp-modrinth w mods ../a.jar https://cdn.modrinth.com/a.jar HASH")]
    [InlineData("mp-modrinth w mods a.jar https://cdn.modrinth.com.evil.example/a.jar HASH")]
    [InlineData("mp-modrinth w plugins a.jar http://cdn.modrinth.com/a.jar HASH")]
    [InlineData("mp-remove w mods ../a.jar")]
    [InlineData("mp-remove w mods a.jar abc")]
    [InlineData("mp-list w config")]
    [InlineData("mp-list w mods md5")]
    public void AddonArgsAreChecked(string cmd)
    {
        World("w");
        Assert.Equal(2, Run(cmd.Replace("HASH", new string('a', 128), StringComparison.Ordinal), "false").Code);
    }

    [Fact]
    public void AddonsAreListedDownloadedHashCheckedAndRemoved()
    {
        World("w");
        byte[] jar = [0x50, 0x4B, 3, 4, 1];

        var src = Path.Combine(dir, "src.jar");
        File.WriteAllBytes(src, jar);
        var good = Convert.ToHexStringLower(System.Security.Cryptography.SHA512.HashData(jar));
        var curl = Path.Combine(dir, "curl");
        File.WriteAllText(curl, $"#!/bin/sh\nwhile [ $# -gt 0 ]; do [ \"$1\" = -o ] && cp '{src}' \"$2\"; shift; done\n");
        File.SetUnixFileMode(curl, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        var mods = Path.Combine(Data, ".mcwod-worlds", "w", "mods");
        var url = "https://cdn.modrinth.com/data/P/versions/V/Fabric%20API.jar";

        Assert.Equal(string.Empty, Run("mp-list w mods", "false").Out);
        Assert.Contains("checksum mismatch", Run($"mp-modrinth w mods Fabric%20API.jar {url} {new string('0', 128)}", "true").Err, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFileSystemEntries(mods));
        Assert.Equal(0, Run($"mp-modrinth w mods Fabric%20API.jar {url} {good}", "true").Code);
        Assert.Contains("exists", Run($"mp-modrinth w mods Fabric%20API.jar {url} {good}", "true").Err, StringComparison.Ordinal);
        Assert.StartsWith("jar Fabric%20API.jar ", Run("mp-list w mods", "false").Out, StringComparison.Ordinal);
        File.WriteAllBytes(Path.Combine(mods, "odd&.jar"), jar);
        var sums = Run("mp-list w mods sha512", "false").Out.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal([$"Fabric%20API.jar {good}", $"- {good}"], sums.Select(l => l.Split(' ')).Select(p => $"{p[1]} {p[3]}"));
        File.Delete(Path.Combine(mods, "odd&.jar"));
        Assert.Contains("another file", Run($"mp-remove w mods Fabric%20API.jar {new string('0', 128)}", "true").Err, StringComparison.Ordinal);
        Assert.Equal(0, Run($"mp-remove w mods Fabric%20API.jar {good}", "true").Code);
        Assert.Empty(Directory.GetFileSystemEntries(mods));
        Assert.Equal(0, Run($"mp-modrinth w mods Fabric%20API.jar {url} {good}", "true").Code);
        Assert.Contains("stop the server", Run("mp-remove w mods Fabric%20API.jar", "true").Err, StringComparison.Ordinal);
        Assert.Contains("no mods file", Run("mp-remove w mods nope.jar", "false").Err, StringComparison.Ordinal);
        Assert.Equal(0, Run("mp-remove w mods Fabric%20API.jar", "false").Code);
        Assert.Empty(Directory.GetFileSystemEntries(mods));
    }

    [Fact]
    public void AddonsWorkOnTheSelectedWorldBeforeItsFirstSave()
    {
        // first start: the dir is there, level.dat comes with the first save
        Directory.CreateDirectory(Path.Combine(Data, "fresh"));
        File.WriteAllText(Path.Combine(Data, "server.properties"), "level-name=fresh\n");
        Assert.Equal(0, Run("mp-list fresh plugins", "true").Code);
        Assert.Contains("no world other", Run("mp-list other plugins", "true").Err, StringComparison.Ordinal);
    }

    [Fact]
    public void DatapackRemoveBacksUpAndStaysInsideDatapacks()
    {
        World("w");
        var packs = Directory.CreateDirectory(Path.Combine(Data, "w", "datapacks")).FullName;
        File.WriteAllText(Path.Combine(packs, "a.zip"), "x");
        File.WriteAllText(Path.Combine(packs, "My Pack (1).zip"), "x");
        Directory.CreateDirectory(Path.Combine(packs, "dir"));
        File.WriteAllText(Path.Combine(Data, "keep.zip"), "x");
        File.CreateSymbolicLink(Path.Combine(packs, "link.zip"), Path.Combine(Data, "keep.zip"));

        Assert.Contains("stop the server", Run("datapack-remove w a.zip", "true").Err, StringComparison.Ordinal);
        Assert.Contains("refusing links", Run("datapack-remove w link.zip", "false").Err, StringComparison.Ordinal);
        Assert.Contains("no datapack", Run("datapack-remove w level.dat", "false").Err, StringComparison.Ordinal);
        Assert.Contains("no datapack", Run("datapack-remove w a.jar", "false").Err, StringComparison.Ordinal);
        Assert.Equal(0, Run("datapack-remove w a.zip", "false").Code);
        Assert.Equal(0, Run("datapack-remove w dir", "false").Code);
        Assert.Equal(0, Run("datapack-remove w My%20Pack%20(1).zip", "false").Code);
        Assert.False(File.Exists(Path.Combine(packs, "My Pack (1).zip")));
        Assert.False(File.Exists(Path.Combine(packs, "a.zip")));
        Assert.False(Directory.Exists(Path.Combine(packs, "dir")));
        Assert.True(File.Exists(Path.Combine(Data, "keep.zip")));
        Assert.True(File.Exists(Path.Combine(Data, "w", "level.dat")));
        Assert.True(Directory.GetFiles(Path.Combine(dir, "world-backups"), "w-*").Length >= 1);
    }

    // HttpListener knows no port 0, so try until one is free
    private static (HttpListener Http, int Port) StartHttp()
    {
        while (true)
        {
            var http = new HttpListener();
            var port = Random.Shared.Next(20000, 60000);
            http.Prefixes.Add($"http://127.0.0.1:{port}/");
            try
            {
                http.Start();
                return (http, port);
            }
            catch (HttpListenerException)
            {
                http.Close();
            }
        }
    }
}
