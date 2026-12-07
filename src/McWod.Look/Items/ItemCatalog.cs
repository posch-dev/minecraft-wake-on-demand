namespace McWod.Look.Items;

/// <summary>
/// Lists every item a world can have, picked by hand, with new music discs added at the end.
/// </summary>
public static class ItemCatalog
{
    private static readonly string[] Metals = ["copper", "iron", "golden", "diamond", "netherite"];
    private static readonly string[] ToolMaterials = ["wooden", "stone", .. Metals];
    private static readonly string[] ArmorMaterials = ["leather", "chainmail", .. Metals];

    /// <summary>
    /// Gets all items in the order of the picker.
    /// </summary>
    public static IReadOnlyList<WorldItem> All { get; } =
    [
        .. Variants("Weapons", ToolMaterials, "sword", "axe", "spear"),
        .. Variants("Tools", ToolMaterials, "pickaxe", "shovel"),
        .. Variants("Armor", ArmorMaterials, "helmet", "chestplate", "leggings", "boots"),
        .. Items("More weapons and tools", null, "bow", "crossbow_standby", "trident", "mace", "fishing_rod", "shears", "flint_and_steel", "spyglass"),
        .. Items("Treasures", null, "diamond", "netherite_ingot", "gold_ingot", "emerald", "lapis_lazuli", "redstone", "nether_star", "totem_of_undying", "nautilus_shell"),
        .. Items("Food", null, "apple", "golden_apple", "cake", "cookie", "melon_slice", "golden_carrot", "cooked_porkchop", "cooked_beef", "bread", "wheat"),
        .. Items("Nether, End and monsters", null, "ender_pearl", "ender_eye", "blaze_rod", "slime_ball", "bone", "end_crystal", "fire_charge", "wind_charge", "chorus_fruit"),
        .. Items("Travel and everyday", "Compasses", "compass_00", "recovery_compass_00"),
        .. Items("Travel and everyday", null, "clock_00", "map", "elytra", "saddle", "bamboo_raft", "name_tag"),
        .. Items("Travel and everyday", "Buckets", "bucket", "water_bucket", "lava_bucket"),
        .. Items("Decoration", null, "book", "enchanted_book", "item_frame", "bell", "campfire", "firework_rocket", "goat_horn"),
        .. Items(
            "Music discs",
            "Music discs",
            [.. new[] { "13", "cat", "blocks", "chirp", "far", "mall", "mellohi", "stal", "strad", "ward", "11", "wait", "otherside", "5", "pigstep", "relic", "creator", "creator_music_box", "precipice", "tears", "lava_chicken", "bounce", "flurry" }.Select(d => "music_disc_" + d)]),
    ];

    private static IEnumerable<WorldItem> Variants(string group, string[] materials, params string[] kinds) =>
        kinds.SelectMany(k => Items(group, Capital(k), [.. materials.Select(m => $"{m}_{k}")]));

    private static IEnumerable<WorldItem> Items(string group, string? family, params string[] ids) =>
        ids.Select(id => new WorldItem(id, Label(id), group, family));

    // crossbow_standby and compass_00 are frames of one item
    private static string Label(string id) =>
        Capital(id.Replace("_standby", string.Empty, StringComparison.Ordinal).Replace("_00", string.Empty, StringComparison.Ordinal).Replace('_', ' '));

    private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];
}
