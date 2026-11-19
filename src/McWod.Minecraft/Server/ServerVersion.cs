namespace McWod.Minecraft.Server;

/// <summary>
/// Version from the real server's status, reused in the sleep MOTD.
/// </summary>
/// <param name="Name">The version name, like 1.21.4.</param>
/// <param name="Protocol">The protocol number, like 769.</param>
public sealed record ServerVersion(string Name, int Protocol);
