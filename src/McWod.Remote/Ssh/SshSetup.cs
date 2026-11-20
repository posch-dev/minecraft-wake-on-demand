using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace McWod.Remote.Ssh;

/// <summary>
/// Puts wrapper + restricted key on the server PC (Linux, docker).
/// </summary>
public static partial class SshSetup
{
    /// <summary>
    /// Where the wrapper goes, under the server user's home.
    /// </summary>
    public const string RemoteDir = "mcwod";

    /// <summary>
    /// Gets this build's version, without the +commit part.
    /// </summary>
    internal static string Version =>
        (typeof(SshSetup).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0").Split('+')[0];

    /// <summary>
    /// Installs the wrapper and the key, then logs in with the key to check it.
    /// </summary>
    /// <param name="session">The password session on the server PC.</param>
    /// <param name="runner">The SSH runner that logs in with the key, as McWOD does later.</param>
    /// <param name="publicKey">The public key line returned by <see cref="SshKey.Ensure"/>.</param>
    /// <param name="container">The name of the Docker container; it is written to a .env file next to the wrapper when none exists.</param>
    /// <param name="ct">The token that cancels the operation.</param>
    /// <returns>
    /// A task that completes when the key is installed and checked.
    /// </returns>
    /// <exception cref="SshFailedException">Thrown when the install or the check fails; the message says which.</exception>
    public static async Task InstallAsync(IPasswordSession session, ISshRunner runner, string publicKey, string container, CancellationToken ct = default)
    {
        var home = await session.RunAsync("printf %s \"$HOME\"", ct).ConfigureAwait(false);

        // goes into command="..." which the server's shell splits, so keep it boring
        if (home.ExitCode != 0 || !SafeHome().IsMatch(home.Output))
        {
            throw new SshFailedException($"cannot use the home directory \"{home.Output}\" (letters, digits, / _ . - only)");
        }

        var dir = $"{home.Output}/{RemoteDir}";
        var line = AuthorizedLine($"{dir}/mcwod-wrapper.sh", publicKey);
        await session.UploadAsync($"{dir}/mcwod-wrapper.sh.new", Encoding.UTF8.GetBytes(Wrapper()), ct).ConfigureAwait(false);
        await session.UploadAsync($"{dir}/docker-compose.yml.new", Embedded("docker-compose.yml"), ct).ConfigureAwait(false);
        var install = await session.RunAsync(InstallCommand(dir, container, line), ct).ConfigureAwait(false);
        if (install.ExitCode != 0)
        {
            throw new SshFailedException($"install on the server PC failed (exit {install.ExitCode}): {install.Output}");
        }

        // the restricted key only runs the wrapper, so "status" is the proof
        var check = await runner.RunAsync("status", TimeSpan.FromSeconds(20), ct).ConfigureAwait(false);
        if (check.ExitCode != 0 && check.Output.StartsWith("mcwod: ", StringComparison.Ordinal))
        {
            throw new SshFailedException("the login works, but " + check.Output["mcwod: ".Length..]);
        }

        if (check.ExitCode != 0 || check.Output is not ("running" or "stopped"))
        {
            throw new SshFailedException($"installed, but the key login does not work (exit {check.ExitCode}): {check.Output}");
        }
    }

    /// <summary>
    /// Authorized_keys line, key can run the wrapper and nothing else.
    /// </summary>
    /// <param name="wrapper">The absolute path of the wrapper script on the server PC.</param>
    /// <param name="publicKey">The public key line, for example "ssh-ed25519 AAAA... comment".</param>
    /// <returns>
    /// The authorized_keys line that lets the key run only the wrapper.
    /// </returns>
    public static string AuthorizedLine(string wrapper, string publicKey) => $"command=\"{wrapper}\",restrict {publicKey}";

    /// <summary>
    /// Sh script: moves the uploaded .new files in place, .env, authorized_keys. Idempotent.
    /// </summary>
    /// <param name="dir">The absolute path of the wrapper directory.</param>
    /// <param name="container">The name of the Docker container.</param>
    /// <param name="line">The authorized_keys line to install.</param>
    /// <returns>
    /// The command to run in the remote shell.
    /// </returns>
    internal static string InstallCommand(string dir, string container, string line)
    {
        var blob = line.Split(' ')[^2];
        var d = Q(dir);
        var f = $"{d}/mcwod-wrapper.sh";
        var e = $"{d}/.env";

        // .env: only missing keys get added; 600 because of RCON_PASSWORD, which never leaves the server
        return $"set -e; mkdir -p {d}; mv -f {f}.new {f}; chmod 755 {f}; "

            + $"if [ -e {d}/docker-compose.yml ]; then rm -f {d}/docker-compose.yml.new; else mv {d}/docker-compose.yml.new {d}/docker-compose.yml; "
            + $"{{ echo \"compose $(cksum < {d}/docker-compose.yml)\"; [ -e {d}/data ] || echo data; }} > {d}/.mcwod-own; fi; "

            + $"[ ! -e {d}/.uninstall ] || {{ sed -n 's/^keep [^ ]* /kept /p' {d}/.uninstall >> {d}/.mcwod-own; rm -f {d}/.uninstall; }}; "
            + $"[ -e {e} ] || [ ! -e {d}/.mcwod-own ] || echo env >> {d}/.mcwod-own; "
            + $"touch {e}; chmod 600 {e}; [ -z \"$(tail -c1 {e})\" ] || echo >> {e}; "
            + $"grep -q '^MC_BACKEND=' {e} || echo MC_BACKEND=compose >> {e}; "
            + $"grep -q '^MC_CONTAINER=' {e} || printf 'MC_CONTAINER=%s\\n' {Q(container)} >> {e}; "
            + $"grep -q '^MC_VERSION=' {e} || echo MC_VERSION=LATEST >> {e}; "
            + $"grep -q '^RCON_PASSWORD=' {e} || printf 'RCON_PASSWORD=%s\\n' \"$(head -c 96 /dev/urandom | base64 | tr -dc A-Za-z0-9 | head -c 32)\" >> {e}; "
            + "mkdir -p ~/.ssh; chmod 700 ~/.ssh; touch ~/.ssh/authorized_keys; chmod 600 ~/.ssh/authorized_keys; "

            // same key w/o command= would win over our restricted line, so never add a 2nd one
            + $"if grep -F -- {Q(blob)} ~/.ssh/authorized_keys | grep -qv '^command='; then echo 'this key is already in authorized_keys without restriction, use another key (key_path)'; exit 3; fi; "
            + $"grep -qF -- {Q(blob)} ~/.ssh/authorized_keys || printf '%s\\n' {Q(line)} >> ~/.ssh/authorized_keys";
    }

    /// <summary>
    /// The wrapper with this version in it, byte for byte the release's mcwod-wrapper.sh.
    /// </summary>
    /// <returns>
    /// The text of the wrapper script with the current version.
    /// </returns>
    internal static string Wrapper()
    {
        using var s = typeof(SshSetup).Assembly.GetManifestResourceStream("mcwod-wrapper.sh")!;
        using var r = new StreamReader(s);
        return r.ReadToEnd().Replace("\nversion=0.0.0\n", $"\nversion={Version}\n", StringComparison.Ordinal);
    }

    /// <summary>
    /// Returns the bytes of an embedded resource by name.
    /// </summary>
    /// <param name="name">The name of the embedded resource.</param>
    /// <returns>
    /// The bytes of the embedded resource.
    /// </returns>
    internal static byte[] Embedded(string name)
    {
        using var s = typeof(SshSetup).Assembly.GetManifestResourceStream(name)!;
        using var ms = new MemoryStream();
        s.CopyTo(ms);
        return ms.ToArray();
    }

    private static string Q(string s) => "'" + s.Replace("'", "'\\''", StringComparison.Ordinal) + "'";

    [GeneratedRegex("^/[A-Za-z0-9_./-]+$")]
    private static partial Regex SafeHome();
}
