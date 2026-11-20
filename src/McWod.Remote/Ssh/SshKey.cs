using System.Security.Cryptography;
using System.Text;
using McWod.Core;
using Org.BouncyCastle.Math.EC.Rfc8032;
using Renci.SshNet;
using Renci.SshNet.Common;

namespace McWod.Remote.Ssh;

/// <summary>
/// The ed25519 key McWOD logs in with, made on first setup.
/// </summary>
public static class SshKey
{
    /// <summary>
    /// Default key file under ~/.ssh, never the personal id_ed25519.
    /// </summary>
    public const string DefaultName = "mcwod_ed25519";
    private const string Magic = "openssh-key-v1\0";
    private const string Type = "ssh-ed25519";

    /// <summary>
    /// Uses the key at path, or makes a new one (no passphrase, runs unattended).
    /// </summary>
    /// <param name="path">The path of the private key file; a matching .pub file is not needed.</param>
    /// <returns>
    /// The public key line, for example "ssh-ed25519 AAAA... mcwod".
    /// </returns>
    /// <exception cref="SshFailedException">Thrown when the key cannot be read or is protected by a passphrase.</exception>
    public static string Ensure(string path)
    {
        if (!File.Exists(path))
        {
            Create(path);
        }

        // check now, not after the server is set up: the key login refuses an open key
        if (!OperatingSystem.IsWindows() && OthersCanRead(path))
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            if (OthersCanRead(path))
            {
                throw new SshFailedException($"SSH key {path} stays readable by other users, its drive ignores file permissions (NTFS, FAT or a network share?). Use a home folder on a Linux drive.");
            }
        }

        using var key = Load(path);
        var blob = key.HostKeyAlgorithms.First().Data;
        return $"{BlobType(blob)} {Convert.ToBase64String(blob)} mcwod";
    }

    /// <summary>
    /// Group/other may touch the key, always false on Windows.
    /// </summary>
    /// <param name="path">The path of the private key file.</param>
    /// <returns>
    /// True when the key file permissions are too open; otherwise, false.
    /// </returns>
    public static bool OthersCanRead(string path) =>
        !OperatingSystem.IsWindows()
        && (File.GetUnixFileMode(path) & (UnixFileMode.GroupRead | UnixFileMode.GroupWrite | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherWrite | UnixFileMode.OtherExecute)) != 0;

    /// <summary>
    /// Opens the private key file. Throws SshFailedException when it is unreadable or protected by a passphrase.
    /// </summary>
    /// <param name="path">The path of the private key file.</param>
    /// <returns>
    /// The loaded private key; the caller disposes it.
    /// </returns>
    /// <exception cref="SshFailedException">Thrown when the key cannot be read or is protected by a passphrase.</exception>
    internal static PrivateKeyFile Load(string path)
    {
        try
        {
            return new PrivateKeyFile(path);
        }
        catch (SshPassPhraseNullOrEmptyException e)
        {
            throw new SshFailedException($"SSH key {path} has a passphrase, McWOD runs unattended, use a key without one", e);
        }
        catch (Exception e) when (e is SshException or IOException or ArgumentException)
        {
            throw new SshFailedException($"cannot read SSH key {path}: {e.Message}", e);
        }
    }

    private static string BlobType(byte[] blob)
    {
        var n = (blob[0] << 24) | (blob[1] << 16) | (blob[2] << 8) | blob[3];
        return Encoding.ASCII.GetString(blob, 4, n);
    }

    private static void Create(string path)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        if (OperatingSystem.IsWindows())
        {
            Directory.CreateDirectory(dir);
        }
        else
        {
            Directory.CreateDirectory(dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        var seed = RandomNumberGenerator.GetBytes(Ed25519.SecretKeySize);
        var pub = new byte[Ed25519.PublicKeySize];
        Ed25519.GeneratePublicKey(seed, 0, pub, 0);

        var pubBlob = Join(Str(Type), Str(pub));
        var check = RandomNumberGenerator.GetBytes(4);
        var priv = Join(check, check, Str(Type), Str(pub), Str([.. seed, .. pub]), Str("mcwod"));
        var pad = (8 - (priv.Length % 8)) % 8;
        priv = [.. priv, .. Enumerable.Range(1, pad).Select(i => (byte)i)];
        var file = Join(Encoding.ASCII.GetBytes(Magic), Str("none"), Str("none"), Str([]), [0, 0, 0, 1], Str(pubBlob), Str(priv));

        var b64 = Convert.ToBase64String(file, Base64FormattingOptions.InsertLineBreaks).ReplaceLineEndings("\n");
        using var f = OwnerOnlyFile.Create(path, FileMode.CreateNew);
        f.Write(Encoding.ASCII.GetBytes($"-----BEGIN OPENSSH PRIVATE KEY-----\n{b64}\n-----END OPENSSH PRIVATE KEY-----\n"));
    }

    private static byte[] Str(string s) => Str(Encoding.ASCII.GetBytes(s));

    // ssh wire "string": u32 length + bytes
    private static byte[] Str(byte[] b) => [(byte)(b.Length >> 24), (byte)(b.Length >> 16), (byte)(b.Length >> 8), (byte)b.Length, .. b];

    private static byte[] Join(params byte[][] parts) => [.. parts.SelectMany(p => p)];
}
