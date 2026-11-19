namespace McWod.Core;

/// <summary>
/// Backend command failed, message has the server output.
/// </summary>
public sealed class BackendException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BackendException"/> class. Takes the server output as message and the optional inner exception.
    /// </summary>
    /// <param name="message">The message that describes what failed.</param>
    /// <param name="inner">The underlying cause, for example an SshFailedException, or null when there is none.</param>
    public BackendException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}
