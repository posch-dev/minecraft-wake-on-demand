using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using McWod.Core;
using McWod.Minecraft.Server;
using Microsoft.Extensions.Logging;

namespace McWod.Look.Items;

/// <summary>
/// Provides the pictures of the world items and the Minecraft logo, taken from Mojang at runtime and cached in the data directory (never in the repo).
/// </summary>
public sealed partial class ItemTextures
{
    /// <summary>
    /// Item id that stands for the Minecraft logo, used as the symbol of the master world.
    /// </summary>
    public const string Logo = "master";

    /// <summary>
    /// Folder of the item textures inside the Minecraft client jar.
    /// </summary>
    internal const string JarFolder = "assets/minecraft/textures/item/";

    /// <summary>
    /// Key of the logo in the Mojang asset index.
    /// </summary>
    internal const string LogoAsset = "icons/icon_128x128.png";

    /// <summary>
    /// Base URL from which asset index files are downloaded by their hash.
    /// </summary>
    internal const string AssetUrl = "https://resources.download.minecraft.net/";

    private const string FolderName = "world-items";
    private const string LeatherPrefix = "leather_";

    // items a finished load asked for; a McWOD with more items loads again
    private const string DoneName = "loaded.txt";

    private static readonly string Wanted = string.Join('\n', ItemCatalog.All.Select(i => i.Id));

    private readonly HttpClient _http;
    private readonly string _dataDir;
    private readonly ILogger _log;
    private readonly BackgroundLoad _load;

    /// <summary>
    /// Initializes a new instance of the <see cref="ItemTextures"/> class; nothing is loaded until <see cref="LoadMissing"/> or <see cref="FetchAsync"/> runs.
    /// </summary>
    /// <param name="http">The HTTP client for the Mojang endpoints, replaceable by a fake handler in tests.</param>
    /// <param name="dataDir">The data directory, whose subfolder holds the cache.</param>
    /// <param name="log">The logger for load results and failures.</param>
    /// <param name="retry">The pause after a failed attempt, 10 minutes by default.</param>
    public ItemTextures(HttpClient http, string dataDir, ILogger log, TimeSpan? retry = null)
    {
        (_http, _dataDir, _log) = (http, dataDir, log);
        _load = new BackgroundLoad("item textures", () => FetchAsync(), retry ?? TimeSpan.FromMinutes(10), log);
        _load.Loaded += () => Fetched?.Invoke();
    }

    /// <summary>
    /// Occurs after a load finished and the cache is complete.
    /// </summary>
    public event Action? Fetched;

    /// <summary>
    /// Gets the items a world can have: all of them, or after the load only those this Minecraft version has.
    /// </summary>
    /// <param name="dataDir">The data directory that holds the cache.</param>
    /// <returns>
    /// The items in the order of the picker.
    /// </returns>
    public static IEnumerable<WorldItem> Usable(string dataDir) =>
        IsLoaded(dataDir) ? ItemCatalog.All.Where(i => File.Exists(FileOf(dataDir, i.Id))) : ItemCatalog.All;

    /// <summary>
    /// Finds the cached picture like <see cref="Find"/>, but without an instance.
    /// </summary>
    /// <param name="dataDir">The data directory that holds the cache.</param>
    /// <param name="id">The item id or the logo id.</param>
    /// <returns>
    /// The cached file path, or null when the file is missing or the item is unknown.
    /// </returns>
    public static string? Cached(string dataDir, string id) =>
        (id == Logo || ItemCatalog.All.Any(i => i.Id == id)) && FileOf(dataDir, id) is var file && File.Exists(file) ? file : null;

