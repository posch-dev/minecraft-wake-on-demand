using System.Net;
using System.Net.Sockets;
using McWod.Core.Config;
using McWod.Core.Net;
using McWod.Host.DuckDns;
using McWod.Host.Net;
using McWod.Remote.Ssh;
using Microsoft.Extensions.Logging;

namespace McWod.App.Check;

/// <summary>
/// Walks through the setup in dependency order, where the first failure is the one to fix.
/// </summary>
public sealed class SetupCheck
{
    private readonly McWodConfig _cfg;
    private readonly ISshRunner _ssh;
    private readonly Func<string, int, CancellationToken, Task<bool>> _probe;
    private readonly Func<DuckDnsConfig, CancellationToken, Task<bool>> _duck;
    private readonly bool _fix;
    private readonly Action<CheckLine> _report;
    private int _fails;

    /// <summary>
    /// Initializes a new instance of the <see cref="SetupCheck"/> class. It needs the config, an ssh runner and the network probes it should use.
    /// </summary>
    /// <param name="cfg">The validated config.</param>
    /// <param name="ssh">The key login to the server PC.</param>
    /// <param name="probe">The probe that takes host and port and returns whether the port is open; tests replace it with a fake.</param>
    /// <param name="duck">The function that sends one DuckDNS update and returns true when it is accepted.</param>
    /// <param name="fix">True to repair what is safe to repair, such as key permissions or a missing key.</param>
    /// <param name="report">The callback that receives each line as it happens.</param>
    public SetupCheck(McWodConfig cfg, ISshRunner ssh, Func<string, int, CancellationToken, Task<bool>> probe, Func<DuckDnsConfig, CancellationToken, Task<bool>> duck, bool fix, Action<CheckLine> report)
    {
        _cfg = cfg;
        _ssh = ssh;
        _probe = probe;
        _duck = duck;
        _fix = fix;
        _report = report;
    }

    /// <summary>
    /// Creates a check against the real network: SSH key login, TCP probe and DuckDNS update.
    /// </summary>
    /// <param name="cfg">The validated config.</param>
    /// <param name="http">The HTTP client for the DuckDNS update.</param>
    /// <param name="logs">The logger factory.</param>
    /// <param name="fix">True to repair what is safe to repair.</param>
    /// <param name="report">The callback that receives each line as it happens.</param>
    /// <returns>
    /// The check, not run yet.
    /// </returns>
    public static SetupCheck Real(McWodConfig cfg, HttpClient http, ILoggerFactory logs, bool fix, Action<CheckLine> report)
    {
        var s = cfg.Servers[0];
        return new SetupCheck(
            cfg,
            new SshNetRunner(s.Ssh, s.Ip, logs.CreateLogger<SshNetRunner>()),
            (host, port, ct) => PortProbe.IsOpenAsync(host, port, TimeSpan.FromSeconds(2), ct),
            (d, ct) => new DuckDnsUpdater(d, http, TimeProvider.System, logs.CreateLogger<DuckDnsUpdater>()).UpdateAsync(ct),
            fix,
            report);
    }

    /// <summary>
    /// Runs all checks and returns the exit code, which is 1 if any check failed.
    /// </summary>
    /// <param name="ct">The token that cancels the check.</param>
    /// <returns>
    /// A task with the number of FAILs, where 0 means good.
    /// </returns>
    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        var s = _cfg.Servers[0];
        Say(CheckLevel.Section, "Config");
        Say(CheckLevel.Ok, $"server {s.Name} at {s.Ip}, Minecraft port {s.McPort}, container {s.ContainerName}");
        Say(CheckLevel.Info, _cfg.Transfer.Host.Length > 0 ? $"worlds with transfer on send players to {_cfg.Transfer.Host}:{_cfg.Transfer.Port}, the others go through McWOD" : "no transfer host, all traffic goes through McWOD");

