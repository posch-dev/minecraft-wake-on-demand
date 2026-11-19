namespace McWod.Minecraft.MinecraftProtocol;

/// <summary>
/// Result of parsing a packet from a span of bytes.
/// </summary>
public enum ParseResult
{
    /// <summary>
    /// The packet was parsed completely.
    /// </summary>
    Ok,

    /// <summary>
    /// Valid so far, need more bytes (split read).
    /// </summary>
    Incomplete,

    /// <summary>
    /// The data is not valid, the connection should be dropped.
    /// </summary>
    Invalid,
}
