namespace McWod.Web;

/// <summary>
/// Represents the body of POST /api/rcon.
/// </summary>
internal sealed class RconRequest
{
    /// <summary>
    /// Gets or sets the console command, without the leading slash.
    /// </summary>
    public string Command { get; set; } = string.Empty;
}
