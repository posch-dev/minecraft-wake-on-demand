using System.Security.Cryptography;
using System.Text;

namespace McWod.Remote.Ssh;

/// <summary>
/// Known_hosts check, never trusts a changed key.
/// </summary>
public static class KnownHosts
{
    /// <summary>
    /// Returns the SHA256 fingerprint of a host key in the form ssh prints it, for example SHA256:abc.
    /// </summary>
    /// <param name="key">The host key as a byte blob.</param>
    /// <returns>
    /// The fingerprint of the host key.
    /// </returns>
    public static string Fingerprint(byte[] key) =>
        "SHA256:" + Convert.ToBase64String(SHA256.HashData(key)).TrimEnd('=');

    /// <summary>
    /// Checks the key by policy, appends it on accept-new.
    /// </summary>
    /// <param name="path">The path of the known_hosts file, which is created if missing.</param>
    /// <param name="mode">The host key checking mode: accept-new, yes, no or ask, where ask lets the confirm callback decide.</param>
    /// <param name="host">The IP address or name of the server PC.</param>
    /// <param name="port">The SSH port.</param>
    /// <param name="keyType">The host key type, for example "ssh-ed25519".</param>
    /// <param name="key">The host key as a byte blob.</param>
    /// <param name="confirm">The callback for the ask mode that receives the key type and fingerprint and returns true to trust the key, or null when not needed.</param>
    /// <returns>
    /// True when the key was just learned (accept-new or ask); otherwise, false.
    /// </returns>
    /// <exception cref="SshFailedException">Thrown when the host key changed, or when it is unknown and the mode is neither accept-new nor ask.</exception>
    public static bool Verify(string path, string mode, string host, int port, string keyType, byte[] key, Func<string, string, bool>? confirm = null)
    {
        var fp = Fingerprint(key);
        if (mode == "no")
        {
            return false; // user asked for it, SshNetRunner.CheckHostKey logs the fingerprint
        }

        var token = port == 22 ? host : $"[{host}]:{port}";
        var b64 = Convert.ToBase64String(key);
        var stored = LookUp(path, token, keyType, b64);
        if (stored == true)
        {
            return false;
        }

        if (stored == false)
        {
            throw new SshFailedException(
                $"host key for {token} changed (now {fp}), either the server was reinstalled and its line in {path} must go, or someone is intercepting the connection");
        }

        if (mode == "ask" && confirm?.Invoke(keyType, fp) != true)
        {
            throw new SshFailedException($"host key for {token} ({fp}) was not confirmed");
        }

        if (mode is not ("accept-new" or "ask"))
        {
            throw new SshFailedException(
                $"host key for {token} is not in {path}, fingerprint is {fp}, connect once with ssh to confirm it or set server.ssh.strict_host_key: accept-new");
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.AppendAllText(path, $"{token} {keyType} {b64}\n");
        return true;
    }

    /// <summary>
    /// Returns the host keys stored in the known_hosts file for a server.
    /// </summary>
    /// <param name="path">The path of the known_hosts file, which may be missing.</param>
    /// <param name="host">The IP address or name of the server PC.</param>
    /// <param name="port">The SSH port.</param>
    /// <returns>
    /// One entry per stored key, for example "ssh-ed25519 SHA256:...".
    /// </returns>
    public static List<string> Stored(string path, string host, int port)
    {
        var token = port == 22 ? host : $"[{host}]:{port}";
        var found = new List<string>();
        foreach (var f in Entries(path, token))
        {
            try
            {
                found.Add($"{f[1]} {Fingerprint(Convert.FromBase64String(f[2]))}");
            }
            catch (FormatException)
            {
                // garbage line, ssh ignores it too
            }
        }

        return found;
    }

    // fields of the lines of this host, none if the file is missing
    private static IEnumerable<string[]> Entries(string path, string token) =>
        File.Exists(path)
            ? File.ReadLines(path).Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)).Where(f => f.Length >= 3 && f[0][0] != '#' && Matches(f[0], token))
            : [];

    // true = this key is stored, false = only other keys for the host, null = host unknown
    private static bool? LookUp(string path, string token, string keyType, string b64)
    {
        bool? stored = null;
        foreach (var f in Entries(path, token))
        {
            if (f[1] == keyType && f[2] == b64)
            {
                return true;
            }

            stored = false;
        }

        return stored;
    }

    private static bool Matches(string hosts, string token)
    {
        if (hosts.StartsWith("|1|", StringComparison.Ordinal))
        {
            // hashed: |1|salt|HMAC-SHA1(salt, token), format is fixed by OpenSSH
#pragma warning disable CA5350
            var p = hosts.Split('|');
            return p.Length == 4
                && Convert.ToBase64String(HMACSHA1.HashData(Convert.FromBase64String(p[2]), Encoding.UTF8.GetBytes(token))) == p[3];
#pragma warning restore CA5350
        }

        return hosts.Split(',').Contains(token);
    }
}
