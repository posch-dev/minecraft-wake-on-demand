using System.Globalization;
using System.Text.RegularExpressions;
using McWod.Core;
using McWod.Minecraft.MinecraftProtocol;
using McWod.Worlds.Modrinth;

namespace McWod.Worlds.Admin;

/// <summary>
/// Handles the datapacks of the worlds: listing, switching on and off, adding by link or upload and removing. It also remembers which packs came from modrinth.
/// </summary>
public sealed partial class DatapackAdmin
{
    private const string DatapackPrefix = "datapack:";
    private const string ModrinthPrefix = "modrinth:";

    private readonly AdminShell _shell;

    /// <summary>
    /// Initializes a new instance of the <see cref="DatapackAdmin"/> class. It runs its calls through the given shared wrapper access.
    /// </summary>
    /// <param name="shell">The shared access to the wrapper on the server PC.</param>
    internal DatapackAdmin(AdminShell shell) => _shell = shell;

    /// <summary>
    /// Returns a short fingerprint of the active world, the first 12 hex digits of the SHA-256 of its level.dat, or null when it cannot be read.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the fingerprint as hex digits, or null when there is no level.dat yet.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the wrapper failed.</exception>
    public async Task<string?> WorldHashAsync(CancellationToken ct = default)
    {
        var world = await _shell.CurrentWorldAsync(ct).ConfigureAwait(false);
        AdminShell.CheckWorld(world);
        var line = (await _shell.RunAsync("datapacks " + world, AdminShell.Short, ct).ConfigureAwait(false)).Split('\n').FirstOrDefault(l => l.StartsWith("level ", StringComparison.Ordinal));
        return line is null ? null : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Convert.FromBase64String(line[6..].Trim())))[..12].ToLowerInvariant();
    }

    /// <summary>
    /// Lists the datapacks of a world, the files in its datapacks folder plus built-in ones, each with its on or off state.
    /// </summary>
    /// <param name="world">The world directory name, or null to use the selected world.</param>
    /// <param name="online">True when the server is online, so that rcon tells the state (for the running world, level.dat fills what Paper cut off); otherwise, level.dat is used.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the file packs by name, followed by the built-in ones.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the world name is bad or the wrapper or rcon failed.</exception>
    public async Task<List<DatapackInfo>> ListAsync(string? world, bool online, CancellationToken ct = default)
    {
        var current = await _shell.CurrentWorldAsync(ct).ConfigureAwait(false);
        world ??= current;
        AdminShell.CheckWorld(world);
        var packs = new List<(string Name, long Size)>();
        (string[] Enabled, string[] Disabled)? level = null;
        foreach (var l in (await _shell.RunAsync("datapacks " + world, AdminShell.Short, ct).ConfigureAwait(false)).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = l.Split(' ');
            if (p[0] == "pack" && p.Length == 3 && long.TryParse(p[2], CultureInfo.InvariantCulture, out var kb))
            {
                packs.Add((p[1].Replace("%20", " ", StringComparison.Ordinal), kb * 1024));
            }
            else if (p[0] == "level" && p.Length == 2)
            {
                level = LevelDat.DataPacks(Convert.FromBase64String(p[1]));
            }
        }

        var (on, off) = level ?? ([], []);
        var live = online && world == current;
        var known = on.Concat(off).ToHashSet(StringComparer.Ordinal);
        var cut = false;
        if (live)
        {
            var enabled = await _shell.Backend.RconAsync("datapack list enabled", ct).ConfigureAwait(false);
            var available = await _shell.Backend.RconAsync("datapack list available", ct).ConfigureAwait(false);
            cut = IsCut(enabled) || IsCut(available);
            (on, off) = Complete((PackIds(enabled), IsCut(enabled)), (PackIds(available), IsCut(available)), on, off);
        }

        var saved = _shell.Pending.All;
        var list = new List<DatapackInfo>();
        foreach (var (name, size) in packs)
        {
            var id = "file/" + name;
            var info = new DatapackInfo { Name = name, SizeBytes = size, Enabled = on.Contains(id) ? true : off.Contains(id) ? false : null };

            // in no whole list and not in level.dat: Minecraft switches a new pack on at the start; a cut list may just hide it
            if (info.Enabled is null && !cut && !known.Contains(id))
            {
                info.Enabled = info.New = true;
            }

            if (Remembered(world, name) is { } from)
            {
                info.ModrinthSlug = from.Slug;
                info.ModrinthVersion = from.Number;
            }

            if (saved.TryGetValue(PendingKey(world, name), out var want) && !(live && info.Enabled is not null))
            {
                info.Enabled = want == "enable";
                info.Pending = true;
            }

            list.Add(info);
        }

        // vanilla, bundle and the like; a file/ id without a file is a deleted pack's leftover, and built-in packs that are off are feature flags we can not switch
        list.AddRange(on.Where(i => !i.StartsWith("file/", StringComparison.Ordinal)).Distinct(StringComparer.Ordinal).Select(i => new DatapackInfo { Name = i, Builtin = true, Enabled = true }));
        return list;
    }

    /// <summary>
    /// Switches a file pack on or off over rcon when the world runs, and otherwise saves the choice for the next start.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="name">The file name of the pack inside the datapacks folder, such as a.zip.</param>
    /// <param name="enable">True to switch the pack on; otherwise, false to switch it off.</param>
    /// <param name="online">True when the server is online.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with a message for the user that tells what happened.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the name is bad or rcon failed.</exception>
    public async Task<string> SetAsync(string world, string name, bool enable, bool online, CancellationToken ct = default)
    {
        AdminShell.CheckWorld(world);
        CheckPack(name);
        var word = enable ? "enable" : "disable";
        if (online && world == await _shell.CurrentWorldAsync(ct).ConfigureAwait(false) && await TryRconAsync(name, enable, ct).ConfigureAwait(false))
        {
            _shell.Pending.Set(PendingKey(world, name), null);
            return $"{name} {word}d";
        }

        // offline, other world, or the server doesn't know the file yet (added while running)
        _shell.Pending.Set(PendingKey(world, name), word);
        return $"{name} saved, {word}d at the next start";
    }

    /// <summary>
    /// Downloads a zip from a link into the datapacks folder of a world, on the server PC.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="name">The file name, which must end in .zip.</param>
    /// <param name="url">The http or https link of the zip file.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the answer of the wrapper.
    /// </returns>
    /// <exception cref="BackendException">Thrown when an argument is bad or the download was refused or failed.</exception>
    public Task<string> AddAsync(string world, string name, string url, CancellationToken ct = default)
    {
        AdminShell.CheckWorld(world);
        CheckPack(name);
        return _shell.ChangeAsync("datapack-add", [world, Wire(name), url], ct);
    }

    /// <summary>
    /// Sends a zip from this PC into the datapacks folder of a world over ssh stdin. The wrapper checks the file again.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="name">The file name, which must end in .zip.</param>
    /// <param name="zip">The zip file stream, which passed <see cref="DatapackUpload.Check"/>.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the answer of the wrapper.
    /// </returns>
    /// <exception cref="BackendException">Thrown when an argument is bad or the upload was refused or failed.</exception>
    public async Task<string> UploadAsync(string world, string name, Stream zip, CancellationToken ct = default)
    {
        AdminShell.CheckWorld(world);
        CheckPack(name);
        if (!name.EndsWith(".zip", StringComparison.Ordinal))
        {
            throw new BackendException("bad datapack name, needs .zip");
        }

        if (DatapackUpload.Check(zip) is { } problem)
        {
            throw new BackendException(problem);
        }

        zip.Position = 0;
        var r = await AdminShell.SshAsync(() => _shell.Ssh.PipeAsync($"datapack-upload {world} {Wire(name)} {zip.Length}", zip, AdminShell.Long, ct)).ConfigureAwait(false);
        return r.ExitCode == 0 ? r.Output : throw new BackendException(AdminShell.Clean(r.Output));
    }

    /// <summary>
    /// Deletes a pack from the datapacks folder of a world after a backup of the world. The server must be stopped.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="name">The file or folder name of the pack inside the datapacks folder.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the answer of the wrapper.
    /// </returns>
    /// <exception cref="BackendException">Thrown when an argument is bad, the server is running, or the pack does not exist.</exception>
    public async Task<string> RemoveAsync(string world, string name, CancellationToken ct = default)
    {
        AdminShell.CheckWorld(world);
        CheckPack(name);
        var reply = await _shell.ChangeAsync("datapack-remove", [world, Wire(name)], ct).ConfigureAwait(false);
        _shell.Pending.Set(PendingKey(world, name), null);
        _shell.Pending.Set(ModrinthKey(world, name), null);
        return reply;
    }

    /// <summary>
    /// Reads the pack ids out of a reply to the datapack list command, so that "[vanilla (built-in)], [file/a b.zip]" gives vanilla and file/a b.zip.
    /// </summary>
    /// <param name="reply">The rcon reply to the datapack list command.</param>
    /// <returns>
    /// The pack ids, or an empty array when there are none.
    /// </returns>
    internal static string[] PackIds(string reply)
    {
        var i = reply.IndexOf(':', StringComparison.Ordinal);
        if (i < 0)
        {
            return [];
        }

        // items are "[id]" or "[id (source)]", file ids can hold spaces, so cut at "], [" first; the last of a cut reply is half an id
        var items = reply[(i + 1)..].Trim().Split("], [");
        return [.. items.SkipLast(IsCut(reply) ? 1 : 0).Select(x => x.Trim('[', ']', ' ', '\r', '\n')).Where(x => x.Length > 0).Select(x => x.StartsWith("file/", StringComparison.Ordinal) ? FileSource().Replace(x, string.Empty) : x.Split(' ')[0])];
    }

    /// <summary>
    /// Turns a pack name into the form the wrapper takes. The wrapper splits on spaces, so a space is sent as %20, and names never contain a percent sign.
    /// </summary>
    /// <param name="name">The pack name.</param>
    /// <returns>
    /// The pack name in the form the wrapper takes.
    /// </returns>
    internal static string Wire(string name) => name.Replace(" ", "%20", StringComparison.Ordinal);

    /// <summary>
    /// Builds the saved-state key under which a pack's waiting on or off choice is kept.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="name">The pack name.</param>
    /// <returns>
    /// The key in gameplay.json.
    /// </returns>
    internal static string PendingKey(string world, string name) => $"{DatapackPrefix}{world}/{name}";

    /// <summary>
    /// Throws when a pack name is one the wrapper would refuse.
    /// </summary>
    /// <param name="name">The pack name.</param>
    /// <exception cref="BackendException">Thrown when the pack name is one the wrapper would refuse.</exception>
    internal static void CheckPack(string name)
    {
        if (!PackName().IsMatch(name))
        {
            throw new BackendException("bad datapack name");
        }
    }

    /// <summary>
    /// Matches the pack names the wrapper accepts.
    /// </summary>
    /// <returns>
    /// The generated regular expression.
    /// </returns>
    [GeneratedRegex(@"^(?=.{1,64}\z)[A-Za-z0-9_(\[!+',][A-Za-z0-9._+()\[\],!'-]*( [A-Za-z0-9._+()\[\],!'-]+)*\z", RegexOptions.CultureInvariant)]
    internal static partial Regex PackName();

    /// <summary>
    /// Builds the saved-state key under which it is remembered where a pack came from.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="name">The pack name.</param>
    /// <returns>
    /// The key in gameplay.json.
    /// </returns>
    internal static string ModrinthKey(string world, string name) => $"{ModrinthPrefix}{world}/{name}";

    /// <summary>
    /// Applies the saved on or off choices of the running world after the server came online. Choices for other worlds keep waiting.
    /// </summary>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task that completes when the saved choices are applied.
    /// </returns>
    /// <exception cref="BackendException">Thrown when rcon is not up yet.</exception>
    internal async Task ApplyPendingAsync(CancellationToken ct)
    {
        var saved = _shell.Pending.All.Where(kv => kv.Key.StartsWith(DatapackPrefix, StringComparison.Ordinal)).ToList();
        if (saved.Count == 0)
        {
            return;
        }

        var current = await _shell.CurrentWorldAsync(ct).ConfigureAwait(false);
        foreach (var (key, value) in saved)
        {
            var path = key[DatapackPrefix.Length..];
            if (path.StartsWith(current + "/", StringComparison.Ordinal))
            {
                // an unknown pack (deleted meanwhile) is dropped too, false changes nothing
                await TryRconAsync(path[(current.Length + 1)..], value == "enable", ct).ConfigureAwait(false);
                _shell.Pending.Set(key, null);
            }
        }
    }

    /// <summary>
    /// Remembers the project slug and version of a pack that came from modrinth, so that updates can be found later.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="name">The pack name.</param>
    /// <param name="f">The Modrinth file that was picked.</param>
    internal void Remember(string world, string name, ModrinthFile f) => _shell.Pending.Set(ModrinthKey(world, name), $"{f.Slug}|{f.VersionId}|{f.VersionNumber}{(f.Title.Length > 0 ? "|" + f.Title : string.Empty)}");

    /// <summary>
    /// Adds the display title to the remembered origin of a pack. Nothing happens when the pack is gone or has become another project.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="name">The pack name.</param>
    /// <param name="slug">The project slug that the title belongs to.</param>
    /// <param name="title">The project name on Modrinth.</param>
    internal void RememberTitle(string world, string name, string slug, string title)
    {
        if (Remembered(world, name) is { } from && from.Slug == slug)
        {
            _shell.Pending.Set(ModrinthKey(world, name), $"{from.Slug}|{from.VersionId}|{from.Number}|{title}");
        }
    }

    /// <summary>
    /// Reads where a pack came from: the modrinth project, the version id and number and the title once it is known.
    /// </summary>
    /// <param name="world">The world directory name.</param>
    /// <param name="name">The pack name.</param>
    /// <returns>
    /// The slug, version id, version number and display name (null when not looked up yet), or null when the pack is not from Modrinth.
    /// </returns>
    internal (string Slug, string VersionId, string Number, string? Title)? Remembered(string world, string name) =>
        _shell.Pending.All.GetValueOrDefault(ModrinthKey(world, name))?.Split('|', 4) is [var s, var id, var n, .. var title] ? (s, id, n, title.FirstOrDefault()) : null;

    // Paper ends a long reply with "...", a whole one ends with "]"
    private static bool IsCut(string reply) => reply.TrimEnd().EndsWith("...", StringComparison.Ordinal);

    // a pack missing in a cut list: the other list tells if it is whole, level.dat only knows which packs there are
    // shortcut: both lists cut = state of the last world save, a switch since then shows late; needs a source in the game that is not cut
    private static (string[] On, string[] Off) Complete((string[] Ids, bool Cut) on, (string[] Ids, bool Cut) off, string[] savedOn, string[] savedOff)
    {
        var missing = savedOn.Concat(savedOff).Except(on.Ids).Except(off.Ids).ToList();
        return (on.Cut, off.Cut) switch
        {
            (true, true) => ([.. on.Ids, .. missing.Intersect(savedOn)], [.. off.Ids, .. missing.Intersect(savedOff)]),
            (true, false) => ([.. on.Ids, .. missing], off.Ids),
            (false, true) => (on.Ids, [.. off.Ids, .. missing]),
            _ => (on.Ids, off.Ids),
        };
    }

    // server appends " (world)" to file packs
    [GeneratedRegex(@" \([^()]*\)$", RegexOptions.CultureInvariant)]
    private static partial Regex FileSource();

    // true = done (or already so), false = the server doesn't know that pack
    private async Task<bool> TryRconAsync(string name, bool enable, CancellationToken ct)
    {
        var reply = await _shell.Backend.RconAsync($"datapack {(enable ? "enable" : "disable")} \"file/{name}\"", ct).ConfigureAwait(false);

        // real texts: "Enabling data pack x", "Pack 'x' is already enabled!", "Pack 'x' is not enabled!" (disable of an off pack)
        if (reply.Contains(enable ? "Enabling data pack" : "Disabling data pack", StringComparison.Ordinal) || reply.Contains("already", StringComparison.Ordinal)
            || (!enable && reply.Contains("is not enabled", StringComparison.Ordinal)))
        {
            return true;
        }

        return reply.Contains("nknown", StringComparison.Ordinal)
            ? false
            : throw new BackendException(reply.Trim().Length > 0 ? reply.Trim() : "datapack command got no answer");
    }
}
