namespace McWod.Remote.Ssh;

/// <summary>
/// Runs one command on the server PC, seam for tests.
/// </summary>
public interface ISshRunner
{
    /// <summary>
    /// Runs a command, non-zero exit is NOT an exception.
    /// </summary>
    /// <param name="command">The command line to run on the remote host.</param>
    /// <param name="timeout">The maximum time for connecting and running; an infinite timeout lets the command run until it ends and limits only the connection attempt.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the exit code and the output of the command.
    /// </returns>
    /// <exception cref="SshFailedException">Thrown when the connection fails, the key or host key is bad, or the timeout is exceeded.</exception>
    Task<SshResult> RunAsync(string command, TimeSpan timeout, CancellationToken ct = default);

    /// <summary>
    /// Runs a command and feeds it a stream on stdin, then closes stdin (uploads).
    /// </summary>
    /// <param name="command">The command line to run on the remote host.</param>
    /// <param name="input">The stream sent to stdin, read to its end.</param>
    /// <param name="timeout">The maximum time for connecting and running.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task with the exit code and the output of the command.
    /// </returns>
    /// <exception cref="SshFailedException">Thrown when the connection fails, the key or host key is bad, or the timeout is exceeded.</exception>
    Task<SshResult> PipeAsync(string command, Stream input, TimeSpan timeout, CancellationToken ct = default);

    /// <summary>
    /// Copies a file from the server PC into a stream, part by part so a slow receiver never fills the memory, no time limit.
    /// </summary>
    /// <param name="command">The command line to run on the remote host; the offset and the size of each part are added to it.</param>
    /// <param name="output">The stream that receives stdout.</param>
    /// <param name="ct">The token that cancels the operation and drops the connection.</param>
    /// <returns>
    /// A task with the exit code and the stderr of the command.
    /// </returns>
    /// <exception cref="SshFailedException">Thrown when the connection fails or the key or host key is bad.</exception>
    Task<SshResult> ReadAsync(string command, Stream output, CancellationToken ct = default);

    /// <summary>
    /// Runs a long command (logs), hands over stdout line by line until it ends or ct.
    /// </summary>
    /// <param name="command">The command line to run on the remote host.</param>
    /// <param name="line">The callback invoked for each line of stdout.</param>
    /// <param name="ct">The token that cancels the operation and drops the connection.</param>
    /// <returns>
    /// A task with the exit code and the stderr of the command.
    /// </returns>
    /// <exception cref="SshFailedException">Thrown when the connection fails or the key or host key is bad.</exception>
    Task<SshResult> StreamAsync(string command, Action<string> line, CancellationToken ct = default);
}
