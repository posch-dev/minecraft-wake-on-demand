using System.Collections.Concurrent;
using McWod.Core.Config;
using McWod.Core.Look;

namespace McWod.Look;

/// <summary>
/// Provides the icons for the status reply, made once per file, badge and state.
/// </summary>
public sealed class StatusIcons
{
    // shortcut: entries of old settings stay, a handful of tiny strings; upgrade when icons change often
    private readonly ConcurrentDictionary<string, string?> cache = new();

    private readonly DefaultIcon? fallback;

    /// <summary>
    /// Initializes a new instance of the <see cref="StatusIcons"/> class, which caches the generated data URIs.
    /// </summary>
    /// <param name="fallback">Minecraft's default icon used for servers without their own, null = no default icon.</param>
    public StatusIcons(DefaultIcon? fallback = null) => this.fallback = fallback;

    /// <summary>
    /// Gets or sets a callback that returns the picture file of the world item, or null when it is not known or not loaded yet, in which case the default icon counts.
    /// </summary>
    public Func<string?> WorldFile { get; set; } = static () => null;

    /// <summary>
    /// Gets the data URI of the icon for a state.
    /// </summary>
    /// <param name="look">The icon files and badge settings.</param>
    /// <param name="state">The server state; asleep and waking use their own image when one is set, and the master icon gets the badge.</param>
    /// <returns>
    /// The data URI of the icon, or null when no icon is set and no default exists yet, or when the file is unreadable.
    /// </returns>
    public string? Get(LookConfig look, IconState state)
    {
        var own = state switch { IconState.Asleep => look.IconAsleep, IconState.Waking => look.IconWaking, _ => string.Empty };
        if (own.Length > 0 && Make(own, state, look, badge: false) is { } plain)
        {
            return plain;
        }

        // online needs one too, clients keep the last icon when none is sent
        var path = look.EffectiveIconSource() switch
        {
            "custom" when look.Icon.Length > 0 => look.Icon,
            "world" => WorldFile() ?? fallback?.CachedPath,
            _ => fallback?.CachedPath,
        };
        return path is null ? null : Make(path, state, look, badge: true);
    }

    private string? Make(string path, IconState state, LookConfig look, bool badge)
    {
        var key = $"{path}|{File.GetLastWriteTimeUtc(path).Ticks}|{(badge ? $"{look.Badge}|{look.BadgeOnlineDot}|{look.BadgeCorner}" : "plain")}|{state}";
        return cache.GetOrAdd(key, _ =>
        {
            var icon = IconImage.TryLoadFile(path);
            return (badge ? icon?.WithBadge(state, look) : icon)?.ToDataUri();
        });
    }
}
