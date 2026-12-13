using System.Net.Sockets;
using McWod.App.Control;
using McWod.Core.Config;
using McWod.Minecraft.Server;
using McWod.Notify.History;
using McWod.Power.Server;
using McWod.Power.Sleep;
using McWod.Worlds.Admin;
using Microsoft.Extensions.Logging.Abstractions;

namespace McWod.Core.Tests.App.Control;

/// <summary>a control server on a temp socket with fake backend and wrapper, shared by the control tests.</summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public abstract class ControlServerTestBase : IAsyncLifetime
{
    private readonly Task _run;

    protected ControlServerTestBase()
    {
        var time = TimeProvider.System;
        Instance = new ServerInstance(new ServerConfig { Name = "mc" }, Backend, Net, time, new ListLogger<ServerInstance>());
        Tracker = new PlayerTracker(Instance, Backend, time, new ListLogger<PlayerTracker>());
        var sleep = new AutoSleep(Instance, Backend, Tracker, time, new ListLogger<AutoSleep>());
        Admin = new ServerAdmin(Ssh, Backend);
        Control = new ControlServer(Instance, Tracker, sleep, Admin, History, new ListLogger<ControlServer>());
        SocketFile = Path.Combine(Dir, "c.sock");
        _run = Control.RunAsync(SocketFile, Cts.Token);
    }

    private protected FakeNet Net { get; } = new() { Status = new ServerVersion("1.21.4", 769) };

    private protected FakeBackend Backend { get; } = new();

    private protected CancellationTokenSource Cts { get; } = new();

    private protected string Dir { get; } = Path.Combine(Path.GetTempPath(), "mcwod-" + Guid.NewGuid().ToString("N")[..8]);

    private protected ServerInstance Instance { get; }

    private protected PlayerTracker Tracker { get; }

    private protected ControlServerFakeSsh Ssh { get; } = new();

    private protected ServerAdmin Admin { get; }

    private protected HistoryStore History { get; } = new(null, TimeProvider.System, NullLogger<HistoryStore>.Instance);

    private protected ControlServer Control { get; }

    private protected string SocketFile { get; }

    public Task InitializeAsync() => Wait.Until(() => File.Exists(SocketFile), 20, 100);

    public async Task DisposeAsync()
    {
        await Cts.CancelAsync();
        await _run;
        Cts.Dispose();
        Directory.Delete(Dir, true);
    }

    private protected async Task<(Socket S, StreamReader R, StreamWriter W)> Connect()
    {
        var s = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
        await s.ConnectAsync(new UnixDomainSocketEndPoint(SocketFile));
        var ns = new NetworkStream(s, ownsSocket: true);
        return (s, new StreamReader(ns), new StreamWriter(ns) { AutoFlush = true, NewLine = "\n" });
    }
}
