namespace McWod.App.Control;

/// <summary>
/// Represents the reply to a change, rcon or any other command that only says something.
/// </summary>
public sealed class TextReply : ControlResponse
{
    /// <summary>
    /// Gets or sets what happened, for the user.
    /// </summary>
    public string? Message { get; set; }

    /// <summary>
    /// Creates an ok reply with the given message.
    /// </summary>
    /// <param name="message">The message that describes what happened.</param>
    /// <returns>
    /// A successful reply that carries the message.
    /// </returns>
    internal static TextReply Of(string message) => new() { Ok = true, Message = message };
}
