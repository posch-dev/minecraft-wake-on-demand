using McWod.App.Control;
using McWod.Worlds.Admin;

namespace McWod.App.Export;

/// <summary>
/// Holds what only the server PC knows. A null value means it could not be read.
/// </summary>
/// <param name="State">The state of the server, like online or sleeping.</param>
/// <param name="Type">The server type, like PAPER or FABRIC.</param>
/// <param name="Version">The game version.</param>
/// <param name="RamGb">The configured memory in gigabytes.</param>
/// <param name="World">The name of the active world.</param>
/// <param name="WorldBytes">The size of the active world in bytes.</param>
/// <param name="Seed">The level-seed from the properties, or empty when the seed is random.</param>
/// <param name="WorldHash">The short SHA-256 of the level.dat of the world.</param>
public sealed record ExportFacts(string? State = null, string? Type = null, string? Version = null, int? RamGb = null, string? World = null, long? WorldBytes = null, string? Seed = null, string? WorldHash = null)
{
    /// <summary>
    /// Reads the facts through the control commands, where a sleeping server is never woken so its part stays null.
    /// </summary>
    /// <param name="handle">The handler for control commands.</param>
    /// <param name="ct">The token that cancels the request.</param>
    /// <returns>
    /// A task with the facts that could be read.
    /// </returns>
    public static async Task<ExportFacts> ReadAsync(Func<string?, string[], CancellationToken, Task<ControlResponse>> handle, CancellationToken ct)
    {
        var status = await handle("status", [], ct).ConfigureAwait(false) as StatusReply;
        if (status is not { Ok: true, State: "online" })
        {
            return new ExportFacts(status?.State);
        }

        var props = await handle("props", [], ct).ConfigureAwait(false);
        var worlds = await handle("worlds", [], ct).ConfigureAwait(false);
        var hash = await handle("world-hash", [], ct).ConfigureAwait(false);
        var p = (props as PropsReply)?.Props;
        var world = (worlds as WorldsReply)?.Worlds.FirstOrDefault(w => w.Selected);
        return new ExportFacts(
            status.State,
            p?.GetValueOrDefault("env.TYPE"),
            p is null ? status.Version : ServerProps.VersionText(p, status.Version),
            p is not null && ServerProps.IsCompose(p) ? ServerProps.Gigabytes(p) : null,
            world?.Name ?? p?.GetValueOrDefault("level-name"),
            world?.SizeBytes,
            p?.GetValueOrDefault("level-seed"),
            (hash as TextReply)?.Message);
    }
}