    /// <summary>
    /// Gets a value indicating whether the cache holds everything this McWOD asks for.
    /// </summary>
    /// <param name="dataDir">The data directory that holds the cache.</param>
    /// <returns>
    /// True when the cache holds everything this McWOD asks for; otherwise, false.
    /// </returns>
    public static bool IsLoaded(string dataDir)
    {
        try
        {
            return File.Exists(DoneFile(dataDir)) && File.ReadAllText(DoneFile(dataDir)) == Wanted;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>
    /// Finds the cached picture.
    /// </summary>
    /// <param name="id">The item id or the logo id.</param>
    /// <returns>
    /// The cached file path, or null when the file is missing or the item is unknown.
    /// </returns>
    public string? Find(string id) => Cached(_dataDir, id);

    /// <summary>
    /// Starts the download in the background if the cache is not complete (at most once per pause).
    /// </summary>
    public void LoadMissing()
    {
        if (!IsLoaded(_dataDir))
        {
            _load.Start();
        }
    }

    /// <summary>
    /// Loads all pictures of the newest release, reading from the jar only its directory and these files.
    /// </summary>
    /// <param name="ct">The token that aborts the download.</param>
    /// <returns>
    /// True when the textures were loaded; otherwise, false when the network is missing or the answer is unexpected, which is logged while the cache stays unchanged.
    /// </returns>
    public async Task<bool> FetchAsync(CancellationToken ct = default)
    {
        try
        {
            using var release = await MojangRelease.LatestAsync(_http, ct).ConfigureAwait(false);
            var version = release.RootElement.GetProperty("id").GetString()!;
            Directory.CreateDirectory(Path.Combine(_dataDir, FolderName));
            if (await LogoAsync(release.RootElement, ct).ConfigureAwait(false) is { } logo)
            {
                Save(FileOf(_dataDir, Logo), logo);
            }

            var client = release.RootElement.GetProperty("downloads").GetProperty("client");
            var count = await ItemsAsync(client.GetProperty("url").GetString()!, client.GetProperty("size").GetInt64(), ct).ConfigureAwait(false);
            Save(DoneFile(_dataDir), System.Text.Encoding.UTF8.GetBytes(Wanted));
            LogLoaded(_log, count, version);
            return true;
        }
        catch (Exception e) when (!ct.IsCancellationRequested && MojangRelease.IsExpected(e))
        {
            LogFailed(_log, e.Message);
            return false;
        }
    }

    private static string FileOf(string dataDir, string id) => Path.Combine(dataDir, FolderName, id + ".png");

    private static string DoneFile(string dataDir) => Path.Combine(dataDir, FolderName, DoneName);

    // pictures, other users may read them
    private static void Save(string file, byte[] data) => OwnerOnlyFile.Replace(file, data, shared: true);

    private static async Task<byte[]?> ReadAsync(ZipArchive jar, string id, CancellationToken ct)
    {
        if (jar.GetEntry($"{JarFolder}{id}.png") is not { } entry)
        {
            return null;
        }

        await using var from = await entry.OpenAsync(ct).ConfigureAwait(false);
        using var png = new MemoryStream();
        await from.CopyToAsync(png, ct).ConfigureAwait(false);
        return png.ToArray();
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "{Count} world symbols taken from Minecraft {Version}")]
    private static partial void LogLoaded(ILogger logger, int count, string version);

    [LoggerMessage(Level = LogLevel.Warning, Message = "World symbols not loaded, worlds show their initials for now: {Reason}")]
    private static partial void LogFailed(ILogger logger, string reason);

    // an item this version does not have is left out
    private async Task<int> ItemsAsync(string url, long size, CancellationToken ct)
    {
        await using var parts = new RangeStream(_http, url, size);
        await using var jar = await ZipArchive.CreateAsync(parts, ZipArchiveMode.Read, leaveOpen: true, entryNameEncoding: null, ct).ConfigureAwait(false);

        // Entries reads the directory in big parts, then it is one tiny file after the other
        _ = jar.Entries;
        parts.Ahead = 4096;
        var count = 0;
        foreach (var id in ItemCatalog.All.Select(i => i.Id))
        {
            var png = await ReadAsync(jar, id, ct).ConfigureAwait(false);
            if (png is not null && id.StartsWith(LeatherPrefix, StringComparison.Ordinal))
            {
                png = await ReadAsync(jar, id + "_overlay", ct).ConfigureAwait(false) is { } overlay ? LeatherTexture.Draw(png, overlay) : null;
            }

            if (png is not null)
            {
                Save(FileOf(_dataDir, id), png);
                count++;
            }
        }

        return count > 0 ? count : throw new InvalidDataException("no items in the jar");
    }

    // not in the jar, only in the asset index
    private async Task<byte[]?> LogoAsync(JsonElement release, CancellationToken ct)
    {
        using var index = await MojangRelease.GetJsonAsync(_http, release.GetProperty("assetIndex").GetProperty("url").GetString()!, ct).ConfigureAwait(false);
        if (!index.RootElement.GetProperty("objects").TryGetProperty(LogoAsset, out var asset))
        {
            return null;
        }

        var hash = asset.GetProperty("hash").GetString()!;
        using var res = await MojangRelease.GetAsync(_http, $"{AssetUrl}{hash[..2]}/{hash}", ct).ConfigureAwait(false);
        var png = await res.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
        return Convert.ToHexString(CryptographicOperations.HashData(HashAlgorithmName.SHA1, png)).Equals(hash, StringComparison.OrdinalIgnoreCase) ? png : throw new InvalidDataException("logo sha1 does not match");
    }
}
