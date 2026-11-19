namespace McWod.Core.Config;

/// <summary>
/// Texts shown to players in the server list and on login, each a chat-component JSON string.
/// </summary>
public sealed class MotdConfig
{
    /// <summary>
    /// Server list text used while the server sleeps, if none is configured.
    /// </summary>
    public const string DefaultSleeping =
        "{\"text\":\"McWOD: server asleep\",\"color\":\"gray\",\"extra\":[{\"text\":\"\\nJoin to wake it up\",\"color\":\"green\"}]}";

    /// <summary>
    /// Server list text used while the server is online, if none is configured.
    /// </summary>
    public const string DefaultOnline =
        "{\"text\":\"McWOD: server online\",\"color\":\"green\",\"extra\":[{\"text\":\"\\nJoin and play\",\"color\":\"gray\"}]}";

    /// <summary>
    /// Server list text used while the server is starting, if none is configured.
    /// </summary>
    public const string DefaultStarting =
        "{\"text\":\"McWOD: server starting\",\"color\":\"gold\",\"extra\":[{\"text\":\"\\nGive it a moment, then join\",\"color\":\"gray\"}]}";

    /// <summary>
    /// Kick message shown to a player whose login woke the sleeping server, if none is configured.
    /// </summary>
    public const string DefaultLoginWait =
        "{\"text\":\"Server is waking up. Please reconnect in a moment.\",\"color\":\"gold\"}";

    /// <summary>
    /// Default kick text for names not in wake_list.
    /// </summary>
    public const string DefaultWakeDenied =
        "{\"text\":\"The server is asleep and you are not allowed to wake it.\",\"color\":\"red\"}";

    /// <summary>
    /// Default kick text in a forced-off window, {until} = window end.
    /// </summary>
    public const string DefaultForcedOff =
        "{\"text\":\"Server is off until {until}.\",\"color\":\"red\"}";

    /// <summary>
    /// Default kick and ping text while wake is suspended, {until} = end.
    /// </summary>
    public const string DefaultSuspended =
        "{\"text\":\"Maintenance until {until}.\",\"color\":\"gold\"}";

    /// <summary>
    /// Gets or sets the server list text shown while the server sleeps.
    /// </summary>
    public string Sleeping { get; set; } = DefaultSleeping;

    /// <summary>
    /// Gets or sets server up, players and version still come from it.
    /// </summary>
    public string Online { get; set; } = DefaultOnline;

    /// <summary>
    /// Gets or sets the server list text shown while the server is waking or starting.
    /// </summary>
    public string Starting { get; set; } = DefaultStarting;

    /// <summary>
    /// Gets or sets kick text when login woke the server.
    /// </summary>
    public string LoginWait { get; set; } = DefaultLoginWait;

    /// <summary>
    /// Gets or sets kick text when the name may not wake it.
    /// </summary>
    public string WakeDenied { get; set; } = DefaultWakeDenied;

    /// <summary>
    /// Gets or sets kick text in a forced-off window, {until} = HH:MM.
    /// </summary>
    public string ForcedOff { get; set; } = DefaultForcedOff;

    /// <summary>
    /// Gets or sets kick and ping text while wake is suspended, {until} = HH:MM.
    /// </summary>
    public string Suspended { get; set; } = DefaultSuspended;

    /// <summary>
    /// Gets or sets how many player names the server list shows at most. Defaults to 10.
    /// </summary>
    public int MaxPlayers { get; set; } = 10;

    /// <summary>
    /// A copy with the texts a world has of its own.
    /// </summary>
    /// <param name="own">A lookup from form id to the world's own JSON text, which returns null when the world follows the master.</param>
    /// <returns>
    /// A copy that uses the world values where set.
    /// </returns>
    public MotdConfig With(Func<string, string?> own)
    {
        var copy = (MotdConfig)MemberwiseClone();
        copy.Online = own("motd-online") ?? Online;
        copy.Sleeping = own("motd-asleep") ?? Sleeping;
        copy.Starting = own("motd-waking") ?? Starting;
        return copy;
    }
}
