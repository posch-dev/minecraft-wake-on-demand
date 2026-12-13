namespace McWod.Web;

/// <summary>
/// Body of POST /api/console/format: lines with colour codes or chat JSON.
/// </summary>
internal sealed class ConsoleFormatRequest
{
    /// <summary>
    /// Gets or sets the raw console log lines to turn into styled pieces.
    /// </summary>
    public string[] Lines { get; set; } = [];
}
