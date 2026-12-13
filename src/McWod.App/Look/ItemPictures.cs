using McWod.Look.Items;
using Microsoft.Extensions.Logging;

namespace McWod.App.Look;

/// <summary>
/// Serves item pictures from Mojang to the web by delegating to the picture cache.
/// </summary>
/// <param name="inner">The picture cache behind it.</param>
public sealed class ItemPictures(ItemTextures inner)
{
    /// <summary>
    /// Gets the id of the picture used as the logo.
    /// </summary>
    public const string Logo = ItemTextures.Logo;

    /// <summary>
    /// Initializes a new instance of the <see cref="ItemPictures"/> class. It creates a picture cache in the data folder.
    /// </summary>
    /// <param name="http">The HTTP client for Mojang.</param>
    /// <param name="dataDir">The data folder.</param>
    /// <param name="log">The logger.</param>
    public ItemPictures(HttpClient http, string dataDir, ILogger log)
        : this(new ItemTextures(http, dataDir, log))
    {
    }

    /// <summary>
    /// Occurs when new pictures have arrived.
    /// </summary>
    public event Action? Fetched
    {
        add => inner.Fetched += value;
        remove => inner.Fetched -= value;
    }

    /// <summary>
    /// Returns the items a world can use.
    /// </summary>
    /// <param name="dataDir">The data folder.</param>
    /// <returns>
    /// The items, empty until the list is loaded.
    /// </returns>
    public static IEnumerable<WorldItem> Usable(string dataDir) => ItemTextures.Usable(dataDir);

    /// <summary>
    /// Picks up picture files that arrived since the last look.
    /// </summary>
    public void LoadMissing() => inner.LoadMissing();

    /// <summary>
    /// Returns the path of the picture of an item, or null when it is not there.
    /// </summary>
    /// <param name="id">The item id.</param>
    /// <returns>
    /// The file path, or null when the picture is not cached.
    /// </returns>
    public string? Find(string id) => inner.Find(id);
}
