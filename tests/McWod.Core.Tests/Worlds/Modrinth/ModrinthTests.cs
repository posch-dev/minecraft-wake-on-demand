using System.Net;
using McWod.Core;
using McWod.Minecraft.Server;
using McWod.Worlds.Admin;
using McWod.Worlds.Modrinth;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Worlds.Modrinth;

public class ModrinthTests
{
    private const string Hash = "83048337eed5c250532c48cb5d6a632aa7ee24e0518a8e49cf3ca5e96caa0a25a052857bd32a841f1d11d92665a1f50b395d268a149593cde78d5bd3947e0b71";

    private const string Versions = $$"""
        [{"id":"beta1","version_number":"2.0-beta","version_type":"beta","files":[{"hashes":{"sha512":"{{Hash}}"},"url":"https://cdn.modrinth.com/data/P/versions/beta1/v-2.0-beta.zip","filename":"v-2.0-beta.zip","primary":true}]},
         {"id":"rel2","version_number":"1.3.6","version_type":"release","files":[
           {"hashes":{"sha512":"aa"},"url":"https://cdn.modrinth.com/data/P/versions/rel2/extra.zip","filename":"extra.zip","primary":false},
           {"hashes":{"sha512":"{{Hash}}"},"url":"https://cdn.modrinth.com/data/P/versions/rel2/Vein%20Miner%20v1.3.6.zip","filename":"Vein Miner v1.3.6.zip","primary":true}]},
         {"id":"rel1","version_number":"1.3.5","version_type":"release","files":[{"hashes":{"sha512":"bb"},"url":"https://cdn.modrinth.com/x.zip","filename":"x.zip","primary":true}]}]
        """;

    private const string Fabric = "level-name=w\nenv.VERSION=1.21.4\nenv.TYPE=FABRIC\n";

    [Fact]
    public async Task SearchAsksForDatapacksOfThisVersionAndSendsUserAgent()
    {
        var api = new ModrinthApi(_ => """{"hits":[{"slug":"veinminer","title":"VeinMiner","downloads":105481479,"description":"Mine the whole vein"},{"slug":"b","title":"B","downloads":1,"description":""}]}""");
        var hits = await Client(api).SearchAsync("vein miner", "1.21.4");
        Assert.Equal(["veinminer", "b"], hits.Select(h => h.Slug));
        Assert.Equal(("VeinMiner", 105481479L, "Mine the whole vein"), (hits[0].Name, hits[0].Downloads, hits[0].Summary));
        var url = Uri.UnescapeDataString(api.Requests.Single().Url);
        Assert.Contains("query=vein miner", url, StringComparison.Ordinal);
        Assert.Contains("""[["categories:datapack"],["versions:1.21.4"]]""", url, StringComparison.Ordinal);
        Assert.Equal("McWOD/1.2.3 (https://github.com/example/mcwod)", api.Requests.Single().Agent);
    }

