using McWod.Core;
using McWod.Worlds.Modrinth;

namespace McWod.Worlds.Admin;

/// <summary>
/// Puts plugins or mods into a world all or nothing, and takes them out again. Used by the modrinth admin when a project is added or removed.
/// </summary>
internal sealed class AddonInstaller
{
    private readonly ModrinthTarget _target;
    private readonly DatapackAdmin _datapacks;
    private readonly AddonPlanner _planner;

    /// <summary>
    /// Initializes a new instance of the <see cref="AddonInstaller"/> class. It needs the target for wrapper, version and type, the datapack admin that remembers where files came from, and the planner that picks the files.
    /// </summary>
    /// <param name="target">The shared access to the wrapper, the world version and the server type.</param>
    /// <param name="datapacks">The datapack admin that remembers where installed files came from.</param>
    /// <param name="planner">The planner that picks the files to install.</param>
    internal AddonInstaller(ModrinthTarget target, DatapackAdmin datapacks, AddonPlanner planner)
    {
        _target = target;
        _datapacks = datapacks;
        _planner = planner;
    }

    /// <summary>
    /// Installs a project together with the projects it requires, and removes everything that already came in when one step fails.
    /// </summary>
    /// <param name="world">The directory name of the world.</param>
    /// <param name="slug">The Modrinth slug of the project to install.</param>
    /// <param name="version">The server version name, or null to read it from the VERSION environment variable.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the text that tells the user what was installed.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the slug is bad, the project is already installed, no version fits this world, or the download or hash check failed.</exception>
    internal async Task<string> AddAsync(string world, string slug, string? version, CancellationToken ct)
    {
        var (dir, todo) = await _planner.PlanAsync(world, slug, version, ct).ConfigureAwait(false);
        var done = new Stack<ModrinthFile>();
        try
        {
            foreach (var f in todo)
            {
                var name = ModrinthNaming.JarFileName(f);
                await _target.Shell.ChangeAsync("mp-modrinth", [world, dir, DatapackAdmin.Wire(name), f.Url, f.Sha512], ct).ConfigureAwait(false);
                done.Push(f);
                _datapacks.Remember(world, name, f);
            }
        }
        catch (Exception e) when (done.Count > 0)
        {
            var left = await TakeBackAsync(world, dir, done).ConfigureAwait(false);
            if (left.Count > 0)
            {
                throw new BackendException($"{e.Message}; still in {dir}: {string.Join(", ", left)}", e);
            }

            throw;
        }

        return $"{string.Join(", ", todo.Select(ModrinthNaming.Label))} added to {dir}, active after the next start";
    }

    /// <summary>
    /// Deletes a plugin or mod jar from a world after a backup of the world has been made.
    /// </summary>
    /// <param name="world">The directory name of the world.</param>
    /// <param name="name">The file name of the jar to delete.</param>
    /// <param name="version">The server version name, or null to read it from the VERSION environment variable.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the answer of the wrapper.
    /// </returns>
    /// <exception cref="BackendException">Thrown when an argument is bad, the server is running, or the jar does not exist.</exception>
    internal async Task<string> RemoveAsync(string world, string name, string? version, CancellationToken ct)
    {
        AdminShell.CheckWorld(world);
        DatapackAdmin.CheckPack(name);
        var dir = ModrinthNaming.AddonKind((await _target.BuildAsync(world, version, ct).ConfigureAwait(false)).Type).Dir;
        var reply = await _target.Shell.ChangeAsync("mp-remove", [world, dir, DatapackAdmin.Wire(name)], ct).ConfigureAwait(false);
        _target.Shell.Pending.Set(DatapackAdmin.ModrinthKey(world, name), null);
        return reply;
    }

    // removes what a failed install put there, by hash, so never a file from before; returns what stayed
    private async Task<List<string>> TakeBackAsync(string world, string dir, IEnumerable<ModrinthFile> done)
    {
        var left = new List<string>();
        foreach (var f in done)
        {
            var name = ModrinthNaming.JarFileName(f);
            try
            {
                await _target.Shell.ChangeAsync("mp-remove", [world, dir, DatapackAdmin.Wire(name), f.Sha512], CancellationToken.None).ConfigureAwait(false);
                _target.Shell.Pending.Set(DatapackAdmin.ModrinthKey(world, name), null);
            }
            catch (BackendException)
            {
                left.Add(name);
            }
        }

        return left;
    }
}
