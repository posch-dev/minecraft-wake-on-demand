using System.Text.Json;

namespace McWod.Host.Update;

/// <summary>
/// What the root helper wrote to .update-result after its last swap.
/// </summary>
/// <param name="Version">The version the helper tried to install.</param>
/// <param name="From">The version that was installed before.</param>
/// <param name="Result">The outcome, which is updated, refused, rolled_back or rollback_failed; in the last case the new version may still be there.</param>
/// <param name="Reason">The reason why the update did not succeed, which may be empty.</param>
public sealed record UpdateResult(string Version, string From, string Result, string Reason)
{
    /// <summary>
    /// Name of the file in the data folder that stores the result of the last update.
    /// </summary>
    public const string FileName = ".update-result";

    /// <summary>
    /// Gets a value indicating whether the new version failed to start, so Auto Update skips it. A download, disk or power problem is not a reason to skip.
    /// </summary>
    public bool Bad => Reason == "did not start" && Result is "rolled_back" or "rollback_failed";

    /// <summary>
    /// Reads the file, the helper wrote it, but anything can be in there.
    /// </summary>
    /// <param name="dataDir">The folder that contains config.yml.</param>
    /// <returns>
    /// The result and the raw file text, used to tell a new result from a seen one, or null when the file is missing, unreadable or holds no known result.
    /// </returns>
    public static (UpdateResult Result, string Raw)? Read(string dataDir)
    {
        try
        {
            var raw = File.ReadAllText(Path.Combine(dataDir, FileName));
            using var doc = JsonDocument.Parse(raw);
            var r = doc.RootElement;
            string S(string n) => r.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString()! : string.Empty;
            var res = S("result");
            return res is "updated" or "refused" or "rolled_back" or "rollback_failed" ? (new UpdateResult(S("version"), S("from"), res, S("reason")), raw) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            return null;
        }
    }
}
