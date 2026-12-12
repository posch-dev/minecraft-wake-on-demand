using System.IO.Compression;
using McWod.Core;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public class DatapackTests
{
    [Fact]
    public void LevelDatListsAreRead()
    {
        var (on, off) = LevelDat.DataPacks(Nbt(["vanilla", "file/a.zip"], ["file/b.zip"]))!.Value;
        Assert.Equal(["vanilla", "file/a.zip"], on);
        Assert.Equal(["file/b.zip"], off);
        Assert.Null(LevelDat.DataPacks([1, 2, 3]));
        Assert.Null(LevelDat.DataPacks(Gzip([10, 0, 0, 3, 0])));
    }

    [Theory]
    [InlineData("There are 2 data packs enabled: [vanilla (built-in)], [file/a.zip]", "vanilla|file/a.zip")]
    [InlineData("There are 1 data pack(s) available: [bundle (feature)]", "bundle")]
    [InlineData("There are 2 data packs enabled: [vanilla (built-in)], [file/My Pack (v2).zip]", "vanilla|file/My Pack (v2).zip")]
    [InlineData("There are 1 data pack(s) available: [file/[1.21] a, b.zip]", "file/[1.21] a, b.zip")]
    [InlineData("There are 2 data packs enabled: [vanilla (built-in)], [file/a.zip (world)]", "vanilla|file/a.zip")]
    [InlineData("There are 1 data pack(s) enabled: [file/My Pack (v2) (world)]", "file/My Pack (v2)")]
    [InlineData("There are 6 data pack(s) enabled: [vanilla (built-in)], [file/bukkit (world)], [paper (built-in)], [file/Dungeons and Taverns v5.2.0.zip (world)], [file/Terralith_26.1_v2.6.2.zip (world)], [file/probe-pack.zip (world)]", "vanilla|file/bukkit|paper|file/Dungeons and Taverns v5.2.0.zip|file/Terralith_26.1_v2.6.2.zip|file/probe-pack.zip")]
    [InlineData("There are 3 data pack(s) enabled: [vanilla (built-in)], [file/a.zip (world)], [file/b...", "vanilla|file/a.zip")]
    [InlineData("There are no more data packs available", "")]
    [InlineData("", "")]
    public void ParsesPackLists(string reply, string ids) => Assert.Equal(ids, string.Join('|', DatapackAdmin.PackIds(reply)));

    [Fact]
    public async Task OfflineListUsesLevelDatAndPending()
    {
        var (admin, _, _) = Make();
        await admin.Datapacks.SetAsync("w", "c.zip", false, false);
        var l = await admin.Datapacks.ListAsync(null, false);
        Assert.Equal([("a.zip", true, false), ("b.zip", false, false), ("c.zip", false, true), ("new.zip", true, false)], l.Where(p => !p.Builtin).Select(p => (p.Name, p.Enabled, p.Pending)));
        Assert.Equal(1024, l[0].SizeBytes);
        Assert.Equal(["vanilla"], l.Where(p => p.Builtin).Select(p => p.Name));
    }

    [Fact]
    public async Task OnlineListAsksRconForTheRunningWorldOnly()
    {
        var (admin, rcon, _) = Make();
        rcon.OnRcon = () => rcon.RconCommands[^1].EndsWith("enabled", StringComparison.Ordinal) ? "There are 2 data packs enabled: [vanilla (built-in)], [file/b.zip]" : "There are 1 data pack available: [file/a.zip]";
        var l = await admin.Datapacks.ListAsync("w", true);
        Assert.Equal([("a.zip", false), ("b.zip", true), ("c.zip", null), ("new.zip", true)], l.Where(p => !p.Builtin).Select(p => (p.Name, p.Enabled)));
        Assert.Equal(["datapack list enabled", "datapack list available"], rcon.RconCommands);

        // other world: level.dat, no rcon
        rcon.RconCommands.Clear();
        Assert.True((await admin.Datapacks.ListAsync("other", true)).First(p => p.Name == "a.zip").Enabled);
        Assert.Empty(rcon.RconCommands);
    }

    [Fact]
    public async Task OfflineSavesThenApplyPendingSetsItOverRcon()
    {
        var file = Path.Combine(Directory.CreateTempSubdirectory("mcwod-dp").FullName, "gameplay.json");
        var (admin, rcon, _) = Make(new PendingGameplay(file));
        rcon.OnRcon = () => "Disabling data pack file/a.zip";
        Assert.Contains("next start", await admin.Datapacks.SetAsync("w", "a.zip", false, false), StringComparison.Ordinal);
        await admin.Datapacks.SetAsync("other", "a.zip", false, false);
        await admin.Datapacks.SetAsync("w", "b.zip", true, false);
        Assert.Empty(rcon.RconCommands);

        // survives a McWOD restart, only the running world's entries go out
        var (again, rcon2, _) = Make(new PendingGameplay(file));
        rcon2.OnRcon = () => "Done";
        await Assert.ThrowsAsync<BackendException>(() => again.ApplyPendingAsync("1.21.4"));
        rcon2.OnRcon = () => rcon2.RconCommands[^1].Contains("disable", StringComparison.Ordinal) ? "Disabling data pack file/x" : "Enabling data pack file/x";
        await again.ApplyPendingAsync("1.21.4");
        Assert.Equal(["datapack disable \"file/a.zip\"", "datapack enable \"file/b.zip\""], rcon2.RconCommands.Where(c => c.StartsWith("datapack", StringComparison.Ordinal)).Skip(1).Order());
        Assert.Equal(["datapack:other/a.zip"], new PendingGameplay(file).All.Keys.Where(k => !k.StartsWith("known:", StringComparison.Ordinal)));
        Directory.Delete(Path.GetDirectoryName(file)!, true);
    }

    [Fact]
    public async Task OnlineSetsOverRcon()
    {
        var (admin, rcon, _) = Make();
        rcon.OnRcon = () => "Enabling data pack file/a.zip";
        Assert.Equal("a.zip enabled", await admin.Datapacks.SetAsync("w", "a.zip", true, true));
        Assert.Equal(["datapack enable \"file/a.zip\""], rcon.RconCommands);

        // already on counts as done, an unknown file waits for the next start, anything else fails
        rcon.OnRcon = () => "Pack 'file/a.zip' is already enabled!";
        Assert.Equal("a.zip enabled", await admin.Datapacks.SetAsync("w", "a.zip", true, true));
        rcon.OnRcon = () => "Pack 'file/a.zip' is not enabled!";
        Assert.Equal("a.zip disabled", await admin.Datapacks.SetAsync("w", "a.zip", false, true));
        rcon.OnRcon = () => "Unknown data pack 'file/a.zip'";
        Assert.Contains("next start", await admin.Datapacks.SetAsync("w", "a.zip", true, true), StringComparison.Ordinal);
        rcon.OnRcon = () => "Unknown or incomplete command";
        Assert.Contains("next start", await admin.Datapacks.SetAsync("w", "a.zip", true, true), StringComparison.Ordinal);
        rcon.OnRcon = () => "boom";
        await Assert.ThrowsAsync<BackendException>(() => admin.Datapacks.SetAsync("w", "a.zip", true, true));
    }

    [Theory]
    [InlineData("w", "../a.zip")]
    [InlineData("w", "a/b.zip")]
    [InlineData("w", "a  b.zip")]
    [InlineData("w", " a.zip")]
    [InlineData("w", "a.zip ")]
    [InlineData("w", ".a.zip")]
    [InlineData("w", "a\\b.zip")]
    [InlineData("w", "a%20b.zip")]
    [InlineData("w", "a\nb.zip")]
    [InlineData("w", "..")]
    [InlineData("w", "")]
    [InlineData("w", "a\"; op x")]
    [InlineData("../w", "a.zip")]
    [InlineData("w x", "a.zip")]
    public async Task BadNamesNeverReachSshOrRcon(string world, string name)
    {
        var (admin, rcon, ssh) = Make();
        await Assert.ThrowsAsync<BackendException>(() => admin.Datapacks.SetAsync(world, name, true, true));
        await Assert.ThrowsAsync<BackendException>(() => admin.Datapacks.AddAsync(world, name, "https://example.org/a.zip"));
        await Assert.ThrowsAsync<BackendException>(() => admin.Datapacks.RemoveAsync(world, name));
        Assert.Empty(rcon.RconCommands);
        Assert.DoesNotContain(ssh.Sent, c => c.StartsWith("datapack", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("My Pack.zip")]
    [InlineData("[1.21] Vein (v2), final!.zip")]
    [InlineData("it's-a+b.c.zip")]
    public async Task NamesWithSpacesAndPunctuationWork(string name)
    {
        var (admin, rcon, ssh) = Make();
        await admin.Datapacks.SetAsync("w", name, true, true);
        await admin.Datapacks.AddAsync("w", name, "https://example.org/a.zip");
        await admin.Datapacks.RemoveAsync("w", name);
        var wire = name.Replace(" ", "%20", StringComparison.Ordinal);
        Assert.Equal([$"datapack enable \"file/{name}\""], rcon.RconCommands);
        Assert.Contains($"datapack-add w {wire} https://example.org/a.zip", ssh.Sent);
        Assert.Contains($"datapack-remove w {wire}", ssh.Sent);
    }

    [Fact]
    public async Task WorldHashIsTheShortSha256OfLevelDat()
    {
        var bytes = "level"u8.ToArray();
        var (admin, _, _) = Make(null, "level " + Convert.ToBase64String(bytes) + "\n");
        Assert.Equal(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes))[..12].ToLowerInvariant(), await admin.Datapacks.WorldHashAsync());
        var (none, _, _) = Make(null, "pack a.zip 1\n");
        Assert.Null(await none.Datapacks.WorldHashAsync());
    }

    [Fact]
    public async Task OnlineListShowsPacksTheGameHasEnabledEvenWhenLevelDatDoesNotKnowThem()
    {
        var (admin, rcon, _) = Make(null, "pack Dungeons%20and%20Taverns%20v5.2.0.zip 5\npack Terralith_26.1_v2.6.2.zip 5\npack probe-pack.zip 5\nlevel " + Convert.ToBase64String(Nbt(["vanilla"], [])) + "\n");
        rcon.OnRcon = () => rcon.RconCommands[^1].EndsWith("enabled", StringComparison.Ordinal)
            ? "There are 6 data pack(s) enabled: [vanilla (built-in)], [file/bukkit (world)], [paper (built-in)], [file/Dungeons and Taverns v5.2.0.zip (world)], [file/Terralith_26.1_v2.6.2.zip (world)], [file/probe-pack.zip (world)]"
            : "There are no more data packs available";
        var l = await admin.Datapacks.ListAsync("w", true);
        Assert.All(l.Where(p => !p.Builtin), p => Assert.True(p.Enabled, p.Name));
    }

    // level.dat: a and c on, b off, new unknown
    [Theory]
    [InlineData("[vanilla (built-in)], [file/a...", "[file/c.zip (world)]", true, true, false)] // b switched on since the save
    [InlineData("[vanilla (built-in)], [file/b.zip (world)]", "[file/c.zip (world)], [fil...", false, true, false)] // a switched off since
    [InlineData("[vanilla (built-in)], [fil...", "[file/c.zip (world)], [fil...", true, false, false)] // both cut: level.dat
    public async Task PacksPaperCutOffGetTheirStateFromTheOtherListOrLevelDat(string enabled, string available, bool a, bool b, bool c)
    {
        var (admin, rcon, _) = Make();
        rcon.OnRcon = () => "There are 9 data pack(s): " + (rcon.RconCommands[^1].EndsWith("enabled", StringComparison.Ordinal) ? enabled : available);
        var l = await admin.Datapacks.ListAsync("w", true);
        Assert.Equal([("a.zip", a), ("b.zip", b), ("c.zip", c), ("new.zip", null)], l.Where(p => !p.Builtin).Select(p => (p.Name, p.Enabled)));
        Assert.Equal(["vanilla"], l.Where(p => p.Builtin).Select(p => p.Name));
    }

    [Fact]
    public async Task NewPackIsOnWithTheNoteAndUnknownWhenAListIsCut()
    {
        var (admin, rcon, _) = Make();
        rcon.OnRcon = () => "There are 1 data pack(s): [vanilla (built-in)]";
        var whole = (await admin.Datapacks.ListAsync("w", true)).Single(p => p.Name == "new.zip");
        Assert.Equal((true, "active after the next start"), (whole.Enabled, DatapackNote.Describe(whole, [])));
        rcon.OnRcon = () => "There are 9 data pack(s): [vanilla (built-in)], [fil...";
        var cut = (await admin.Datapacks.ListAsync("w", true)).Single(p => p.Name == "new.zip");
        Assert.Equal((null, string.Empty), (cut.Enabled, DatapackNote.Describe(cut, [])));
    }

    [Fact]
    public async Task OnlineListBeatsAStaleSavedWish()
    {
        var file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            var pending = new PendingGameplay(file);
            var (admin, rcon, _) = Make(pending, "pack Terralith_26.1_v2.6.2.zip 5\n");
            await admin.Datapacks.SetAsync("w", "Terralith_26.1_v2.6.2.zip", false, false);
            rcon.OnRcon = () => rcon.RconCommands[^1].EndsWith("enabled", StringComparison.Ordinal) ? "There are 2 data pack(s) enabled: [vanilla (built-in)], [file/Terralith_26.1_v2.6.2.zip (world)]" : "There are no more data packs available";
            var p = Assert.Single(await admin.Datapacks.ListAsync("w", true), x => !x.Builtin);
            Assert.Equal((true, false), (p.Enabled, p.Pending));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public async Task ListHidesLeftoversAndOffBuiltins()
    {
        var (admin, _, _) = Make(null, "pack a.zip 5\nlevel " + Convert.ToBase64String(Nbt(["vanilla", "file/a.zip", "file/gone.zip"], ["minecart_improvements", "file/old.zip"])) + "\n");
        var l = await admin.Datapacks.ListAsync("w", false);
        Assert.Equal(["a.zip", "vanilla"], l.Select(p => p.Name));
    }

    [Fact]
    public async Task ListDecodesWireNames()
    {
        var (admin, _, _) = Make(null, "pack My%20Pack.zip 5\nlevel " + Convert.ToBase64String(Nbt(["file/My Pack.zip"], [])) + "\n");
        var p = Assert.Single(await admin.Datapacks.ListAsync("w", false));
        Assert.Equal(("My Pack.zip", true), (p.Name, p.Enabled));
    }

    [Fact]
    public async Task UploadPipesTheZipAndChecksItFirst()
    {
        var (admin, _, ssh) = Make();
        using var zip = new MemoryStream();
        using (var z = new ZipArchive(zip, ZipArchiveMode.Create, true))
        {
            z.CreateEntry("pack.mcmeta");
        }

        await admin.Datapacks.UploadAsync("w", "My Pack.zip", zip);
        Assert.Contains($"datapack-upload w My%20Pack.zip {zip.Length}", ssh.Sent);
        Assert.Equal(zip.ToArray(), ssh.Piped);

        ssh.Sent.Clear();
        using var empty = new MemoryStream();
        using (var z = new ZipArchive(empty, ZipArchiveMode.Create, true))
        {
            z.CreateEntry("other.txt");
        }

        await Assert.ThrowsAsync<BackendException>(() => admin.Datapacks.UploadAsync("w", "a.zip", empty));
        await Assert.ThrowsAsync<BackendException>(() => admin.Datapacks.UploadAsync("w", "a.jar", zip));
        await Assert.ThrowsAsync<BackendException>(() => admin.Datapacks.UploadAsync("../w", "a.zip", zip));
        await Assert.ThrowsAsync<BackendException>(() => admin.Datapacks.UploadAsync("w", "a.zip", new MemoryStream("hello"u8.ToArray())));
        Assert.Empty(ssh.Sent);
    }

    [Fact]
    public void OnlyParkedFilesCanBeUploaded()
    {
        Directory.CreateDirectory(DatapackUpload.Dir);
        var ours = Path.Combine(DatapackUpload.Dir, Guid.NewGuid().ToString("N") + ".zip"); // folder is the real one, shared
        File.WriteAllText(ours, "x");
        Assert.True(DatapackUpload.IsParked(ours));
        Assert.False(DatapackUpload.IsParked(Path.Combine(DatapackUpload.Dir, "..", Path.GetFileName(ours))));
        Assert.False(DatapackUpload.IsParked("/etc/passwd"));
        File.Delete(ours);
        Assert.False(DatapackUpload.IsParked(ours));
    }

    [Fact]
    public async Task AddAndRemoveGoToTheWrapper()
    {
        var pending = new PendingGameplay(null);
        var (admin, _, ssh) = Make(pending);
        await admin.Datapacks.AddAsync("w", "a.zip", "https://example.org/a.zip?x=1");
        await Assert.ThrowsAsync<BackendException>(() => admin.Datapacks.AddAsync("w", "a.zip", "https://example.org/a b"));
        Assert.Equal(["datapack-add w a.zip https://example.org/a.zip?x=1"], ssh.Sent.Where(c => c.StartsWith("datapack", StringComparison.Ordinal)));

        await admin.Datapacks.SetAsync("w", "a.zip", false, false);
        await admin.Datapacks.RemoveAsync("w", "a.zip");
        Assert.Contains("datapack-remove w a.zip", ssh.Sent);
        Assert.Empty(pending.All);
    }

    // compound "" { Data { Junk int, Longs long[], DataPacks { Enabled, Disabled } } }
    internal static byte[] Nbt(string[] enabled, string[] disabled)
    {
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        void Name(string s)
        {
            w.Write((byte)(s.Length >> 8));
            w.Write((byte)s.Length);
            w.Write(System.Text.Encoding.UTF8.GetBytes(s));
        }

        void Int(int v) => w.Write([(byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v]);
        void List(string n, string[] items)
        {
            w.Write((byte)9);
            Name(n);
            w.Write((byte)8);
            Int(items.Length);
            foreach (var i in items)
            {
                Name(i);
            }
        }

        w.Write((byte)10);
        Name(string.Empty);
        w.Write((byte)10);
        Name("Data");
        w.Write((byte)3);
        Name("Junk");
        Int(7);
        w.Write((byte)12);
        Name("Longs");
        Int(1);
        w.Write(new byte[8]);
        w.Write((byte)10);
        Name("DataPacks");
        List("Enabled", enabled);
        List("Disabled", disabled);
        w.Write((byte)0);
        w.Write((byte)0);
        w.Write((byte)0);
        w.Flush();
        return Gzip(ms.ToArray());
    }

    private static (ServerAdmin Admin, FakeBackend Rcon, DatapackRunner Ssh) Make(PendingGameplay? pending = null, string? packs = null)
    {
        var rcon = new FakeBackend { OnRcon = () => "Enabling data pack file/x" };
        var ssh = new DatapackRunner { Packs = packs };
        return (new ServerAdmin(ssh, rcon, pending), rcon, ssh);
    }

    private static byte[] Gzip(byte[] raw)
    {
        using var ms = new MemoryStream();
        using (var z = new GZipStream(ms, CompressionLevel.Fastest, true))
        {
            z.Write(raw);
        }

        return ms.ToArray();
    }
}
