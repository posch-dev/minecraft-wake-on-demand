using McWod.Core;
using McWod.Core.Config;

namespace McWod.App.Uninstall;

/// <summary>
/// Stores in a file next to config.yml how far the server PC part is and where its backups are, so it survives restarts.
/// </summary>
public sealed class UninstallMark
{
    private const string FileName = ".uninstall";
    private const string BegunWord = "begun ";
    private const string DoneWord = "done ";

    private readonly string _path;
    private readonly string _server;

    /// <summary>
    /// Initializes a new instance of the <see cref="UninstallMark"/> class. It reads the file, and a mark of another server PC does not count.
    /// </summary>
    /// <param name="dataDir">The folder that holds config.yml.</param>
    /// <param name="cfg">The configuration of the server PC the mark has to be about.</param>
    public UninstallMark(string dataDir, ServerConfig cfg)
    {
        var server = $"{cfg.Ssh.User}@{cfg.Ip}";
        _path = Path.Combine(dataDir, FileName);
        _server = server;
        var lines = File.Exists(_path) ? File.ReadAllLines(_path) : [];
        ServerDone = lines.Length > 0 && lines[0] == DoneWord + server;
        Begun = ServerDone || (lines.Length > 0 && lines[0] == BegunWord + server);
        foreach (var l in Begun ? lines.Skip(1) : [])
        {
            if (l.Split(' ', 2) is [var world, var file])
            {
                Backups[world] = file;
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether the server PC was told to uninstall. How it ended may be unknown.
    /// </summary>
    public bool Begun { get; private set; }

    /// <summary>
    /// Gets a value indicating whether the server PC said it is done. Only its own word sets this, never an SSH error.
    /// </summary>
    public bool ServerDone { get; private set; }

    /// <summary>
    /// Gets the map from world to the backup that stays on the server PC.
    /// </summary>
    public Dictionary<string, string> Backups { get; } = new(StringComparer.Ordinal);

    /// <summary>
    /// Deletes the mark, because a new setup makes the server PC part needed again.
    /// </summary>
    /// <param name="configPath">The path of config.yml.</param>
    public static void Forget(string configPath) =>
        File.Delete(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(configPath))!, FileName));

    /// <summary>
    /// Marks the uninstall as begun, before the server PC is told.
    /// </summary>
    public void Begin()
    {
        Begun = true;
        Save();
    }

    /// <summary>
    /// Marks the server PC as clean.
    /// </summary>
    public void Finish()
    {
        ServerDone = true;
        Save();
    }

    /// <summary>
    /// Drops the mark because the server PC refused before it deleted anything.
    /// </summary>
    public void Drop()
    {
        Begun = false;
        Backups.Clear();
        File.Delete(_path);
    }

    /// <summary>
    /// Writes state and backups to the file.
    /// </summary>
    public void Save() =>
        OwnerOnlyFile.Replace(_path, string.Join('\n', [(ServerDone ? DoneWord : BegunWord) + _server, .. Backups.Select(b => $"{b.Key} {b.Value}")]) + "\n", durable: true);
}
