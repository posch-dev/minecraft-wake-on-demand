using System.Diagnostics.CodeAnalysis;
using McWod.Core;

namespace McWod.Worlds.Admin;

/// <summary>
/// Keeps whitelist, ops and bans of the whole server. They live on the server, and changes made while it sleeps go into its files before the next start.
/// </summary>
[SuppressMessage("Reliability", "CA1001", Justification = "SemaphoreSlim w/o wait handle, nothing to dispose")]
public sealed partial class PlayerListAdmin
{
    /// <summary>
    /// Gets the saved-state key of a whitelist switch that waits for the next start.
    /// </summary>
    internal const string SwitchKey = "switch:whitelist";

    /// <summary>
    /// Gets the key of the whitelist switch as the server had it when it was last read.
    /// </summary>
    internal const string KnownSwitchKey = "known:white-list";

    // "That player does not exist"
    private const string UnknownPlayer = "does not exist";

    private readonly AdminShell _shell;
    private readonly PlayerLists _lists;

    // what was read and what is saved have to fit, else our own change looks like one from the game
    private readonly SemaphoreSlim _one = new(1, 1);

    /// <summary>
    /// Initializes a new instance of the <see cref="PlayerListAdmin"/> class. It runs its calls through the given shared wrapper access.
    /// </summary>
    /// <param name="shell">The shared wrapper access.</param>
    internal PlayerListAdmin(AdminShell shell)
    {
        _shell = shell;
        _lists = new PlayerLists(shell.Pending);
    }

    /// <summary>
    /// Gets a value indicating whether something is not on the server yet that keeps players out or takes op away.
    /// </summary>
    public bool Unsafe => WaitingSwitch == "true" || PlayerLists.All.Any(l => _lists.Waiting(l).Any(c => c.Add == (l == "bans")));

    private bool Waits => WaitingSwitch is not null || PlayerLists.All.Any(l => _lists.Waiting(l).Length > 0);

    private string? WaitingSwitch => _shell.Pending.All.GetValueOrDefault(SwitchKey) is { } s ? (s == "on" ? "true" : "false") : null;

    /// <summary>
    /// Refreshes whitelist, ops and bans from the server files, then returns who is on each list, the changes still waiting and the ban reasons.
    /// </summary>
    /// <param name="online">True when the server is online; otherwise, false to use the last read copy.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the lists, the waiting changes and the ban reasons.
    /// </returns>
    /// <exception cref="BackendException">The lists are unreadable and were never read before.</exception>
    public Task<PlayerListsState> AllAsync(bool online, CancellationToken ct = default) => LockedAsync(
        async () =>
        {
            foreach (var list in PlayerLists.All)
            {
                await RefreshAsync(list, online, ct).ConfigureAwait(false);
            }

            return new PlayerListsState(
                PlayerLists.All.ToDictionary(l => l, _lists.Effective),
                PlayerLists.All.ToDictionary(l => l, Waiting),
                _lists.Reasons("bans"));
        },
        ct);

    /// <summary>
    /// Reads the whitelist switch and applies a waiting change while the server is not online.
    /// </summary>
    /// <param name="online">True when the server is online.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with true when the whitelist is on, false when it is off, or null when it was never readable.
    /// </returns>
    public async Task<bool?> WhitelistOnAsync(bool online, CancellationToken ct = default)
    {
        if (!online && (WaitingSwitch ?? _shell.Pending.All.GetValueOrDefault(KnownSwitchKey)) is { } saved)
        {
            return saved == "true";
        }

        try
        {
            var on = (await _shell.PropsAsync(ct).ConfigureAwait(false)).GetValueOrDefault("white-list") == "true";
            _shell.Pending.Set(KnownSwitchKey, on ? "true" : "false");
            return on;
        }
        catch (BackendException)
        {
            return _shell.Pending.All.TryGetValue(KnownSwitchKey, out var known) ? known == "true" : null;
        }
    }

