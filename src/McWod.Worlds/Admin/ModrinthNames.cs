using McWod.Core;

namespace McWod.Worlds.Admin;

/// <summary>
/// Looks up project titles on modrinth. Titles are nice to have, so a slow answer is skipped and not asked for again for a while.
/// </summary>
internal sealed class ModrinthNames
{
    private static readonly TimeSpan NameWait = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan NameRetry = TimeSpan.FromMinutes(10);
    private readonly ModrinthTarget _target;
    private DateTimeOffset _namesAgain;

    /// <summary>
    /// Initializes a new instance of the <see cref="ModrinthNames"/> class. It asks modrinth through the client of the given target.
    /// </summary>
    /// <param name="target">The target that gives the client and the clock.</param>
    internal ModrinthNames(ModrinthTarget target) => _target = target;

    /// <summary>
    /// Gets a value indicating whether the last ask for titles failed, so that lists do not ask again yet.
    /// </summary>
    internal bool Resting => _target.Shell.Time.GetUtcNow() < _namesAgain;

    /// <summary>
    /// Looks up the display titles of modrinth projects by slug or project id, and returns an empty result when modrinth did not answer quickly.
    /// </summary>
    /// <param name="ids">The slugs or project ids.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the title by id, which is empty when modrinth did not answer quickly.
    /// </returns>
    internal async Task<Dictionary<string, string>> NamesAsync(IEnumerable<string> ids, CancellationToken ct)
    {
        var all = ids.ToList();
        using var quick = CancellationTokenSource.CreateLinkedTokenSource(ct);
        quick.CancelAfter(NameWait);
        try
        {
            var names = all.Count == 0 ? [] : await _target.Client().NamesAsync(all, quick.Token).ConfigureAwait(false);
            _namesAgain = default;
            return names;
        }
        catch (Exception e) when (e is BackendException || (e is OperationCanceledException && !ct.IsCancellationRequested))
        {
            _namesAgain = _target.Shell.Time.GetUtcNow() + NameRetry;
            return [];
        }
    }
}
