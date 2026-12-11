using System.Text.RegularExpressions;
using McWod.Core;
using McWod.Worlds.Modrinth;

namespace McWod.Worlds.Admin;

/// <summary>
/// Translates names between modrinth and the wrapper: game versions, slugs, file names and loader folders.
/// </summary>
internal static partial class ModrinthNaming
{
    /// <summary>
    /// Returns the game version as modrinth names it, where 1.21.0 is called 1.21.
    /// </summary>
    /// <param name="v">The server version.</param>
    /// <returns>
    /// The game version text.
    /// </returns>
    internal static string GameVersion(Version v) => v.Build > 0 ? $"{v.Major}.{v.Minor}.{v.Build}" : $"{v.Major}.{v.Minor}";

    /// <summary>
    /// Returns the folder and the modrinth loaders that belong to a server type.
    /// </summary>
    /// <param name="type">The server type, which is PAPER, FABRIC, FORGE or NEOFORGE.</param>
    /// <returns>
    /// The folder name and the loaders, one of which the project must support.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the server type takes neither plugins nor mods.</exception>
    internal static (string Dir, string[] Loaders) AddonKind(string type) => type.ToUpperInvariant() switch
    {
        "PAPER" => ("plugins", ["paper", "spigot", "bukkit"]),
        "FABRIC" => ("mods", ["fabric"]),
        "FORGE" => ("mods", ["forge"]),
        "NEOFORGE" => ("mods", ["neoforge"]),
        _ => throw new BackendException("this server type takes no plugins or mods"),
    };

    /// <summary>
    /// Throws when a slug is one that modrinth or the wrapper would not take.
    /// </summary>
    /// <param name="slug">The Modrinth project slug to check.</param>
    /// <exception cref="BackendException">Thrown when the slug is bad.</exception>
    internal static void CheckSlug(string slug)
    {
        if (!Slug().IsMatch(slug))
        {
            throw new BackendException("bad modrinth slug");
        }
    }

    /// <summary>
    /// Returns the file name for a pack: the one modrinth gives if the wrapper takes it, else a cleaned one, else slug and version.
    /// </summary>
    /// <param name="f">The picked Modrinth file.</param>
    /// <returns>
    /// A valid pack file name that ends in .zip.
    /// </returns>
    /// <exception cref="BackendException">Thrown when no usable file name can be built.</exception>
    internal static string PackFileName(ModrinthFile f) => FileName(f, ".zip", "datapack");

    /// <summary>
    /// Returns the file name for a jar: the one modrinth gives if the wrapper takes it, else a cleaned one, else slug and version.
    /// </summary>
    /// <param name="f">The picked Modrinth file.</param>
    /// <returns>
    /// A valid jar file name that ends in .jar.
    /// </returns>
    /// <exception cref="BackendException">Thrown when no usable file name can be built.</exception>
    internal static string JarFileName(ModrinthFile f) => FileName(f, ".jar", "plugin or mod");

    /// <summary>
    /// Returns the title, or the slug, with the version, for showing to the user.
    /// </summary>
    /// <param name="f">The picked Modrinth file.</param>
    /// <returns>
    /// The label, such as Paluten 1.0.
    /// </returns>
    internal static string Label(ModrinthFile f) => $"{(f.Title.Length > 0 ? f.Title : f.Slug)} {f.VersionNumber}";

    private static string FileName(ModrinthFile f, string ext, string what)
    {
        foreach (var raw in new[] { f.FileName, $"{f.Slug}-{f.VersionNumber}{ext}" })
        {
            var n = Spaces().Replace(Unsafe().Replace(raw, "_"), " ").Trim().TrimStart('.', '-');
            if (n.EndsWith(ext, StringComparison.Ordinal) && n.Length <= 60 && DatapackAdmin.PackName().IsMatch(n))
            {
                return n;
            }
        }

        throw new BackendException($"no usable file name for that {what}");
    }

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]{1,63}$", RegexOptions.CultureInvariant)]
    private static partial Regex Slug();

    [GeneratedRegex(@"[^A-Za-z0-9._+()\[\],!' -]", RegexOptions.CultureInvariant)]
    private static partial Regex Unsafe();

    [GeneratedRegex(" {2,}", RegexOptions.CultureInvariant)]
    private static partial Regex Spaces();
}
