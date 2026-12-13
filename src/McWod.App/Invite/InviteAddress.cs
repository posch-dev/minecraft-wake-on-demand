namespace McWod.App.Invite;

/// <summary>
/// Represents one way to reach the server, as typed into Minecraft's Add Server.
/// </summary>
/// <param name="Label">The scope where the address works: "Inside your network" or "Outside your network".</param>
/// <param name="Address">The host, with :port unless it is 25565, or null when no address was found (see Problem).</param>
/// <param name="PublicIp">True when the address is a bare public IP, which can change and needs a port forward.</param>
/// <param name="Problem">The reason why there is no address.</param>
public sealed record InviteAddress(string Label, string? Address, bool PublicIp = false, string? Problem = null);
