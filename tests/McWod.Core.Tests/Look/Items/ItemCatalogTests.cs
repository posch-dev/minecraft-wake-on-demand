using McWod.Look.Items;

namespace McWod.Core.Tests.Look.Items;

public class ItemCatalogTests
{
    [Fact]
    public void HasEveryItemOnceWithAReadableName()
    {
        Assert.Equal(140, ItemCatalog.All.Count);
        Assert.Equal(140, ItemCatalog.All.DistinctBy(i => i.Id).Count());
        Assert.Equal(140, ItemCatalog.All.DistinctBy(i => i.Label).Count());
        Assert.Contains(new WorldItem("netherite_spear", "Netherite spear", "Weapons", "Spear"), ItemCatalog.All);
        Assert.Contains(new WorldItem("crossbow_standby", "Crossbow", "More weapons and tools", null), ItemCatalog.All);
        Assert.Contains(new WorldItem("recovery_compass_00", "Recovery compass", "Travel and everyday", "Compasses"), ItemCatalog.All);
    }
}
