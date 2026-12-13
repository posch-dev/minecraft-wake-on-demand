using System.Net.Sockets;
using McWod.Look;
using McWod.Minecraft.MinecraftProtocol;

namespace McWod.Gate.Proxy;

/// <summary>
/// Builds the kick texts and sends the disconnect packet with the polite close after it.
/// </summary>
/// <param name="values">Provider of the {variables} values filled into kick texts.</param>
internal sealed class Kicker(Func<IReadOnlyDictionary<string, string>> values)
{
    /// <summary>
    /// JSON chat component shown while the server has no world.
    /// </summary>
    internal const string NoWorldText = "{\"text\":\"This server has no world yet.\",\"color\":\"gold\"}";

    /// <summary>
    /// JSON chat component shown while a world restore runs.
    /// </summary>
    internal const string RestoringText = "{\"text\":\"A backup is being restored. Try again in a few minutes.\",\"color\":\"gold\"}";

    /// <summary>
    /// JSON chat component shown when Mojang does not know the client's session.
    /// </summary>
    internal const string UnverifiedText = "{\"text\":\"Failed to verify username!\",\"color\":\"red\"}";

    /// <summary>
    /// JSON chat component shown when the session server can't be asked. Nobody wakes the server then.
    /// </summary>
    internal const string SessionDownText = "{\"text\":\"Could not check your account with Mojang. Try again in a moment.\",\"color\":\"gold\"}";

    /// <summary>
    /// JSON chat component shown while McWOD is being uninstalled.
    /// </summary>
    internal const string UninstallingText = "{\"text\":\"McWOD is being uninstalled, it no longer starts this server.\",\"color\":\"gold\"}";

    /// <summary>
    /// Builds the chat component JSON for a failed start, used by both the status MOTD and the kick.
    /// </summary>
    /// <param name="retry">Time left until the next start attempt, shown in whole seconds rounded up.</param>
    /// <returns>
    /// A gold "Start failed, retrying in N s" chat component as JSON.
    /// </returns>
    internal static string StartFailedJson(TimeSpan retry) =>
        new System.Text.Json.Nodes.JsonObject { ["text"] = $"Start failed, retrying in {(int)Math.Ceiling(retry.TotalSeconds)} s", ["color"] = "gold" }.ToJsonString();

    /// <summary>
    /// Sends the login disconnect with the reason, then closes politely so the client does not lose the packet.
    /// </summary>
    /// <param name="client">Client stream, a secure stream once encryption is on.</param>
    /// <param name="reasonJson">Kick text as chat component JSON, {variables} are filled in.</param>
    /// <param name="ct">Shutdown token.</param>
    /// <param name="until">Text for the {until} variable, null when the reason has none.</param>
    /// <returns>
    /// A task that completes when the client has closed or the drain ran out.
    /// </returns>
    internal async Task KickAsync(NetworkStream client, string reasonJson, CancellationToken ct, string? until = null)
    {
        using (var t = ProxyIo.Timeout(ct))
        {
            await client.WriteAsync(Packets.LoginDisconnect(MotdVariables.Fill(reasonJson, values, until)), t.Token).ConfigureAwait(false);
        }

        await ProxyIo.DrainAsync(client, ct).ConfigureAwait(false);
    }
}
