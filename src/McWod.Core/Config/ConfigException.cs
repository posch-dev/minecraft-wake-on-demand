namespace McWod.Core.Config;

/// <summary>
/// Bad or missing config, message names field + reason.
/// </summary>
public sealed class ConfigException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigException"/> class. Takes the message that says which setting is wrong.
    /// </summary>
    /// <param name="message">The affected field and the reason.</param>
    public ConfigException(string message)
        : base(message)
    {
    }
}
