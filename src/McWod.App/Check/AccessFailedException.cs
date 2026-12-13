namespace McWod.App.Check;

/// <summary>
/// Thrown when setting up the ssh access fails. The message already says why, in words for the setup page.
/// </summary>
public sealed class AccessFailedException : Exception
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AccessFailedException"/> class. It has no message.
    /// </summary>
    public AccessFailedException()
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AccessFailedException"/> class. It carries the reason for the failure.
    /// </summary>
    /// <param name="message">The reason, ready to show.</param>
    public AccessFailedException(string message)
        : base(message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AccessFailedException"/> class. It carries the reason for the failure and the exception that caused it.
    /// </summary>
    /// <param name="message">The reason, ready to show.</param>
    /// <param name="inner">The SSH error behind it.</param>
    public AccessFailedException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
