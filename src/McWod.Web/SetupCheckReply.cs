using McWod.App.Check;

namespace McWod.Web;

/// <summary>
/// Represents the last setup step: what gets saved and the check of it.
/// </summary>
internal sealed class SetupCheckReply
{
    /// <summary>
    /// Gets or sets what gets saved, with one line per topic.
    /// </summary>
    public IReadOnlyList<string> Summary { get; set; } = [];

    /// <summary>
    /// Gets or sets why the config cannot be saved. Null means it is fine.
    /// </summary>
    public string? Problem { get; set; }

    /// <summary>
    /// Gets or sets the check report. It is empty when the config has a problem.
    /// </summary>
    public IReadOnlyList<CheckLine> Lines { get; set; } = [];
}
