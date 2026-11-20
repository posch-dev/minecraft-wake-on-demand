namespace McWod.Remote.Ssh;

/// <summary>
/// The SSH connection itself failed, as opposed to the remote command failing.
/// </summary>
public sealed class SshFailedException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="SshFailedException"/> class. Takes the message and the optional inner exception.
    /// </summary>
    /// <param name="message">The message that describes what went wrong.</param>
    /// <param name="inner">The inner exception that caused this one, or null.</param>
    public SshFailedException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}
