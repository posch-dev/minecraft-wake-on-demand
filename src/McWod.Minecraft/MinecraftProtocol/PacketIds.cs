namespace McWod.Minecraft.MinecraftProtocol;

/// <summary>
/// Packet ids we touch, all clientbound/serverbound pairs share 0x00/0x01.
/// </summary>
internal static class PacketIds
{
    /// <summary>
    /// Handshake, status request/response, login start/disconnect.
    /// </summary>
    internal const int Handshake = 0x00;

    /// <summary>
    /// Packet ID of the ping and pong packets in the status state.
    /// </summary>
    internal const int Ping = 0x01;

    /// <summary>
    /// Packet ID of the login success packet.
    /// </summary>
    internal const int LoginSuccess = 0x02;

    /// <summary>
    /// Login acknowledged (serverbound, login state).
    /// </summary>
    internal const int LoginAcknowledged = 0x03;

    /// <summary>
    /// Returns the ID of the transfer packet for the protocol version (clientbound, configuration state, 1.20.5 and later). Version 777 inserted another packet before it.
    /// </summary>
    /// <param name="protocol">The protocol version of the client.</param>
    /// <returns>
    /// The packet id: 0x0B up to protocol 776, 0x0C from 777.
    /// </returns>
    internal static int TransferId(int protocol) => protocol >= 777 ? 0x0C : 0x0B;
}
