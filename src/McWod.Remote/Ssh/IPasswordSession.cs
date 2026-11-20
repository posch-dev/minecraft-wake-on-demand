namespace McWod.Remote.Ssh;

/// <summary>
/// One-off login with a password, only for the setup, seam for tests.
/// </summary>
public interface IPasswordSession : IDisposable
{
    /// <summary>
    /// Runs a command on the server PC and returns its result.
    /// </summary>
    /// <param name="command">The command line to run on the remote host.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the exit code and the output of the command.
    /// </returns>
    /// <exception cref="SshFailedException">Thrown when the connection dies.</exception>
    Task<SshResult> RunAsync(string command, CancellationToken ct = default);

    /// <summary>
    /// Writes a file on the server PC over SFTP (an exec command has a size limit), makes its directory if missing.
    /// </summary>
    /// <param name="path">The absolute path on the server PC.</param>
    /// <param name="content">The bytes of the file.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task that completes when the file has been written.
    /// </returns>
    /// <exception cref="SshFailedException">Thrown when the connection dies or the path is not writable.</exception>
    Task UploadAsync(string path, byte[] content, CancellationToken ct = default);
}
