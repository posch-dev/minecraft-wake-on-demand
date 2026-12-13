using McWod.Minecraft.MinecraftProtocol;
using McWod.Power.Server;

namespace McWod.Gate.Proxy;

/// <summary>
/// Picks the server a handshake is meant for. It has a single server, so every handshake gets the same one.
/// </summary>
public sealed class ServerRouter
{
    private readonly ServerInstance _server;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServerRouter"/> class.
    /// </summary>
    /// <param name="server">The only server every handshake is routed to.</param>
    public ServerRouter(ServerInstance server) => _server = server;

    /// <summary>
    /// Returns the server for this connection.
    /// </summary>
    /// <param name="handshake">Client handshake, currently not looked at.</param>
    /// <returns>
    /// The single configured server.
    /// </returns>
    public ServerInstance Route(Handshake handshake) => _server;
}
