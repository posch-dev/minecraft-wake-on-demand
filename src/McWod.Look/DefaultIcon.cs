using System.IO.Compression;
using McWod.Core;
using McWod.Look.Items;
using McWod.Minecraft.Server;
using Microsoft.Extensions.Logging;

namespace McWod.Look;

/// <summary>
/// Provides Minecraft's own server list icon, taken once from the client jar (only its entry) and cached as a png.
/// </summary>
public sealed partial class DefaultIcon
{
    /// <summary>
    /// File name of the cached icon png in the data directory.
    /// </summary>
    public const string FileName = "default-icon.png";

    /// <summary>
    /// Path of the icon inside the Minecraft client jar.
    /// </summary>
    internal const string EntryName = "assets/minecraft/textures/misc/unknown_server.png";

    private readonly HttpClient _http;
    private readonly string _file;
    private readonly ILogger _log;
    private readonly BackgroundLoad _load;

    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultIcon"/> class, which fetches the icon lazily and caches it as a png.
    /// </summary>
    /// <param name="http">The HTTP client used to download the client jar, replaceable by a fake handler in tests; needs a timeout that fits the jar of about 40 MB.</param>
    /// <param name="file">The path of the cached PNG, created on the first successful fetch.</param>
    /// <param name="log">The logger for fetch results and failures.</param>
    /// <param name="retry">The pause after a failed attempt, 10 minutes by default.</param>
    public DefaultIcon(HttpClient http, string file, ILogger log, TimeSpan? retry = null)
    {
        (_http, _file, _log) = (http, file, log);
        _load = new BackgroundLoad("default icon", () => FetchAsync(), retry ?? TimeSpan.FromMinutes(10), log);
        _load.Loaded += () => Fetched?.Invoke();
    }

    /// <summary>
    /// Occurs after the icon was fetched and the cache file exists.
    /// </summary>
    public event Action? Fetched;

    /// <summary>
    /// Gets the cached png, or null until it is there; without it a download starts in the background (at most once per pause).
    /// </summary>
    /// <returns>
    /// The path of the cached PNG, or null until it exists.
    /// </returns>
    public string? CachedPath
    {
        get
        {
            if (File.Exists(_file))
            {
                return _file;
            }

            _load.Start();
            return null;
        }
    }

    /// <summary>
    /// Loads the newest release jar, checks its SHA-1 and keeps only the icon scaled to 64x64.
    /// </summary>
    /// <param name="ct">The token that aborts the download.</param>
    /// <returns>
    /// True when the icon was downloaded and cached; otherwise, false when the network is missing or the answer is unexpected, in which case nothing is cached.
    /// </returns>
    public async Task<bool> FetchAsync(CancellationToken ct = default)
    {
        try
        {
            using var release = await MojangRelease.LatestAsync(_http, ct).ConfigureAwait(false);
            var version = release.RootElement.GetProperty("id").GetString()!;
            var client = release.RootElement.GetProperty("downloads").GetProperty("client");

            // only the zip directory and this one file, not the whole jar
            await using var parts = new RangeStream(_http, client.GetProperty("url").GetString()!, client.GetProperty("size").GetInt64());
            await using var zip = await ZipArchive.CreateAsync(parts, ZipArchiveMode.Read, leaveOpen: true, entryNameEncoding: null, ct).ConfigureAwait(false);
            _ = zip.Entries;
            parts.Ahead = 4096;
            await using var entry = await (zip.GetEntry(EntryName) ?? throw new InvalidDataException(EntryName + " not in the jar")).OpenAsync(ct).ConfigureAwait(false);
            using var raw = new MemoryStream();
            await entry.CopyToAsync(raw, ct).ConfigureAwait(false);
            var icon = IconImage.TryLoad(raw.ToArray()) ?? throw new InvalidDataException("icon is not a png");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_file))!);
            OwnerOnlyFile.Replace(_file, icon.ToPng(), shared: true);
            LogLoaded(_log, version);
            return true;
        }
        catch (Exception e) when (!ct.IsCancellationRequested && MojangRelease.IsExpected(e))
        {
            LogFailed(_log, e.Message);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "default server icon taken from the {Version} client jar")]
    private static partial void LogLoaded(ILogger logger, string version);

    [LoggerMessage(Level = LogLevel.Warning, Message = "default server icon not loaded, no icon for now: {Reason}")]
    private static partial void LogFailed(ILogger logger, string reason);
}
