using McWod.Core;
using McWod.Look.Items;

namespace McWod.Worlds.Admin;

/// <summary>
/// Keeps the item that each world has as its symbol, with no item twice. It is stored in gameplay.json.
/// </summary>
/// <remarks>
/// The items are saved in gameplay.json as item:world/ = item id.
/// </remarks>
public sealed class WorldItems
{
    private const string Prefix = "item:";

    private readonly Lock _lock = new();
    private readonly PendingGameplay _store;

    /// <summary>
    /// Initializes a new instance of the <see cref="WorldItems"/> class. It keeps the items in the given saved state.
    /// </summary>
    /// <param name="store">The saved state in gameplay.json.</param>
    internal WorldItems(PendingGameplay store) => _store = store;

    /// <summary>
    /// Gets or sets the function that lists the items a world can have, see <see cref="ItemTextures.Usable"/>.
    /// </summary>
    public Func<IEnumerable<WorldItem>> Usable { get; set; } = () => ItemCatalog.All;

    /// <summary>
    /// Checks that a world may have an item, and saves nothing.
    /// </summary>
    /// <param name="world">The directory name of the world, which need not exist yet.</param>
    /// <param name="item">The id of the item.</param>
    /// <returns>
    /// The item that the world may have.
    /// </returns>
    /// <exception cref="BackendException">Thrown when there is no such item or another world has it.</exception>
    public WorldItem Check(string world, string item)
    {
        lock (_lock)
        {
            if (Usable().FirstOrDefault(i => i.Id == item) is not { } wanted)
            {
                throw new BackendException($"no item called {item}");
            }

            return Saved().FirstOrDefault(s => s.Value == item && s.Key != world).Key is { } other ? throw new BackendException($"{wanted.Label} is taken by {WorldName.Shown(other)}") : wanted;
        }
    }

    /// <summary>
    /// Returns the item of a world as saved, reading only the local file.
    /// </summary>
    /// <param name="world">The directory name of the world.</param>
    /// <returns>
    /// The item id, or null when the world has none.
    /// </returns>
    public string? ItemOf(string world)
    {
        lock (_lock)
        {
            return Saved().GetValueOrDefault(world);
        }
    }

    /// <summary>
    /// Fills in the item of every world. A world without one gets a random free one that it keeps, and none when all are taken.
    /// </summary>
    /// <param name="worlds">Every world that exists, so that the items of other worlds become free again.</param>
    internal void Assign(IReadOnlyList<WorldInfo> worlds)
    {
        // no data dir for a moment must not cost every world its item
        if (worlds.Count == 0)
        {
            return;
        }

        lock (_lock)
        {
            var saved = Saved();
            var free = Usable().Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
            foreach (var w in worlds)
            {
                w.Item = saved.GetValueOrDefault(w.Name) is { } own && free.Remove(own) ? own : null;
            }

            foreach (var w in worlds.Where(w => w.Item is null && free.Count > 0))
            {
                w.Item = free.ElementAt(Random.Shared.Next(free.Count));
                free.Remove(w.Item);
            }

            _store.Set([.. saved.Keys.Except(worlds.Select(w => w.Name)).Select(n => (Key(n), (string?)null)), .. worlds.Where(w => w.Item is not null).Select(w => (Key(w.Name), w.Item))]);
        }
    }

    /// <summary>
    /// Gives a world another item and returns its id.
    /// </summary>
    /// <param name="world">The directory name of the world, which must exist.</param>
    /// <param name="item">The id of the item.</param>
    /// <returns>
    /// The answer line that tells the new item of the world.
    /// </returns>
    /// <exception cref="BackendException">Thrown when there is no such item, another world has it, or the choice could not be saved.</exception>
    internal string Choose(string world, string item)
    {
        lock (_lock)
        {
            var wanted = Check(world, item);
            _store.Set(Key(world), item);
            return _store.SaveError is { } error ? throw new BackendException($"{wanted.Label} could not be saved: {error}") : $"{WorldName.Shown(world)} has {wanted.Label} now";
        }
    }

    private static string Key(string world) => $"{Prefix}{world}/";

    private Dictionary<string, string> Saved() =>
        _store.All.Where(kv => kv.Key.StartsWith(Prefix, StringComparison.Ordinal)).ToDictionary(kv => kv.Key[Prefix.Length..^1], kv => kv.Value, StringComparer.Ordinal);
}
