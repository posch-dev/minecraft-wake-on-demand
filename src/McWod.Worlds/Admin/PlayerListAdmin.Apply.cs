using System.Text;
using McWod.Core;

namespace McWod.Worlds.Admin;

/// <summary>
/// Applies the lists on the server side: into the files before a start and on a world switch, and over rcon for what is left.
/// </summary>
public sealed partial class PlayerListAdmin
{
    /// <summary>
    /// Writes what waits into the files of the stopped server. Call it right before the start, because a failure has to stop the start.
    /// </summary>
    /// <param name="ct">The token that cancels the write.</param>
    /// <returns>
    /// A task that completes when everything is in the files; a name without a known uuid is left for <see cref="ApplyPendingAsync"/>.
    /// </returns>
    /// <exception cref="BackendException">The files could not be written, so the start must not go on.</exception>
    internal async Task BeforeStartAsync(CancellationToken ct)
    {
        if (!Waits)
        {
            return;
        }

        var everRead = PlayerLists.All.Any(_lists.Ready);
        try
        {
            if (WaitingSwitch is { } on)
            {
                await _shell.ChangeAsync("props-set", ["white-list", on], ct).ConfigureAwait(false);
                SwitchDone(on);
            }

            await LockedAsync(() => WriteFilesAsync(ct), ct).ConfigureAwait(false);
        }
        catch (BackendException e) when (!everRead && e.Message.Contains(AdminShell.NoDataDir, StringComparison.Ordinal))
        {
            // first start ever, no world to protect yet
        }
    }

    /// <summary>
    /// Applies after the start what the files did not have yet over rcon, and drops a name the server refused.
    /// </summary>
    /// <param name="ct">The token that cancels the apply.</param>
    /// <returns>
    /// A task that completes when the waiting entries are applied.
    /// </returns>
    /// <exception cref="BackendException">Rcon is not up yet, so the rest stays waiting.</exception>
    internal async Task ApplyPendingAsync(CancellationToken ct)
    {
        if (WaitingSwitch is { } on)
        {
            await SetSwitchAsync(on == "true" ? "on" : "off", true, ct).ConfigureAwait(false);
        }

        await LockedAsync(
            async () =>
            {
                foreach (var list in PlayerLists.All.Where(l => _lists.Waiting(l).Length > 0))
                {
                    await SyncAsync(list, ct).ConfigureAwait(false);
                    await PushWaitingAsync(list, ct).ConfigureAwait(false);
                }

                return true;
            },
            ct).ConfigureAwait(false);
    }

    // one line each: "whitelist [...]"
    private static byte[] Lines(Dictionary<string, ListEntry[]> files) =>
        Encoding.UTF8.GetBytes(string.Concat(files.Select(f => $"{f.Key} {ListFile.Write(f.Value)}\n")));

    private async Task<bool> WriteFilesAsync(CancellationToken ct)
    {
        foreach (var list in PlayerLists.All)
        {
            await SyncAsync(list, ct).ConfigureAwait(false);
        }

        if (PlayerLists.All.Any(l => _lists.Waiting(l).Length > 0))
        {
            var files = Files();
            var input = Lines(files);
            await _shell.PipeAsync($"lists-set {input.Length}", input, ct).ConfigureAwait(false);
            SetKnown(files);
        }

        return true;
    }

    private Dictionary<string, ListEntry[]> Files() => PlayerLists.All.ToDictionary(l => l, l => _lists.File(l, _shell.Time.GetUtcNow()));

    private void SetKnown(Dictionary<string, ListEntry[]> files)
    {
        foreach (var (list, entries) in files)
        {
            _lists.SetKnown(list, entries.Select(e => e.Name));
        }
    }

    private async Task PushWaitingAsync(string list, CancellationToken ct)
    {
        // odd names (no minecraft name) only fit into the file
        foreach (var (name, add) in _lists.Waiting(list).Where(c => PlayerName.IsValid(c.Name)))
        {
            try
            {
                await PushAsync(list, name, add, _lists.Reason(list, name), ct).ConfigureAwait(false);
                _lists.SetKnown(list, name, add);
            }
            catch (BackendException e) when (e.Message.Contains(UnknownPlayer, StringComparison.Ordinal))
            {
                _lists.Set(list, name, false);
            }
        }
    }
}
