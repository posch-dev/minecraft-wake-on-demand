using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using McWod.Core;
using McWod.Host.Net;

namespace McWod.App.WebLogin;

/// <summary>
/// Stores the web setup token in an owner-only file next to the config. The file is read on every call, so a new mcwod setup works without restarting the service.
/// </summary>
/// <param name="path">The path of web-setup.json.</param>
public sealed class WebSetupStore(string path)
{
    /// <summary>
    /// Gets the lowest port accepted, since lower ones need root.
    /// </summary>
    public const int MinPort = 1024;

    // no 0/O, 1/I, so it can be typed off the screen
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int Half = 4;

    /// <summary>
    /// Returns the path of web-setup.json in the config's folder.
    /// </summary>
    /// <param name="configPath">The path of config.yml, which may not exist yet.</param>
    /// <returns>
    /// The path of web-setup.json next to config.yml.
    /// </returns>
    public static string PathNextTo(string configPath) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(configPath))!, "web-setup.json");

    /// <summary>
    /// Returns why a port cannot be the web port, or null when it is fine.
    /// </summary>
    /// <param name="port">The wanted port.</param>
    /// <returns>
    /// The problem with the port, or null when it is fine.
    /// </returns>
    public static string? PortProblem(int port) => port switch
    {
        < MinPort or > 65535 => $"Pick a port from {MinPort} to 65535.",
        _ when !PortProbe.IsFree(port) => $"Port {port} is in use. Pick another one with --port.",
        _ => null,
    };

    /// <summary>
    /// Runs the same check for typed text.
    /// </summary>
    /// <param name="text">The text the user typed.</param>
    /// <returns>
    /// The problem with the port, or null when it is fine.
    /// </returns>
    public static string? PortProblem(string? text) =>
        int.TryParse(text?.Trim(), System.Globalization.CultureInfo.InvariantCulture, out var port) ? PortProblem(port) : $"Pick a port from {MinPort} to 65535.";

    /// <summary>
    /// Returns whether setup mode is on, meaning there is no config yet or mcwod setup ran after the config was written.
    /// </summary>
    /// <param name="configPath">The path of config.yml.</param>
    /// <returns>
    /// True when only the setup page is served; otherwise, false.
    /// </returns>
    public bool Active(string configPath) =>
        !File.Exists(configPath) || (File.Exists(path) && File.GetLastWriteTimeUtc(path) > File.GetLastWriteTimeUtc(configPath));

    /// <summary>
    /// Returns the current setup, or null when there is none.
    /// </summary>
    /// <returns>
    /// The current setup, or null when there is none because the file is missing or broken.
    /// </returns>
    public WebSetupData? Read()
    {
        try
        {
            using var f = File.OpenRead(path);
            return JsonSerializer.Deserialize(f, WebLoginJsonContext.Default.WebSetupData);
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException or JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Starts a new setup with a new token, so old links stop working.
    /// </summary>
    /// <param name="port">The port of the setup page, which has to pass PortProblem first.</param>
    /// <returns>
    /// The setup data that was written.
    /// </returns>
    public WebSetupData Start(int port)
    {
        var d = new WebSetupData { Token = NewToken(), Port = port };
        using var only = FileLock.Take(path);
        OwnerOnlyFile.Replace(path, JsonSerializer.SerializeToUtf8Bytes(d, WebLoginJsonContext.Default.WebSetupData));
        return d;
    }

    /// <summary>
    /// Keeps the setup state next to the token.
    /// </summary>
    /// <param name="configPath">The path of the config.yml that the setup writes.</param>
    /// <param name="progress">The current step and the answers, never passwords.</param>
    /// <returns>
    /// True when the progress was stored; otherwise, false when no setup is running, also after the config was written.
    /// </returns>
    public bool SaveProgress(string configPath, SetupProgress progress)
    {
        // mcwod setup may write a new token right now, another device the config
        using var only = FileLock.Take(path);
        if (!Active(configPath) || Read() is not { } d)
        {
            return false;
        }

        d.Progress = progress;
        OwnerOnlyFile.Replace(path, JsonSerializer.SerializeToUtf8Bytes(d, WebLoginJsonContext.Default.WebSetupData));
        return true;
    }

    /// <summary>
    /// Returns whether the entered token is right. Case, spaces and dashes do not matter.
    /// </summary>
    /// <param name="entered">The token from the link or the field.</param>
    /// <returns>
    /// True when the token is right; otherwise, false, also when there is no setup.
    /// </returns>
    public bool Check(string? entered) =>
        entered is { Length: <= 64 } && Read() is { } d
        && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(Normalize(entered)), Encoding.UTF8.GetBytes(Normalize(d.Token)));

    /// <summary>
    /// Ends the setup and removes the token.
    /// </summary>
    public void End()
    {
        using var only = FileLock.Take(path);
        File.Delete(path);
    }

    private static string NewToken()
    {
        var t = RandomNumberGenerator.GetString(Alphabet, Half * 2);
        return t[..Half] + "-" + t[Half..];
    }

    private static string Normalize(string token) =>
        string.Concat(token.Where(char.IsLetterOrDigit)).ToUpperInvariant();
}