    /// <summary>
    /// Changes a list over rcon when the server is online, and otherwise saves the change for the next start.
    /// </summary>
    /// <param name="list">The list to change: whitelist, ops or bans.</param>
    /// <param name="args">The change: on or off for the whitelist, add or remove with a name, and for bans add with a name and optionally the reason as one argument.</param>
    /// <param name="online">True when the server is online.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with a text that tells the user what happened.
    /// </returns>
    /// <exception cref="BackendException">The arguments are bad, rcon or the wrapper failed, or the server refused the name.</exception>
    public Task<string> ChangeAsync(string list, IReadOnlyList<string> args, bool online, CancellationToken ct = default)
    {
        if (list == "whitelist" && args is ["on" or "off"])
        {
            return SetSwitchAsync(args[0], online, ct);
        }

        CheckList(list);
        var reason = list == "bans" && args is ["add", _, var why] && PlayerName.IsValidReason(why) ? why : null;
        if (args.Count != (reason is null ? 2 : 3) || args[0] is not ("add" or "remove") || !PlayerName.IsValid(args[1]))
        {
            throw new BackendException("bad argument");
        }

        return LockedAsync(() => ChangeAsync(list, args[1], args[0] == "add", reason, online, ct), ct);
    }

    private static void CheckList(string list)
    {
        if (!PlayerLists.All.Contains(list))
        {
            throw new BackendException($"unknown list {list}");
        }
    }

    private string[] Waiting(string list) => [.. _lists.Waiting(list).Select(c => (c.Add ? "+" : "-") + c.Name)];

    private async Task<T> LockedAsync<T>(Func<Task<T>> work, CancellationToken ct)
    {
        await _one.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await work().ConfigureAwait(false);
        }
        finally
        {
            _one.Release();
        }
    }

    private async Task<string> ChangeAsync(string list, string name, bool on, string? reason, bool online, CancellationToken ct)
    {
        try
        {
            await RefreshAsync(list, online, ct).ConfigureAwait(false);
        }
        catch (BackendException)
        {
            // never read: online the next read finds it in the file, asleep it waits for the first one
            if (online)
            {
                return await PushAsync(list, name, on, reason, ct).ConfigureAwait(false);
            }

            _lists.Wait(list, name, on ? $"add {reason}".TrimEnd() : "remove");
            return Saved(name, $"{name} saved, applies at the next start");
        }

        var answer = online ? await PushAsync(list, name, on, reason, ct).ConfigureAwait(false) : $"{name} saved, applies at the next start";
        _lists.Set(list, name, on);
        if (reason is not null)
        {
            _lists.SetReason(list, name, reason, _shell.Time.GetUtcNow());
        }

        if (online)
        {
            _lists.SetKnown(list, name, on);
        }

        return Saved(name, answer);
    }

    private string Saved(string what, string answer) =>
        _shell.Pending.SaveError is { } error ? throw new BackendException($"{what} could not be saved: {error}") : answer;

    private async Task<string> PushAsync(string list, string name, bool add, string? reason, CancellationToken ct)
    {
        string[] args = [add ? "add" : "remove", name, .. add && reason is not null && PlayerName.IsValidReason(reason) ? new[] { reason } : []];
        var reply = await _shell.ChangeAsync(list, args, ct).ConfigureAwait(false);
        return reply.Contains(UnknownPlayer, StringComparison.Ordinal) ? throw new BackendException(reply.Trim()) : reply;
    }

    private async Task<string> SetSwitchAsync(string value, bool online, CancellationToken ct)
    {
        var on = value == "on" ? "true" : "false";
        if (online)
        {
            var reply = await _shell.ChangeAsync("whitelist", [value], ct).ConfigureAwait(false);
            SwitchDone(on);
            return reply;
        }

        _shell.Pending.Set(SwitchKey, _shell.Pending.All.GetValueOrDefault(KnownSwitchKey) == on ? null : value);
        return Saved("whitelist", "whitelist saved, applies at the next start");
    }

    private void SwitchDone(string on) => _shell.Pending.Set((SwitchKey, null), (KnownSwitchKey, on));

    // asleep the saved copy is enough, online it is the fallback
    private async Task RefreshAsync(string list, bool online, CancellationToken ct)
    {
        CheckList(list);
        if (!online && _lists.Ready(list))
        {
            return;
        }

        try
        {
            await SyncAsync(list, ct).ConfigureAwait(false);
        }
        catch (BackendException) when (_lists.Ready(list))
        {
        }
    }

    // straight from the json file, works while stopped
    private async Task SyncAsync(string list, CancellationToken ct)
    {
        var file = ListFile.Parse(await _shell.RunAsync(list, AdminShell.Short, ct).ConfigureAwait(false));
        if (!_lists.Fits(list, file))
        {
            // tells which world the change belongs to
            await _shell.PropsAsync(ct).ConfigureAwait(false);
        }

        _lists.Take(list, file);
    }
}
