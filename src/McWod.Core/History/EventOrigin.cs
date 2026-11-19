namespace McWod.Core.History;

/// <summary>
/// Who asked for what is being done: cli (control socket), web, else auto (proxy, schedule, timers).
/// </summary>
public static class EventOrigin
{
    /// <summary>
    /// Sources in the order the filter shows them, "all" first.
    /// </summary>
    public static readonly string[] Sources = ["all", "cli", "web", "auto"];

    private static readonly AsyncLocal<string?> Current = new();

    /// <summary>
    /// Gets source of the running flow, auto when nobody asked.
    /// </summary>
    public static string Name => Current.Value ?? "auto";

    /// <summary>
    /// Old files and entries say tui for what is cli now.
    /// </summary>
    /// <param name="source">The source as it is stored.</param>
    /// <returns>
    /// The source under its current name.
    /// </returns>
    public static string Normalize(string source) => source == "tui" ? "cli" : source;

    /// <summary>
    /// Marks the current async flow until disposed, background work it starts inherits it.
    /// </summary>
    /// <param name="source">The source, either cli or web.</param>
    /// <returns>
    /// A disposable that restores the previous origin when disposed.
    /// </returns>
    public static IDisposable Enter(string source)
    {
        var before = Current.Value;
        Current.Value = source;
        return new Restore(before);
    }

    private sealed class Restore(string? before) : IDisposable
    {
        public void Dispose() => Current.Value = before;
    }
}
