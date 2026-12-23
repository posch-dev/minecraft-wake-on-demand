using System.Text;
using McWod.Core.Tests.Remote.Ssh;
using McWod.Remote.Ssh;
using McWod.Worlds.Admin;

namespace McWod.Core.Tests.Worlds.Admin;

/// <summary>a server with a properties file, player lists and gamerules per world, answers like the wrapper and the game.</summary>
internal sealed class WorldServerFake : FakeSshRunner
{
    private readonly Dictionary<string, Dictionary<string, string>> _rules = [];

    public WorldServerFake(params string[] worlds)
    {
        Worlds = [.. worlds];
        Props["level-name"] = worlds[0];
        Props["env.VERSION"] = "1.21.9";
        Rcon.OnRcon = () => Rule(Rcon.RconCommands[^1].Split(' '));
    }

    public List<string> Worlds { get; }

    public Dictionary<string, string> Props { get; } = [];

    public FakeBackend Rcon { get; } = new();

    /// <summary>Gets whitelist, ops and bans: the json files.</summary>
    public Dictionary<string, string> Files { get; } = new() { ["whitelist"] = "[]", ["ops"] = "[]", ["bans"] = "[]" };

    /// <summary>Gets or sets a value indicating whether wrapper says no to every change.</summary>
    public bool Refuse { get; set; }

    /// <summary>Gets or sets a value indicating whether old wrapper: proxy-protocol is an unknown command.</summary>
    public bool NoProxyVerb { get; set; }

    /// <summary>Gets changes that were sent, no reads.</summary>
    public IEnumerable<string> Changes => Sent.Where(c => c is not ("props-get" or "whitelist" or "ops" or "bans") && !c.StartsWith("proxy-protocol", StringComparison.Ordinal) && !c.StartsWith("props-check", StringComparison.Ordinal));

    /// <summary>Gets gamerules that were set, no queries.</summary>
    public IEnumerable<string> RulesSet => Rcon.RconCommands.Where(c => c.Split(' ').Length == 3);

    public ServerAdmin Admin(PendingGameplay? saved = null) => new(this, Rcon, saved);

    /// <summary>gamerules of a world, changed ones only.</summary>
    public Dictionary<string, string> Rules(string world) => _rules.TryGetValue(world, out var r) ? r : _rules[world] = [];

    /// <summary>names in a list file.</summary>
    public IEnumerable<string> Players(string list) => ListFile.Parse(Files[list]).Select(e => e.Name);

    /// <summary>like /op, /ban or /whitelist in the game.</summary>
    public void InGame(string list, bool add, string name, string? reason = null)
    {
        var rest = ListFile.Parse(Files[list]).Where(e => e.Name != name);
        Files[list] = ListFile.Write(add ? rest.Append(ListFile.Make(list, name, "id-" + name, reason, DateTimeOffset.UnixEpoch)) : rest);
    }

    public override SshResult Reply(string command)
    {
        var words = command.Split(' ');
        if (words[0] == "props-get")
        {
            return new(0, string.Join('\n', Props.Where(p => p.Value.Length > 0).Select(p => $"{p.Key}={p.Value}").Append("worlds=" + string.Join(' ', Worlds))) + "\n");
        }

        if (Files.TryGetValue(command, out var file))
        {
            return new(0, file);
        }

        if (Refuse)
        {
            return new(1, "mcwod: no");
        }

        switch (words[0])
        {
            case "props-set":
                Props[words[1]] = words.ElementAtOrDefault(2) ?? string.Empty;
                break;
            case "world-create" or "world-select":
                Worlds.Remove(words[1]);
                Worlds.Add(words[1]);
                Props["level-name"] = words[1];
                foreach (var pair in words.Skip(2).Where(w => w.Contains('=', StringComparison.Ordinal)).Select(w => w.Split('=', 2)))
                {
                    Props[pair[0] switch { "mc-version" => "env.VERSION", "mc-type" => "env.TYPE", var k => k }] = pair[1];
                }

                break;
            case "proxy-protocol" when NoProxyVerb:
                return new(2, "mcwod: unknown command");
            case "proxy-protocol":
                return new(0, "proxy-protocol " + words[1]);
            case "lists-set":
                TakeFiles(words[1]);
                break;
            case "whitelist" or "ops" or "bans" when words.Length > 2:
                InGame(words[0], words[1] == "add", words[2], words.Length > 3 ? string.Join(' ', words.Skip(3)) : null);
                break;
            case "world-rename":
                Worlds[Worlds.IndexOf(words[1])] = words[2];
                Props["level-name"] = Props["level-name"] == words[1] ? words[2] : Props["level-name"];
                break;
            case "world-delete":
                Worlds.Remove(words[1]);
                break;
        }

        return new(0, "ok");
    }

    private void TakeFiles(string size)
    {
        Assert.Equal(size, Piped.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
        foreach (var line in Encoding.UTF8.GetString(Piped).Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split(' ', 2);
            Files[parts[0]] = parts[1];
        }
    }

    private string Rule(string[] words)
    {
        var rules = Rules(Props["level-name"]);
        if (words.Length == 3)
        {
            rules[words[1]] = words[2];
            return $"Gamerule {words[1]} is now set to: {words[2]}";
        }

        var value = rules.GetValueOrDefault(words[1]) ?? words[1] switch { "playersSleepingPercentage" => "100", "fire_spread_radius_around_player" => "128", "keepInventory" or "keep_inventory" => "false", _ => "true" };
        return $"Gamerule {words[1]} is currently set to: {value}";
    }
}
