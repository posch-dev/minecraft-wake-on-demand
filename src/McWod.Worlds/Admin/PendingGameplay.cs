using System.Text.Json;
using McWod.Core;

namespace McWod.Worlds.Admin;

/// <summary>
/// Saves the settings per world (see <see cref="WorldValues"/>) and the pack states in gameplay.json. Whitelist, ops and bans are kept by <see cref="PlayerLists"/> and world symbols by <see cref="WorldItems"/>.
/// </summary>
/// <remarks>
/// Keys: datapack:world/name and modrinth:world/name, whose value is slug|version id|version number and then |display name once known, tell where a pack came from. switch:whitelist waits for the next start.
/// </remarks>
public sealed class PendingGameplay
{
    // keys of one world start with one of these, then the world and a slash
    private static readonly string[] PerWorld = ["own:", "seen:", "rule:", "datapack:", "modrinth:", "item:", "look:", "known:"];

    private readonly string? _path;
    private readonly Lock _lock = new();
    private readonly Dictionary<string, string> _values;

    /// <summary>
    /// Initializes a new instance of the <see cref="PendingGameplay"/> class. It loads the file at the given path. A broken file counts as empty and is kept as .broken, and a null path keeps everything in memory only.
    /// </summary>
    /// <param name="path">The path of the gameplay file, or null to keep everything in memory only.</param>
    public PendingGameplay(string? path)
    {
        _path = path;
        try
        {
            _values = path is not null && File.Exists(path)
                ? JsonSerializer.Deserialize(File.ReadAllText(path), PendingJsonContext.Default.DictionaryStringString) ?? []
                : [];
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            _values = [];
            KeepBroken(path!);
        }
    }

    /// <summary>
    /// Gets why the last write failed, or null when everything is on disk.
    /// </summary>
    public string? SaveError { get; private set; }

    /// <summary>
    /// Gets a snapshot of every saved key with its value, so that callers can read while others write.
    /// </summary>
    public IReadOnlyDictionary<string, string> All
    {
        get
        {
            lock (_lock)
            {
                return new Dictionary<string, string>(_values);
            }
        }
    }

    /// <summary>
    /// Remembers a value, and drops the key when the value is null.
    /// </summary>
    /// <param name="key">The gameplay key.</param>
    /// <param name="value">The value to remember, or null to drop the key.</param>
    public void Set(string key, string? value) => Set((key, value));

    /// <summary>
    /// Remembers several values in one write, and drops a key when its value is null.
    /// </summary>
    /// <param name="entries">The keys with their values, where a null value drops the key.</param>
    public void Set(params ReadOnlySpan<(string Key, string? Value)> entries)
    {
        lock (_lock)
        {
            var changed = false;
            foreach (var (key, value) in entries)
            {
                if (_values.GetValueOrDefault(key) == value)
                {
                    continue;
                }

                changed = true;
                if (value is null)
                {
                    _values.Remove(key);
                }
                else
                {
                    _values[key] = value;
                }
            }

            if (changed)
            {
                Save();
            }
        }
    }

    /// <summary>
    /// Moves everything saved for a world to its new name.
    /// </summary>
    /// <param name="world">The name of the world until now.</param>
    /// <param name="name">The new name, whatever was saved under it is dropped.</param>
    public void RenameWorld(string world, string name)
    {
        lock (_lock)
        {
            foreach (var p in PerWorld)
            {
                var (from, to) = ($"{p}{world}/", $"{p}{name}/");
                foreach (var stale in _values.Keys.Where(k => k.StartsWith(to, StringComparison.Ordinal)).ToList())
                {
                    _values.Remove(stale);
                }

                foreach (var key in _values.Keys.Where(k => k.StartsWith(from, StringComparison.Ordinal)).ToList())
                {
                    _values.Remove(key, out var value);
                    _values[to + key[from.Length..]] = value!;
                }
            }

            Save();
        }
    }

    /// <summary>
    /// Drops everything saved for a world: its own settings, pack states, pack origins and symbol.
    /// </summary>
    /// <param name="world">The name of the world.</param>
    public void RemoveWorld(string world)
    {
        lock (_lock)
        {
            if (_values.Keys.Where(k => PerWorld.Any(p => k.StartsWith($"{p}{world}/", StringComparison.Ordinal))).ToList() is { Count: > 0 } gone)
            {
                gone.ForEach(k => _values.Remove(k));
                Save();
            }
        }
    }

    // the next save would replace it
    private static void KeepBroken(string path)
    {
        try
        {
            File.Move(path, path + ".broken", true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void Save()
    {
        if (_path is null)
        {
            return;
        }

        try
        {
            OwnerOnlyFile.Replace(_path, JsonSerializer.Serialize(_values, PendingJsonContext.Default.DictionaryStringString));
            SaveError = null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // shortcut: stays in memory then, lost on restart; who needs to know asks SaveError
            SaveError = e.Message;
        }
    }
}
