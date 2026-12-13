using McWod.Core.Tests.Remote.Ssh;
using McWod.Remote.Ssh;

namespace McWod.Core.Tests.App.Monitors;

internal sealed class BackupMonitorRunner : FakeSshRunner
{
    private string _reply = string.Empty;
    private string _file = string.Empty;

    public SshResult? CheckReply { get; set; }

    public void Set(bool onlyIfPlayed, DateTimeOffset last, string file = "server-20260101-120000.tar.gz")
    {
        _file = file;
        _reply = $"setting enabled on\nsetting interval-hours 6\nsetting only-if-played {(onlyIfPlayed ? "on" : "off")}\nbackup {file} 1024 {last.ToUnixTimeSeconds()}\n";
    }

    public override SshResult Reply(string command) => command switch
    {
        "backup-check" => CheckReply ?? new SshResult(0, "backup ok " + _file),
        _ => new SshResult(0, _reply),
    };
}
