namespace McWod.Host.Install;

/// <summary>
/// What the installer needs from the host, tests fake it.
/// </summary>
public interface ISystem
{
    /// <summary>
    /// Gets a value indicating whether the process runs as root.
    /// </summary>
    bool IsRoot { get; }

    /// <summary>
    /// Gets the path of the running program binary, used when it installs itself.
    /// </summary>
    string SelfPath { get; }

    /// <summary>
    /// Returns whether a file or directory exists at the path.
    /// </summary>
    /// <param name="path">The file system path to check.</param>
    /// <returns>
    /// True when a file or directory exists at the path; otherwise, false.
    /// </returns>
    bool Exists(string path);

    /// <summary>
    /// Returns the path a symbolic link points to, or null when the path is not a link.
    /// </summary>
    /// <param name="path">The path of the symbolic link to read.</param>
    /// <returns>
    /// The target of the link, or null when the path is not a symbolic link or does not exist.
    /// </returns>
    string? LinkTarget(string path);

    /// <summary>
    /// Writes the text to the file, replacing existing content.
    /// </summary>
    /// <param name="path">The path of the file to write.</param>
    /// <param name="text">The new content of the file.</param>
    void WriteFile(string path, string text);

    /// <summary>
    /// Runs a command, output goes to the console.
    /// </summary>
    /// <param name="file">The program to run.</param>
    /// <param name="args">The arguments passed to the program.</param>
    /// <returns>
    /// The exit code of the program, or 127 when it cannot be started.
    /// </returns>
    int Run(string file, params string[] args);
}
