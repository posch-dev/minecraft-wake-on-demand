using System.Text.Json;
using McWod.Core;
using McWod.Minecraft.Server;
using Microsoft.Extensions.Logging;
using StbImageSharp;
using StbImageWriteSharp;

namespace McWod.Players;

/// <summary>
/// Provides player heads cut out of the skins at Mojang and cached as 8x8 PNG files. No Mojang asset is stored in the repository.
/// </summary>
/// <param name="http">The HTTP client with a short timeout; tests pass one with a fake handler.</param>
/// <param name="dir">The cache folder inside the data directory.</param>
/// <param name="time">The clock used for cache age and the retry pause.</param>
/// <param name="log">The logger that receives debug lines when a head cannot be loaded.</param>
public sealed partial class PlayerHeads(HttpClient http, string dir, TimeProvider time, ILogger log)
{
    /// <summary>
    /// The name of the cache folder in the data directory.
    /// </summary>
    public const string FolderName = "heads";

    /// <summary>
    /// The URL prefix of the profile lookup by UUID, which tells where the skin is.
    /// </summary>
    internal const string ProfileUrl = "https://sessionserver.mojang.com/session/minecraft/profile/";

    /// <summary>
    /// The URL prefix of the skin download by hash.
    /// </summary>
    internal const string SkinUrl = "https://textures.minecraft.net/texture/";

    private const int Size = 8;
    private const int SkinWidth = 64;
    private const int HatX = 40;
    private const byte Opaque = 255;

    private static readonly TimeSpan Fresh = TimeSpan.FromDays(1);
    private static readonly TimeSpan Pause = TimeSpan.FromMinutes(10);

    private readonly Dictionary<Guid, (DateTimeOffset Until, Task Load)> _loads = [];

    /// <summary>
    /// Determines whether a UUID belongs to a Mojang account.
    /// </summary>
    /// <remarks>
    /// Cracked servers generate their own UUIDs (version 3), and those have no skin.
    /// </remarks>
    /// <param name="uuid">The player UUID, with or without dashes.</param>
    /// <returns>
    /// True when the UUID belongs to a Mojang account and a head is worth requesting; otherwise, false.
    /// </returns>
    public static bool IsAccount(string? uuid) => Guid.TryParse(uuid, out var id) && id.Version == 4;

    /// <summary>
    /// Gets the cached head of a player, loading it first when none is cached.
    /// </summary>
    /// <remarks>
    /// An outdated head is served immediately and refreshed in the background.
    /// </remarks>
    /// <param name="uuid">The UUID of the player.</param>
    /// <param name="ct">A token that stops the wait but not the load itself.</param>
    /// <returns>
    /// The path of the PNG file, or null when there is no account, no network or no own skin.
    /// </returns>
    public async Task<string?> FileAsync(string? uuid, CancellationToken ct = default)
    {
        if (!IsAccount(uuid))
        {
            return null;
        }

        var id = Guid.Parse(uuid!);
        var file = Path.Combine(dir, $"{id:N}.png");
        var there = File.Exists(file);
        if (!there || time.GetUtcNow() - File.GetLastWriteTimeUtc(file) > Fresh)
        {
            var load = LoadOnceAsync(id, file);
            if (!there)
            {
                await load.WaitAsync(ct).ConfigureAwait(false);
            }
        }

        return File.Exists(file) ? file : null;
    }

    /// <summary>
    /// Cuts the face out of a skin and draws the hat layer on top of it.
    /// </summary>
    /// <param name="skin">The PNG bytes of a 64x64 skin or an old 64x32 one.</param>
    /// <returns>
    /// The bytes of the 8x8 PNG head.
    /// </returns>
    /// <exception cref="InvalidDataException">The image has neither the 64x64 nor the 64x32 size of a skin.</exception>
    internal static byte[] Cut(byte[] skin)
    {
        var img = ImageResult.FromMemory(skin, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
        if (img.Width != SkinWidth || img.Height is not (SkinWidth or SkinWidth / 2))
        {
            throw new InvalidDataException($"skin is {img.Width}x{img.Height}");
        }

        var (head, hat) = (Part(img, Size), Part(img, HatX));

        // old skins often have a solid block there, the game leaves that out too
        var wears = img.Height == SkinWidth || hat.Where((_, i) => i % 4 == 3).Any(a => a < Opaque);
        for (var i = 0; i < head.Length; i++)
        {
            var alpha = wears ? hat[i | 3] : 0;
            head[i] = i % 4 == 3 ? Opaque : (byte)(((hat[i] * alpha) + (head[i] * (Opaque - alpha))) / Opaque);
        }

        using var png = new MemoryStream();
        new ImageWriter().WritePng(head, Size, Size, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, png);
        return png.ToArray();
    }

    // 8x8 pixels at x,8
    private static byte[] Part(ImageResult img, int x) =>
        [.. Enumerable.Range(Size, Size).SelectMany(y => img.Data.AsSpan(((y * img.Width) + x) * 4, Size * 4).ToArray())];

    [LoggerMessage(Level = LogLevel.Debug, Message = "no head for {Player}: {Reason}")]
    private static partial void LogFailed(ILogger logger, Guid player, string reason);

    // one load per player and pause, whoever asks meanwhile gets the same one
    private Task LoadOnceAsync(Guid id, string file)
    {
        lock (_loads)
        {
            if (!_loads.TryGetValue(id, out var last) || last.Until <= time.GetUtcNow())
            {
                _loads[id] = last = (time.GetUtcNow() + Pause, LoadAsync(id, file));
            }

            return last.Load;
        }
    }

    private async Task LoadAsync(Guid id, string file)
    {
        try
        {
            using var profile = JsonDocument.Parse(await GetAsync($"{ProfileUrl}{id:N}").ConfigureAwait(false));
            var property = profile.RootElement.GetProperty("properties").EnumerateArray().First(p => p.GetProperty("name").GetString() == "textures");
            using var textures = JsonDocument.Parse(property.GetProperty("value").GetBytesFromBase64());
            var skin = textures.RootElement.GetProperty("textures").GetProperty("SKIN").GetProperty("url").GetString()!;

            // only the hash counts, the host stays ours
            var png = Cut(await GetAsync(SkinUrl + new Uri(skin).Segments[^1]).ConfigureAwait(false));
            Directory.CreateDirectory(dir);
            OwnerOnlyFile.Replace(file, png, shared: true);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException or FormatException or ArgumentException or IndexOutOfRangeException or InvalidDataException or IOException or UnauthorizedAccessException)
        {
            LogFailed(log, id, e.Message);
        }
    }

    private async Task<byte[]> GetAsync(string url)
    {
        using var res = await GameVersions.GetAsync(http, url, HttpCompletionOption.ResponseContentRead, CancellationToken.None).ConfigureAwait(false);
        return await res.EnsureSuccessStatusCode().Content.ReadAsByteArrayAsync().ConfigureAwait(false);
    }
}
