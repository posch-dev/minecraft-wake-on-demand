using System.Text.RegularExpressions;
using McWod.Core;

namespace McWod.Worlds.Admin;

/// <summary>
/// Writes world settings. Properties go through the wrapper, and gamerules go through rcon or are saved for the next start.
/// </summary>
internal sealed partial class GameplayWriter
{
    private readonly GameplayState _state;
    private readonly Func<bool> _transferReady;
    private readonly Action _transferTurnedOn;

    /// <summary>
    /// Initializes a new instance of the <see cref="GameplayWriter"/> class. It writes through the given state, the first callback tells whether a transfer host is set, and the second is called when transfer was turned on for the running world.
    /// </summary>
    /// <param name="state">The loaded state and its lock.</param>
    /// <param name="transferReady">A callback that tells whether a transfer host is set.</param>
    /// <param name="transferTurnedOn">A callback that is called when transfer was turned on for the running world.</param>
    internal GameplayWriter(GameplayState state, Func<bool> transferReady, Action transferTurnedOn)
    {
        _state = state;
        _transferReady = transferReady;
        _transferTurnedOn = transferTurnedOn;
    }

    /// <summary>
    /// Throws when a key cannot be changed after the world was made.
    /// </summary>
    /// <param name="key">The setting key, like pvp.</param>
    /// <exception cref="BackendException">Thrown when the key is unknown or hardcore.</exception>
    internal static void Changeable(string key)
    {
        if (!Gameplay.WorldKeys.Contains(key))
        {
            throw new BackendException($"unknown setting {key}");
        }

        if (key == Gameplay.Hardcore)
        {
            throw new BackendException("hardcore is picked when a world is made");
        }
    }

    /// <summary>
    /// Changes one setting. A resource pack link is saved together with its checksum, and dropping the link drops the checksum too.
    /// </summary>
    /// <param name="w">The loaded state of the world.</param>
    /// <param name="key">The setting key, like pvp.</param>
    /// <param name="value">The new value, like false, or null to go back to the default.</param>
    /// <param name="sum">SHA-1 of the pack, only for the pack link.</param>
    /// <param name="online">True when the server is online.</param>
    /// <param name="world">The directory name of the world the setting is for, or null for the selected world.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with a text for the user that tells what happened.
    /// </returns>
    /// <exception cref="BackendException">Thrown when the setting is not in this version, or rcon or the wrapper failed.</exception>
    internal async Task<string> ChangeWithSumAsync(WorldContext w, string key, string? value, string? sum, bool online, string? world, CancellationToken ct)
    {
        var answer = await ChangeAsync(w, key, value, online, world, ct).ConfigureAwait(false);
        if (key == Gameplay.ResourcePack)
        {
            await ChangeAsync(w, Gameplay.PackSha1, sum, online, world, ct).ConfigureAwait(false);
        }

        return answer;
    }

    /// <summary>
    /// Brings the gamerules of the running world in line: values changed in the game stay, and values changed here are set.
    /// </summary>
    /// <param name="w">The loaded state of the world.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task that completes when all gamerules fit.
    /// </returns>
    /// <exception cref="BackendException">Thrown when rcon failed.</exception>
    internal async Task SyncRulesAsync(WorldContext w, CancellationToken ct)
    {
        var values = _state.Values;
        foreach (var key in Gameplay.Keys.Where(k => Gameplay.SavedKey(k, w.Version) == k))
        {
            if (Gameplay.Resolve(key, w.Version) is not { IsRule: true } t)
            {
                continue;
            }

            var answer = Last().Match(await _state.Shell.Backend.RconAsync($"gamerule {t.Name}", ct).ConfigureAwait(false));
            var live = answer.Success && Gameplay.IsValid(key, answer.Groups[1].Value) ? answer.Groups[1].Value : null;
            var want = live is null ? null : values.TakeRule(w.Current, key, live);
            if (want is not null && want == live)
            {
                values.See(w.Current, key, want);
            }
            else if (want is not null || values.Waits(w.Current, key))
            {
                await PushRuleAsync(w, t, key, values.Effective(w.Current, key), ct).ConfigureAwait(false);
            }
        }
    }

    [GeneratedRegex(@"set to:? (\S+)\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex Last();

    // null value = back to the default
    private async Task<string> ChangeAsync(WorldContext w, string key, string? value, bool online, string? world, CancellationToken ct)
    {
        var saved = Gameplay.SavedKey(key, w.Version);
        if (Gameplay.Resolve(saved, w.Version) is not { } t)
        {
            throw new BackendException(w.Version is null ? AdminShell.VersionUnknown : $"{key} is not available in {w.Version}");
        }

        var target = world ?? w.Current;
        GameplayState.CheckWorld(w, target);
        if (value is not null && saved != key)
        {
            value = Gameplay.ToServer(key, value, w.Version!);
        }

        var next = value ?? Gameplay.Default(saved);
        if (saved == Gameplay.AcceptsTransfers && next == "true" && !_transferReady())
        {
            throw new BackendException(GameplayState.TransferNeedsHost);
        }

        var answer = await (t.IsRule ? WriteRuleAsync(w, t, key, saved, next, target == w.Current, online, ct) : WritePropertyAsync(t, next, target == w.Current, ct)).ConfigureAwait(false);
        _state.Values.SetOwn(target, saved, value);
        if (saved == Gameplay.AcceptsTransfers && next == "true" && online && target == w.Current)
        {
            _transferTurnedOn();
        }

        return _state.Shell.Pending.SaveError is { } error
            ? throw new BackendException($"{key} could not be saved: {error}")
            : answer ?? $"{key} saved for {WorldName.Shown(target)}, set when it runs";
    }

    // null = only saved, the played world does not change
    private async Task<string?> WritePropertyAsync(GameplayTarget t, string value, bool played, CancellationToken ct)
    {
        if (played)
        {
            return await _state.Shell.ChangeAsync("props-set", [t.Name, value], ct).ConfigureAwait(false);
        }

        AdminShell.Check("props-set", [t.Name, value]);
        await _state.Shell.RunAsync($"props-check {t.Name}={value}", AdminShell.Short, ct).ConfigureAwait(false);
        return null;
    }

    private async Task<string?> WriteRuleAsync(WorldContext w, GameplayTarget t, string key, string saved, string value, bool played, bool online, CancellationToken ct)
    {
        if (!played)
        {
            return null;
        }

        if (!online)
        {
            return $"{key} saved, set at the next start";
        }

        await PushRuleAsync(w, t, saved, value, ct).ConfigureAwait(false);
        return $"{key} set";
    }

    private async Task PushRuleAsync(WorldContext w, GameplayTarget t, string saved, string value, CancellationToken ct)
    {
        var reply = await _state.Shell.Backend.RconAsync($"gamerule {t.Name} {value}", ct).ConfigureAwait(false);

        // 26.3 says "already set to" when nothing changed
        if (!reply.Contains("now set to", StringComparison.Ordinal) && !reply.Contains("already set to", StringComparison.Ordinal))
        {
            throw new BackendException(reply.Trim());
        }

        _state.Values.See(w.Current, saved, value);
    }
}
