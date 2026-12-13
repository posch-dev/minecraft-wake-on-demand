namespace McWod.Web;

/// <summary>
/// Body of POST /api/console/export: the lines the browser holds.
/// </summary>
internal sealed class ConsoleExportRequest
{
    /// <summary>
    /// Gets or sets the console lines, oldest first.
    /// </summary>
    public string[] Lines { get; set; } = [];

    /// <summary>
    /// Gets or sets a value indicating whether the export gets a header with the setup, with private values hidden.
    /// </summary>
    public bool Settings { get; set; } = true;
}
