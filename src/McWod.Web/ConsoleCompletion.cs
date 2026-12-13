namespace McWod.Web;

/// <summary>
/// Answer of GET /api/console/complete: what Tab completes in the console.
/// </summary>
/// <param name="Commands">The command names the server version has, without the slash.</param>
/// <param name="Players">The player names McWOD knows, online ones first.</param>
internal sealed record ConsoleCompletion(string[] Commands, string[] Players);