        CheckListenPort();
        var keyOk = CheckKey(s);
        CheckWol(s);
        var up = await CheckHostAsync(s, ct).ConfigureAwait(false);
        if (up && keyOk)
        {
            await CheckLoginAsync(ct).ConfigureAwait(false);
        }

        await CheckDuckAsync(ct).ConfigureAwait(false);
        return _fails;
    }

    /// <summary>
    /// Removes control characters (such as ANSI codes) from untrusted server output and caps its length.
    /// </summary>
    /// <param name="text">The raw output.</param>
    /// <returns>
    /// The printable text, at most 200 characters.
    /// </returns>
    internal static string Clean(string text)
    {
        var t = new string(text.Where(c => !char.IsControl(c)).ToArray());
        return t.Length > 200 ? t[..200] + "..." : t;
    }

    private void Say(CheckLevel level, string text)
    {
        if (level == CheckLevel.Fail)
        {
            _fails++;
        }

        _report(new CheckLine(level, text));
    }

    private void CheckListenPort()
    {
        Say(CheckLevel.Section, "Listen port");
        var w = _cfg.Watcher;
        try
        {
            var l = new TcpListener(IPAddress.Parse(w.ListenAddress), w.ListenPort);
            l.Start();
            l.Stop();
            Say(CheckLevel.Ok, $"{w.ListenAddress}:{w.ListenPort} is free");
        }
        catch (SocketException e)
        {
            Say(CheckLevel.Warn, $"cannot bind {w.ListenAddress}:{w.ListenPort}: {e.Message}");
            Say(CheckLevel.Hint, "expected when McWOD already runs");
        }
    }

    private bool CheckKey(ServerConfig s)
    {
        var ssh = s.Ssh;
        Say(CheckLevel.Section, "SSH key");
        var path = SshNetRunner.ResolvePath(ssh.KeyPath, SshKey.DefaultName);
        if (!File.Exists(path) && !_fix)
        {
            Say(CheckLevel.Fail, $"no SSH key at {path}");
            Say(CheckLevel.Hint, "run: mcwod check --fix (makes one), then mcwod setup to install it on the server");
            return false;
        }

        try
        {
            // Ensure makes a missing key and tightens permissions
            if (!_fix && SshKey.OthersCanRead(path))
            {
                Say(CheckLevel.Fail, $"SSH key {path} is readable by other users");
                Say(CheckLevel.Hint, "run: mcwod check --fix (or chmod 600)");
                return false;
            }

            var pub = SshKey.Ensure(path);
            Say(CheckLevel.Ok, $"{path}, {pub.Split(' ')[0]}{(_fix ? " (fixed if needed)" : string.Empty)}");
            Say(CheckLevel.Info, "login key fingerprint " + KnownHosts.Fingerprint(Convert.FromBase64String(pub.Split(' ')[1])));
        }
        catch (SshFailedException e)
        {
            Say(CheckLevel.Fail, e.Message);
            return false;
        }

        CheckHostKeys(ssh, s.Ip);
        return true;
    }

    private void CheckHostKeys(SshConfig ssh, string ip)
    {
        if (ssh.StrictHostKey == "no")
        {
            Say(CheckLevel.Warn, "ssh.strict_host_key is no, any host key is accepted");
            Say(CheckLevel.Hint, "set it to accept-new unless you have a reason not to");
            return;
        }

        var kh = SshNetRunner.ResolvePath(ssh.KnownHosts, "known_hosts");
        Say(CheckLevel.Ok, $"known_hosts at {kh} ({ssh.StrictHostKey})");
        if (!File.Exists(kh))
        {
            Say(CheckLevel.Info, "known_hosts does not exist yet, no server host key confirmed");
            Say(CheckLevel.Hint, "run: mcwod setup");
        }
        else if (KnownHosts.Stored(kh, ip, ssh.Port) is { Count: > 0 } keys)
        {
            foreach (var k in keys)
            {
                Say(CheckLevel.Info, $"stored server host key {k}");
            }
        }
        else
        {
            Say(CheckLevel.Info, $"no host key stored for {ip} yet");
            Say(CheckLevel.Hint, "run: mcwod setup");
        }
    }

    private void CheckWol(ServerConfig s)
    {
        Say(CheckLevel.Section, "Wake-on-LAN");
        try
        {
            Say(CheckLevel.Ok, $"magic packet for {s.Mac} builds ({WakeOnLan.BuildPacket(s.Mac).Length} bytes)");
            Say(CheckLevel.Info, "whether the PC really wakes can only be tried with: mcwod wake (PC asleep)");
        }
        catch (ArgumentException e)
        {
            Say(CheckLevel.Fail, e.Message);
        }
    }

    private async Task<bool> CheckHostAsync(ServerConfig s, CancellationToken ct)
    {
        Say(CheckLevel.Section, "Server PC");

        // no ICMP (needs root), SSH port is open whenever the PC is up
        if (!await _probe(s.Ip, s.Ssh.Port, ct).ConfigureAwait(false))
        {
            Say(CheckLevel.Info, $"{s.Ip} does not answer on SSH, PC asleep or off");
            Say(CheckLevel.Hint, "normal resting state; wake it and run check again to test SSH and docker");
            return false;
        }

        Say(CheckLevel.Ok, $"{s.Ip} answers on SSH");
        var mcUp = await _probe(s.Ip, s.McPort, ct).ConfigureAwait(false);
        Say(mcUp ? CheckLevel.Ok : CheckLevel.Info, $"Minecraft {(mcUp ? "listens on" : "not listening on")} {s.Ip}:{s.McPort}");
        return true;
    }

    private async Task CheckLoginAsync(CancellationToken ct)
    {
        Say(CheckLevel.Section, "SSH login, wrapper, container");
        try
        {
            // restricted key: the wrapper answers "status" with running/stopped
            var r = await _ssh.RunAsync("status", TimeSpan.FromSeconds(20), ct).ConfigureAwait(false);
            if (r.ExitCode == 0 && (r.Output is "running" or "stopped"))
            {
                Say(CheckLevel.Ok, "key login works, wrapper answers");
                Say(CheckLevel.Ok, $"container is {r.Output}");
                return;
            }

            if (r.ExitCode != 0 && r.Output.StartsWith("mcwod: ", StringComparison.Ordinal))
            {
                Say(CheckLevel.Fail, "login works, but " + Clean(r.Output["mcwod: ".Length..]));
                Say(CheckLevel.Hint, $"on the server PC: sudo usermod -aG docker {_cfg.Servers[0].Ssh.User}, then try again");
                return;
            }

            Say(CheckLevel.Fail, $"login works but the wrapper did not answer (exit {r.ExitCode}): {Clean(r.Output)}");
            Say(CheckLevel.Hint, "run: mcwod setup (installs wrapper and restricted key)");
        }
        catch (SshFailedException e)
        {
            Say(CheckLevel.Fail, e.Message);
            Say(CheckLevel.Hint, "key missing on the server or host key changed; run: mcwod setup");
        }
    }

    private async Task CheckDuckAsync(CancellationToken ct)
    {
        Say(CheckLevel.Section, "DuckDNS");
        if (!_cfg.DuckDns.Enabled)
        {
            Say(CheckLevel.Info, "disabled");
            return;
        }

        if (await _duck(_cfg.DuckDns, ct).ConfigureAwait(false))
        {
            Say(CheckLevel.Ok, $"update for {_cfg.DuckDns.Domain}.duckdns.org accepted");
        }
        else
        {
            Say(CheckLevel.Fail, $"update for {_cfg.DuckDns.Domain}.duckdns.org failed");
            Say(CheckLevel.Hint, "check duckdns.domain and duckdns.token");
        }
    }
}
