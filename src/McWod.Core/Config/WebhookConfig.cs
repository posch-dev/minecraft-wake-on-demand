namespace McWod.Core.Config;

/// <summary>
/// One notification target that receives server events.
/// </summary>
public sealed class WebhookConfig
{
    /// <summary>
    /// Gets or sets a value indicating whether false = kept in the file but gets nothing.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the address events are posted to. Secret since it often holds a token, never logged and only shown on the host.
    /// </summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the payload format of the target: discord, ntfy or json.
    /// </summary>
    public string Format { get; set; } = "discord";

    /// <summary>
    /// Gets or sets text | unicode | emoji, not used by json.
    /// </summary>
    public string Style { get; set; } = "emoji";

    /// <summary>
    /// Gets or sets event names to send, empty = all.
    /// </summary>
    public List<string> Events { get; set; } = new();

    /// <summary>
    /// Gets or sets optional parts that are on, empty = defaults (all but version and ip).
    /// </summary>
    public List<string> Fields { get; set; } = new();

    /// <summary>
    /// Gets or sets only these names for player_join / player_leave, empty = everyone.
    /// </summary>
    public List<string> Players { get; set; } = new();

    /// <summary>
    /// Gets or sets ntfy access token, secret, never log.
    /// </summary>
    public string Token { get; set; } = string.Empty;

    /// <summary>
    /// Independent copy (the editor works on copies).
    /// </summary>
    /// <returns>
    /// A new target with the same values.
    /// </returns>
    public WebhookConfig Clone() => new()
    {
        Enabled = Enabled,
        Url = Url,
        Format = Format,
        Style = Style,
        Events = [.. Events],
        Fields = [.. Fields],
        Players = [.. Players],
        Token = Token ?? string.Empty, // a bare "token:" in the file reads as null
    };

    /// <summary>
    /// Returns whether the other target has the same value in every setting.
    /// </summary>
    /// <param name="other">The target to compare with.</param>
    /// <returns>
    /// True when both targets have the same values; otherwise, false.
    /// </returns>
    public bool SameAs(WebhookConfig other) =>
        (Enabled, Url, Format, Style, Token) == (other.Enabled, other.Url, other.Format, other.Style, other.Token)
        && Events.SequenceEqual(other.Events) && Fields.SequenceEqual(other.Fields) && Players.SequenceEqual(other.Players);
}