    [Fact]
    public async Task LatestPrefersNewestReleaseAndPrimaryFile()
    {
        var api = new ModrinthApi(_ => Versions);
        var f = (await Client(api).LatestAsync("veinminer", "1.21.4"))!;
        Assert.Equal(("rel2", "1.3.6", "Vein Miner v1.3.6.zip", Hash), (f.VersionId, f.VersionNumber, f.FileName, f.Sha512));
        Assert.Equal("https://cdn.modrinth.com/data/P/versions/rel2/Vein%20Miner%20v1.3.6.zip", f.Url);
        var url = Uri.UnescapeDataString(api.Requests.Single().Url);
        Assert.Contains("""loaders=["datapack"]""", url, StringComparison.Ordinal);
        Assert.Contains("""game_versions=["1.21.4"]""", url, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LatestFallsBackToBetaAndHandlesNothing()
    {
        var beta = """[{"id":"b","version_number":"0.1","version_type":"beta","files":[{"hashes":{"sha512":"aa"},"url":"https://cdn.modrinth.com/a.zip","filename":"a.zip","primary":true}]}]""";
        Assert.Equal("b", (await Client(new ModrinthApi(_ => beta)).LatestAsync("p", "1.21"))!.VersionId);
        Assert.Null(await Client(new ModrinthApi(_ => "[]")).LatestAsync("p", "1.21"));
        Assert.Null(await Client(new ModrinthApi(_ => string.Empty, HttpStatusCode.NotFound)).LatestAsync("nope", "1.21"));
    }

    [Fact]
    public async Task MissingFieldsAreTolerated()
    {
        var hits = await Client(new ModrinthApi(_ => """{"hits":[{"slug":"a","unknown":{"x":1}},{}]}""")).SearchAsync("a", "1.21");
        Assert.Equal(("a", string.Empty, 0L), (hits[0].Slug, hits[0].Name, hits[0].Downloads));
        Assert.Equal(2, hits.Count);
        var f = (await Client(new ModrinthApi(_ => """[{"files":[{"hashes":{"sha512":"AB"},"url":"https://cdn.modrinth.com/a.zip"}]}]""")).LatestAsync("p", "1.21"))!;
        Assert.Equal(("ab", string.Empty, string.Empty), (f.Sha512, f.FileName, f.VersionId));
        await Assert.ThrowsAsync<BackendException>(() => Client(new ModrinthApi(_ => "{}")).SearchAsync("a", "1.21"));
    }

    [Fact]
    public async Task ApiFailuresBecomeBackendExceptions()
    {
        await Assert.ThrowsAsync<BackendException>(() => Client(new ModrinthApi(_ => string.Empty, HttpStatusCode.TooManyRequests)).SearchAsync("a", "1.21"));
        await Assert.ThrowsAsync<BackendException>(() => Client(new ModrinthApi(_ => "not json")).SearchAsync("a", "1.21"));
        await Assert.ThrowsAsync<BackendException>(() => Client(new ModrinthApi(_ => """[{"id":"x","version_number":"1","version_type":"release","files":[{"hashes":{},"url":"https://cdn.modrinth.com/a.zip","filename":"a.zip"}]}]""")).LatestAsync("p", "1.21"));
    }

    [Fact]
    public async Task AddonSearchFiltersLoaderAndClientOnlyMods()
    {
        var api = new ModrinthApi(_ => """{"hits":[]}""");
        var (admin, _) = Make(api, new PendingGameplay(null), props: Fabric);
        await admin.Modrinth.BrowseAddonsAsync("x", "w", null, "relevance", null, 0);
        var url = Uri.UnescapeDataString(api.Requests.Single().Url);
        Assert.Contains("""[["project_type:mod","project_type:plugin"],["categories:fabric"],["server_side:required","server_side:optional"],["versions:1.21.4"]]""", url, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AddonInstallPullsRequiredDependencyFirstAndRemembersBoth()
    {
        var pending = new PendingGameplay(null);
        var api = new ModrinthApi(u => u.Contains("/project/fapi/", StringComparison.Ordinal) ? Mod("f1", "0.9", "fabric-api-0.9.jar") : Mod("m1", "2.0", "cool.jar", """{"project_id":"fapi","dependency_type":"required"},{"project_id":"opt","dependency_type":"optional"}"""));
        var (admin, ssh) = Make(api, pending, props: Fabric);
        var reply = await admin.Modrinth.AddAddonAsync("w", "cool", null);
        var sent = ssh.Sent.Where(c => c.StartsWith("mp-modrinth", StringComparison.Ordinal)).ToList();
        Assert.Equal(["mp-modrinth w mods fabric-api-0.9.jar", "mp-modrinth w mods cool.jar"], sent.Select(c => string.Join(' ', c.Split(' ')[..4])));
        Assert.Equal("fapi|f1|0.9", pending.All["modrinth:w/fabric-api-0.9.jar"]);
        Assert.Equal("cool|m1|2.0", pending.All["modrinth:w/cool.jar"]);
        Assert.Contains("loaders=[\"fabric\"]", Uri.UnescapeDataString(api.Requests[0].Url), StringComparison.Ordinal);
        Assert.Contains("fapi", reply, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AddonInstallInstallsNothingWhenADependencyHasNoVersion()
    {
        var api = new ModrinthApi(u => u.Contains("/project/fapi/", StringComparison.Ordinal) ? "[]" : Mod("m1", "2.0", "cool.jar", """{"project_id":"fapi","dependency_type":"required"}"""));
        var (admin, ssh) = Make(api, new PendingGameplay(null), props: Fabric);
        var e = await Assert.ThrowsAsync<BackendException>(() => admin.Modrinth.AddAddonAsync("w", "cool", null));
        Assert.Contains("fapi", e.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ssh.Sent, c => c.StartsWith("mp-modrinth", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("jar fabric-api-0.9.jar 3 fa\n", "{}")]
    [InlineData("jar fabric-api-0.8.jar 3 old\n", """{"old":{"id":"f0","project_id":"fapi"}}""")]
    [InlineData("jar - 3 old\n", """{"old":{"id":"f0","project_id":"fapi"}}""")]
    public async Task AddonInstallKeepsADependencyThatIsThereInAnyVersion(string jars, string known)
    {
        var pending = new PendingGameplay(null);
        var (admin, ssh) = Make(ModWithFabricApi(known), pending, props: Fabric);
        ssh.Jars = jars;
        await admin.Modrinth.AddAddonAsync("w", "cool", null);
        Assert.StartsWith("mp-modrinth w mods cool.jar ", ssh.Sent.Single(c => c.StartsWith("mp-modrinth", StringComparison.Ordinal)), StringComparison.Ordinal);
        Assert.Equal(["modrinth:w/cool.jar"], pending.All.Keys.Where(k => k.StartsWith("modrinth:", StringComparison.Ordinal)));
        var e = await Assert.ThrowsAsync<BackendException>(() => admin.Modrinth.AddAddonAsync("w", "fapi", null));
        Assert.Contains("already", e.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AddonInstallStopsBeforeWritingWhenAnotherFileHasTheName()
    {
        var (admin, ssh) = Make(ModWithFabricApi(), new PendingGameplay(null), props: Fabric);
        ssh.Jars = "jar cool.jar 3 mine\n";
        var e = await Assert.ThrowsAsync<BackendException>(() => admin.Modrinth.AddAddonAsync("w", "cool", null));
        Assert.Contains("cool.jar exists", e.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ssh.Sent, c => c.StartsWith("mp-modrinth", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AddonInstallTakesBackItsOwnFilesWhenALaterOneFails()
    {
        var pending = new PendingGameplay(null);
        var (admin, ssh) = Make(ModWithFabricApi(), pending, props: Fabric);
        ssh.Fail = "mp-modrinth w mods cool.jar";
        var e = await Assert.ThrowsAsync<BackendException>(() => admin.Modrinth.AddAddonAsync("w", "cool", null));
        Assert.Contains("checksum mismatch", e.Message, StringComparison.Ordinal);
        Assert.Equal(["mp-remove w mods fabric-api-0.9.jar fa"], ssh.Sent.Where(c => c.StartsWith("mp-remove", StringComparison.Ordinal)));
        Assert.DoesNotContain(pending.All.Keys, k => k.StartsWith("modrinth:", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AddonPlanListsTheDependenciesFirstAndInstallsNothing()
    {
        var api = new ModrinthApi(u => u.Contains("/project/fapi/", StringComparison.Ordinal) ? Mod("f1", "0.9", "fapi.jar") : Mod("m1", "2.0", "cool.jar", """{"project_id":"fapi","dependency_type":"required"}"""));
        var (admin, ssh) = Make(api, new PendingGameplay(null), props: Fabric);
        var plan = await admin.Modrinth.AddonPlanAsync("w", "cool", null);
        Assert.Equal(2, plan.Length);
        Assert.StartsWith("fapi ", plan[0], StringComparison.Ordinal);
        Assert.DoesNotContain(ssh.Sent, c => c.StartsWith("mp-modrinth", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AddonPlanAndListShowNamesInsteadOfIds()
    {
        var api = new ModrinthApi(u => u.Contains("/projects?", StringComparison.Ordinal) ? """[{"id":"P1OZGk5p","slug":"viaversion","title":"ViaVersion"},{"id":"m1","slug":"cool","title":"Cool"}]"""
            : u.Contains("/project/P1OZGk5p/", StringComparison.Ordinal) ? Mod("f1", "5.13.2", "via.jar")
            : Mod("m1", "2.0", "cool.jar", """{"project_id":"P1OZGk5p","dependency_type":"required"}"""));
        var pending = new PendingGameplay(null);
        pending.Set("modrinth:w/Fabric API.jar", "P1OZGk5p|f1|5.13.2");
        var (admin, _) = Make(api, pending, props: Fabric);
        Assert.Equal("ViaVersion", (await admin.Modrinth.AddonsAsync("w", null)).Single(a => a.Name == "Fabric API.jar").ModrinthName);
        var plan = await admin.Modrinth.AddonPlanAsync("w", "cool", null);
        Assert.StartsWith("ViaVersion ", plan[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task AddonNamesAreRememberedAndAskedOnlyOnce()
    {
        var api = new ModrinthApi(_ => """[{"id":"P1OZGk5p","slug":"viaversion","title":"Via|Version"}]""");
        var pending = new PendingGameplay(null);
        pending.Set("modrinth:w/Fabric API.jar", "P1OZGk5p|f1|5.13.2");
        var (admin, _) = Make(api, pending, props: Fabric);
        await admin.Modrinth.AddonsAsync("w", null);
        var again = (await admin.Modrinth.AddonsAsync("w", null)).Single(a => a.Name == "Fabric API.jar");
        Assert.Equal(("Via|Version", "5.13.2"), (again.ModrinthName, again.ModrinthVersion));
        Assert.Single(api.Requests);
    }

    [Fact]
    public async Task HangingModrinthHoldsTheListUpOnceAndShortly()
    {
        using var api = new HangingApi();
        using var http = new HttpClient(api);
        var time = new FakeTimeProvider();
        var pending = new PendingGameplay(null);
        pending.Set("modrinth:w/Fabric API.jar", "P1OZGk5p|f1|5.13.2");
        var admin = new ServerAdmin(new ModrinthRunner { Props = Fabric }, new FakeBackend(), pending, new ModrinthClient(http, "1.2.3", "example/mcwod"), time);
        var first = await admin.Modrinth.AddonsAsync("w", null).WaitAsync(TimeSpan.FromSeconds(8));
        await admin.Modrinth.AddonsAsync("w", null);
        Assert.Null(first.Single(a => a.Name == "Fabric API.jar").ModrinthName);
        Assert.Equal(1, api.Asked);
        time.Advance(TimeSpan.FromMinutes(11));
        await admin.Modrinth.AddonsAsync("w", null);
        Assert.Equal(2, api.Asked);
    }

    [Fact]
    public async Task VanillaTakesNoAddons()
    {
        var (admin, _) = Make(new ModrinthApi(_ => "[]"), new PendingGameplay(null), props: "level-name=w\nenv.VERSION=1.21.4\nenv.TYPE=VANILLA\n");
        await Assert.ThrowsAsync<BackendException>(() => admin.Modrinth.AddAddonAsync("w", "cool", null));
    }

    [Fact]
    public async Task AddonListAndRemoveForgetTheOrigin()
    {
        var pending = new PendingGameplay(null);
        pending.Set("modrinth:w/Fabric API.jar", "fapi|f1|0.9");
        var (admin, ssh) = Make(new ModrinthApi(_ => "[]"), pending, props: Fabric);
        var list = await admin.Modrinth.AddonsAsync("w", null);
        Assert.Equal([("Fabric API.jar", "0.9"), ("mine.jar", null)], list.Select(a => (a.Name, a.ModrinthVersion)));
        await admin.Modrinth.RemoveAddonAsync("w", "Fabric API.jar", null);
        Assert.Contains("mp-remove w mods Fabric%20API.jar", ssh.Sent);
        Assert.DoesNotContain("modrinth:w/Fabric API.jar", pending.All.Keys);
    }

    [Fact]
    public async Task VersionSwitchNamesTheModsWithoutAFittingVersion()
    {
        var pending = new PendingGameplay(null);
        pending.Set("modrinth:w/Fabric API.jar", "fapi|f1|0.9");
        var api = new ModrinthApi(_ => "[]");
        var (admin, _) = Make(api, pending, props: Fabric);
        var broken = await admin.Modrinth.BreakingAsync("w", "1.21.5", null, null);
        Assert.Equal(["Fabric API.jar"], broken.Select(a => a.Name));
        Assert.Contains("game_versions=[\"1.21.5\"]", Uri.UnescapeDataString(api.Requests.Single().Url), StringComparison.Ordinal);
        var (ok, _) = Make(new ModrinthApi(_ => Mod("f2", "1.0", "x.jar")), pending, props: Fabric);
        Assert.Empty(await ok.Modrinth.BreakingAsync("w", "1.21.5", null, null));
    }

    [Fact]
    public async Task LatestWarnsOnLoaderSwitchAndAsksModrinthWithTheNewestRelease()
    {
        var pending = new PendingGameplay(null);
        pending.Set("modrinth:w/Fabric API.jar", "fapi|f1|0.9");
        var (admin, _) = Make(new ModrinthApi(_ => "[]"), pending, props: Fabric);
        Assert.NotEmpty(await admin.Modrinth.BreakingAsync("w", "LATEST", "PAPER", null));

        var api = new ModrinthApi(u => u.Contains("fabricmc", StringComparison.Ordinal) ? """[{"version":"1.21.5","stable":true},{"version":"1.21.4","stable":true}]""" : "[]");
        var ssh = new ModrinthRunner { Props = Fabric };
        var withList = new ServerAdmin(ssh, new FakeBackend(), pending, Client(api), versions: new GameVersions(new HttpClient(api)));
        Assert.Equal(["Fabric API.jar"], (await withList.Modrinth.BreakingAsync("w", "LATEST", null, null)).Select(a => a.Name));
        Assert.Contains("game_versions=[\"1.21.5\"]", Uri.UnescapeDataString(api.Requests.First(r => !r.Url.Contains("fabricmc", StringComparison.Ordinal)).Url), StringComparison.Ordinal);
    }

    [Fact]
    public async Task LatestWithoutAVersionListGivesNoWarningOnTheSameLoader()
    {
        var pending = new PendingGameplay(null);
        pending.Set("modrinth:w/Fabric API.jar", "fapi|f1|0.9");
        var (admin, _) = Make(new ModrinthApi(_ => "[]"), pending, props: Fabric);
        Assert.Empty(await admin.Modrinth.BreakingAsync("w", "LATEST", null, null));
    }

    [Theory]
    [InlineData("VANILLA")]
    [InlineData("PAPER")]
    [InlineData("FORGE")]
    public async Task TypeSwitchToAnotherLoaderListsEveryJar(string type)
    {
        var pending = new PendingGameplay(null);
        pending.Set("modrinth:w/Fabric API.jar", "fapi|f1|0.9");
        var (admin, _) = Make(new ModrinthApi(_ => Mod("f2", "1.0", "x.jar")), pending, props: Fabric);
        var broken = await admin.Modrinth.BreakingAsync("w", "1.21.4", type, null);
        Assert.Equal(["Fabric API.jar", "mine.jar"], broken.Select(a => a.Name));
    }

    [Fact]
    public async Task AddPicksVersionPassesHashAndRemembersOrigin()
    {
        var pending = new PendingGameplay(null);
        var (admin, ssh) = Make(new ModrinthApi(_ => Versions), pending, "pack Vein%20Miner%20v1.3.6.zip 1\n");
        var reply = await admin.Modrinth.AddAsync("w", "veinminer", "Paper 1.21.4");
        Assert.Contains("1.3.6", reply, StringComparison.Ordinal);
        Assert.Contains($"datapack-modrinth w Vein%20Miner%20v1.3.6.zip https://cdn.modrinth.com/data/P/versions/rel2/Vein%20Miner%20v1.3.6.zip {Hash}", ssh.Sent);
        Assert.Equal("veinminer|rel2|1.3.6", pending.All["modrinth:w/Vein Miner v1.3.6.zip"]);
        var p = (await admin.Datapacks.ListAsync("w", false)).Single(x => x.Name == "Vein Miner v1.3.6.zip");
        Assert.Equal(("veinminer", "1.3.6"), (p.ModrinthSlug, p.ModrinthVersion));
    }

    [Theory]
    [InlineData("../x")]
    [InlineData("a b")]
    [InlineData("a/b")]
    [InlineData("a")]
    [InlineData("")]
    public async Task BadSlugNeverReachesModrinthOrSsh(string slug)
    {
        var api = new ModrinthApi(_ => Versions);
        var (admin, ssh) = Make(api, new PendingGameplay(null));
        await Assert.ThrowsAsync<BackendException>(() => admin.Modrinth.AddAsync("w", slug, "1.21.4"));
        Assert.Empty(api.Requests);
        Assert.DoesNotContain(ssh.Sent, c => c.StartsWith("datapack-modrinth", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NoVersionForThisServerIsAnError()
    {
        var (admin, ssh) = Make(new ModrinthApi(_ => "[]"), new PendingGameplay(null));
        var e = await Assert.ThrowsAsync<BackendException>(() => admin.Modrinth.AddAsync("w", "veinminer", "1.21.4"));
        Assert.Contains("1.21.4", e.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(ssh.Sent, c => c.StartsWith("datapack-modrinth", StringComparison.Ordinal));
    }

    [Fact]
    public async Task WrapperHashFailureKeepsNothing()
    {
        var pending = new PendingGameplay(null);
        var (admin, ssh) = Make(new ModrinthApi(_ => Versions), pending);
        ssh.Fail = "datapack-modrinth";
        await Assert.ThrowsAsync<BackendException>(() => admin.Modrinth.AddAsync("w", "veinminer", "1.21.4"));
        Assert.Empty(pending.All);
    }

    [Fact]
    public async Task BrowseChecksQueryAndNeedsClient()
    {
        var (admin, _) = Make(new ModrinthApi(_ => """{"hits":[]}"""), new PendingGameplay(null));
        Assert.Empty(await admin.Modrinth.BrowseAsync(" vein ", "1.21.4", "relevance", null, 0));
        await Assert.ThrowsAsync<BackendException>(() => admin.Modrinth.BrowseAsync("a\nb", "1.21.4", "relevance", null, 0));
        await Assert.ThrowsAsync<BackendException>(() => new ServerAdmin(new ModrinthRunner(), new FakeBackend()).Modrinth.BrowseAsync("a", "1.21.4", "relevance", null, 0));
    }

    [Fact]
    public async Task BrowseSendsSortCategoryAndPageAndKeepsIconAndAuthor()
    {
        var api = new ModrinthApi(_ => """{"hits":[{"slug":"veinminer","title":"VeinMiner","downloads":5,"description":"d","author":"Notch","icon_url":"https://cdn.modrinth.com/data/P/icon.png"}]}""");
        var (admin, _) = Make(api, new PendingGameplay(null));
        var hits = await admin.Modrinth.BrowseAsync(string.Empty, "1.21.4", "newest", "magic", 40);
        Assert.Equal(("Notch", "https://cdn.modrinth.com/data/P/icon.png"), (hits.Single().Author, hits.Single().IconUrl));
        var url = Uri.UnescapeDataString(api.Requests.Single().Url);
        Assert.Contains("limit=20&offset=40&index=newest&query=&facets", url, StringComparison.Ordinal);
        Assert.Contains("""[["categories:datapack"],["versions:1.21.4"],["categories:magic"]]""", url, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("stars", null, 0)]
    [InlineData("newest", "Magic;x", 0)]
    [InlineData("newest", null, -1)]
    [InlineData("newest", null, 1001)]
    public async Task BrowseRefusesOddInputBeforeAskingModrinth(string sort, string? category, int offset)
    {
        var api = new ModrinthApi(_ => """{"hits":[]}""");
        var (admin, _) = Make(api, new PendingGameplay(null));
        await Assert.ThrowsAsync<BackendException>(() => admin.Modrinth.BrowseAsync(string.Empty, "1.21.4", sort, category, offset));
        Assert.Empty(api.Requests);
    }

    [Fact]
    public async Task UpdatesListShowsNewerVersionsOnly()
    {
        var pending = new PendingGameplay(null);
        pending.Set("modrinth:w/old.zip", "veinminer|rel1|1.3.5");
        pending.Set("modrinth:w/cur.zip", "veinminer|rel2|1.3.6");
        pending.Set("modrinth:w/gone.zip", "veinminer|rel1|1.3.5");
        pending.Set("modrinth:other/x.zip", "veinminer|rel1|1.3.5");
        var (admin, _) = Make(new ModrinthApi(_ => Versions), pending, "pack old.zip 1\npack cur.zip 1\n");
        var u = await admin.Modrinth.UpdatesAsync("w", "1.21.4");
        Assert.Equal([("cur.zip", "1.3.6", false), ("old.zip", "1.3.6", true)], u.OrderBy(x => x.Name).Select(x => (x.Name, x.Latest, x.Available)));
        Assert.Equal("1.3.5", u.Single(x => x.Name == "old.zip").Current);
    }

    [Fact]
    public async Task UpdateSwapsFileKeepsOffStateAndNeedsStoppedServer()
    {
        var pending = new PendingGameplay(null);
        pending.Set("modrinth:w/old.zip", "veinminer|rel1|1.3.5");
        pending.Set("datapack:w/old.zip", "disable");
        var (admin, ssh) = Make(new ModrinthApi(_ => Versions), pending, "pack old.zip 1\n");
        ssh.Status = "running";
        await Assert.ThrowsAsync<BackendException>(() => admin.Modrinth.UpdateAsync("w", "old.zip", "1.21.4"));
        Assert.DoesNotContain(ssh.Sent, c => c.StartsWith("datapack-", StringComparison.Ordinal));

        ssh.Status = "stopped";
        Assert.Contains("1.3.6", await admin.Modrinth.UpdateAsync("w", "old.zip", "1.21.4"), StringComparison.Ordinal);
        var cmds = ssh.Sent.Where(c => c.StartsWith("datapack-", StringComparison.Ordinal)).ToList();
        Assert.StartsWith("datapack-modrinth w Vein%20Miner%20v1.3.6.zip", cmds[0], StringComparison.Ordinal);
        Assert.Equal("datapack-remove w old.zip", cmds[1]);
        Assert.Equal("disable", pending.All["datapack:w/Vein Miner v1.3.6.zip"]);
        Assert.Equal("veinminer|rel2|1.3.6", pending.All["modrinth:w/Vein Miner v1.3.6.zip"]);
        Assert.DoesNotContain("modrinth:w/old.zip", pending.All.Keys);

        Assert.Contains("up to date", await admin.Modrinth.UpdateAsync("w", "Vein Miner v1.3.6.zip", "1.21.4"), StringComparison.Ordinal);
        await Assert.ThrowsAsync<BackendException>(() => admin.Modrinth.UpdateAsync("w", "stranger.zip", "1.21.4"));
    }

    [Fact]
    public async Task UpdateWithSameFileNameRemovesFirst()
    {
        var pending = new PendingGameplay(null);
        pending.Set("modrinth:w/Vein Miner v1.3.6.zip", "veinminer|rel1|1.3.5");
        var (admin, ssh) = Make(new ModrinthApi(_ => Versions), pending, "pack Vein%20Miner%20v1.3.6.zip 1\n");
        await admin.Modrinth.UpdateAsync("w", "Vein Miner v1.3.6.zip", "1.21.4");
        var cmds = ssh.Sent.Where(c => c.StartsWith("datapack-", StringComparison.Ordinal)).Select(c => c.Split(' ')[0]).ToList();
        Assert.Equal(["datapack-remove", "datapack-modrinth"], cmds);
        Assert.Equal("veinminer|rel2|1.3.6", pending.All["modrinth:w/Vein Miner v1.3.6.zip"]);
    }

    [Fact]
    public void WorldDeleteForgetsOrigins()
    {
        var pending = new PendingGameplay(null);
        pending.Set("modrinth:w/a.zip", "s|1|1");
        pending.Set("modrinth:other/a.zip", "s|1|1");
        pending.RemoveWorld("w");
        Assert.Equal(["modrinth:other/a.zip"], pending.All.Keys);
    }

    private static string Mod(string id, string number, string file, string deps = "") =>
        $$"""[{"id":"{{id}}","version_number":"{{number}}","version_type":"release","dependencies":[{{deps}}],"files":[{"hashes":{"sha512":"{{Hash}}"},"url":"https://cdn.modrinth.com/data/P/versions/{{id}}/{{file}}","filename":"{{file}}","primary":true}]}]""";

    private static ModrinthApi ModWithFabricApi(string known = "{}") => new(u => u.EndsWith("/version_files", StringComparison.Ordinal) ? known
        : u.Contains("/project/fapi/", StringComparison.Ordinal) ? Mod("f1", "0.9", "fabric-api-0.9.jar").Replace(Hash, "fa", StringComparison.Ordinal)
        : Mod("m1", "2.0", "cool.jar", """{"project_id":"fapi","dependency_type":"required"}"""));

    private static ModrinthClient Client(ModrinthApi api) => new(new HttpClient(api), "1.2.3+abc", "example/mcwod", "https://api.test/v2");

    private static (ServerAdmin Admin, ModrinthRunner Ssh) Make(ModrinthApi api, PendingGameplay pending, string packs = "", string props = "level-name=w\n")
    {
        var ssh = new ModrinthRunner { Packs = packs, Props = props };
        return (new ServerAdmin(ssh, new FakeBackend(), pending, Client(api)), ssh);
    }
}
