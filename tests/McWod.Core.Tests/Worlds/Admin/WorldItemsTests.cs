using McWod.Core;
using McWod.Core.Tests.Remote.Ssh;
using McWod.Look.Items;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

public sealed class WorldItemsTests : IDisposable
{
    private readonly string _file = Path.GetTempFileName();
    private readonly FakeSshRunner _ssh = new();

    // fixed start, a random one could be the item a test picks
    public WorldItemsTests() => File.WriteAllText(_file, """{"item:Gronkh/":"apple","item:Notch/":"emerald","item:Dner/":"clock_00"}""");

    public void Dispose() => File.Delete(_file);

    [Fact]
    public async Task EveryWorldGetsItsOwnItemAndKeepsIt()
    {
        Worlds("Paluten", "Zombey");
        var first = await ItemsAsync(Admin());
        Worlds("Zombey", "Stegi", "Paluten");
        var later = await ItemsAsync(Admin());

        Assert.Equal((first["Paluten"], first["Zombey"]), (later["Paluten"], later["Zombey"]));
        Assert.Equal(3, later.Values.Distinct().Count());
        Assert.All(later.Values, i => Assert.Contains(ItemCatalog.All, c => c.Id == i));
    }

    [Fact]
    public async Task CheckRefusesATakenItemForAWorldThatDoesNotExistYet()
    {
        Worlds("Gronkh");
        var admin = Admin();
        await admin.ChooseItemAsync("Gronkh", "cake");

        Assert.Equal("Cake is taken by Gronkh", Assert.Throws<BackendException>(() => admin.Items.Check("Dner", "cake")).Message);
        Assert.Equal("cake", admin.Items.Check("Gronkh", "cake").Id);
    }

    [Fact]
    public async Task TakenItemsAreRefused()
    {
        Worlds("Gronkh", "Notch");
        var admin = Admin();
        await admin.ChooseItemAsync("Gronkh", "cake");
        await admin.ChooseItemAsync("Gronkh", "cake");

        Assert.Equal("Cake is taken by Gronkh", (await Assert.ThrowsAsync<BackendException>(() => admin.ChooseItemAsync("Notch", "cake"))).Message);
        await Assert.ThrowsAsync<BackendException>(() => admin.ChooseItemAsync("Notch", "dirt"));
        await Assert.ThrowsAsync<BackendException>(() => admin.ChooseItemAsync("Paluten", "bow"));
        Assert.Equal("cake", (await ItemsAsync(Admin()))["Gronkh"]);
    }

    [Fact]
    public async Task DeletedWorldFreesItsItem()
    {
        Worlds("Gronkh", "Notch");
        var admin = Admin();
        await admin.ChooseItemAsync("Gronkh", "cake");
        await admin.ChangeAsync("world-delete", ["Gronkh"]);
        Worlds("Notch");
        await admin.ChooseItemAsync("Notch", "cake");

        // gone without McWOD: free as well
        Worlds("Dner");
        await admin.ChooseItemAsync("Dner", "cake");
        Assert.Equal("cake", (await ItemsAsync(admin))["Dner"]);
    }

    [Fact]
    public async Task NoWorldsForAMomentCostNobodyTheItem()
    {
        Worlds("Gronkh");
        var admin = Admin();
        await admin.ChooseItemAsync("Gronkh", "cake");
        Worlds();
        await ItemsAsync(admin);
        Worlds("Gronkh");

        Assert.Equal("cake", (await ItemsAsync(admin))["Gronkh"]);
    }

    [Fact]
    public async Task OnlyUsableItemsAndNoneWhenAllAreTaken()
    {
        Worlds("Gronkh", "Notch", "Dner");
        var admin = Admin();
        admin.Items.Usable = () => ItemCatalog.All.Where(i => i.Id is "cake" or "bread");

        var items = await ItemsAsync(admin);

        Assert.Equal(["bread", "cake"], items.Values.OfType<string>().Order());
        Assert.Single(items.Values, i => i is null);
    }

    private static async Task<Dictionary<string, string?>> ItemsAsync(ServerAdmin admin) =>
        (await admin.WorldsAsync()).Worlds.ToDictionary(w => w.Name, w => w.Item);

    private void Worlds(params string[] names) => _ssh.Output = string.Concat(names.Select(n => $"world {n} 1 1\n"));

    private ServerAdmin Admin() => new(_ssh, new FakeBackend(), new PendingGameplay(_file));
}
