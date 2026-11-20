namespace McWod.Host.Net;

/// <summary>
/// One device found on the LAN with its name, address and MAC.
/// </summary>
/// <param name="Name">The reverse DNS name of the device, or an empty string when it has none.</param>
/// <param name="Ip">The IPv4 address of the device as text.</param>
/// <param name="Mac">The MAC address of the device in the form AA:BB:CC:DD:EE:FF.</param>
public sealed record ScanHit(string Name, string Ip, string Mac);
