using McWod.Host.Install;

namespace McWod.Core.Tests.Host.Install;

public sealed class InstallerTests
{
    private readonly FakeSystem _sys = new();
    private readonly List<string> _said = [];

    [Fact]
    public void UnitRunsTheWatcher()
    {
        Assert.Contains("ExecStart=/opt/mcwod/mcwod run", Installer.UnitText(), StringComparison.Ordinal);
    }

    [Fact]
    public void NotRootIsRefusedWithoutTouchingAnything()
    {
        _sys.Root = false;
        Assert.Equal(1, Run(i => i.Install()));
        Assert.Equal(1, Run(i => i.Uninstall()));
        Assert.Empty(_sys.Calls);
        Assert.Empty(_sys.Written);
        Assert.Contains("root", _said[0], StringComparison.Ordinal);
    }

    [Fact]
    public void NoSystemdIsRefused()
    {
        _sys.Existing.Remove("/run/systemd/system");
        Assert.Equal(1, Run(i => i.Install()));
        Assert.Contains("systemd", _said[0], StringComparison.Ordinal);
        Assert.Empty(_sys.Calls);
    }

    [Fact]
    public void InstallWithoutConfigCopiesBinaryMakesUserAndDoesNotStart()
    {
        _sys.Missing.Add("getent");
        Assert.Equal(0, Run(i => i.Install()));
        Assert.Contains("install -m 755 /tmp/dl/mcwod /opt/mcwod/mcwod", _sys.Calls);
        Assert.Contains(_sys.Calls, c => c.StartsWith("useradd --system", StringComparison.Ordinal));
        Assert.Contains("install -d -m 700 -o mcwod -g mcwod /var/lib/mcwod", _sys.Calls);
        Assert.Equal(Installer.UnitText(), _sys.Written[Installer.ServiceFile]);
        Assert.Contains("systemctl daemon-reload", _sys.Calls);
        Assert.DoesNotContain(_sys.Calls, c => c.StartsWith("systemctl enable", StringComparison.Ordinal) || c.StartsWith("systemctl restart", StringComparison.Ordinal));
        Assert.Contains(_said, s => s.Contains("setup", StringComparison.Ordinal));
    }

    [Fact]
    public void SetupFollowsSkipsTheHint()
    {
        Assert.Equal(0, Run(i => i.Install(setupFollows: true)));
        Assert.DoesNotContain(_said, s => s.Contains("no config yet", StringComparison.Ordinal));
        Assert.DoesNotContain(_sys.Calls, c => c.StartsWith("systemctl enable", StringComparison.Ordinal));
    }

    [Fact]
    public void InstallWithConfigLocksItAndRestarts()
    {
        _sys.Existing.Add("/var/lib/mcwod/config.yml");
        Assert.Equal(0, Run(i => i.Install()));
        Assert.DoesNotContain(_sys.Calls, c => c.StartsWith("useradd", StringComparison.Ordinal));
        Assert.Contains("chown mcwod:mcwod /var/lib/mcwod/config.yml", _sys.Calls);
        Assert.Contains("chmod 600 /var/lib/mcwod/config.yml", _sys.Calls);
        Assert.Contains("systemctl enable mcwod", _sys.Calls);
        Assert.Contains("systemctl restart mcwod", _sys.Calls);
    }

    [Fact]
    public void InstalledCopyIsNotCopiedOntoItself()
    {
        _sys.Self = "/opt/mcwod/mcwod";
        Assert.Equal(0, Run(i => i.Install()));
        Assert.DoesNotContain(_sys.Calls, c => c.StartsWith("install -m 755", StringComparison.Ordinal));
    }

    [Fact]
    public void FailedStepStopsWithExit1()
    {
        _sys.Failing = "install -d -m 755";
        Assert.Equal(1, Run(i => i.Install()));
        Assert.DoesNotContain(_sys.Calls, c => c.StartsWith("useradd", StringComparison.Ordinal));
    }

    [Fact]
    public void InstallBringsTheHelper()
    {
        Assert.Equal(0, Run(i => i.Install()));
        Assert.StartsWith("#!/bin/sh", _sys.Written[Installer.HelperScript], StringComparison.Ordinal);
        Assert.Contains("/bin/sh /usr/local/lib/mcwod-helper.sh install", _sys.Calls);
    }

    [Fact]
    public void UninstallIsDoneByTheHelper()
    {
        Assert.Equal(0, Run(i => i.Uninstall()));
        Assert.Equal("/bin/sh /usr/local/lib/mcwod-helper.sh uninstall", _sys.Calls[^1]);
        _sys.Failing = _sys.Calls[^1];
        Assert.Equal(1, Run(i => i.Uninstall()));
    }

    [Fact]
    public void InstallLinksMcwodIntoPath()
    {
        Assert.Equal(0, Run(i => i.Install()));
        Assert.Contains("ln -s /opt/mcwod/mcwod /usr/local/bin/mcwod", _sys.Calls);
    }

    [Fact]
    public void InstallNeverOverwritesForeignFileAtLinkPath()
    {
        _sys.Existing.Add("/usr/local/bin/mcwod");
        Assert.Equal(0, Run(i => i.Install()));
        Assert.DoesNotContain(_sys.Calls, c => c.StartsWith("ln ", StringComparison.Ordinal));
        Assert.Contains(_said, s => s.Contains("left alone", StringComparison.Ordinal));
    }

    [Fact]
    public void InstallKeepsOurOwnLink()
    {
        _sys.Links["/usr/local/bin/mcwod"] = "/opt/mcwod/mcwod";
        Run(i => i.Install());
        Assert.DoesNotContain(_sys.Calls, c => c.StartsWith("ln ", StringComparison.Ordinal));
    }

    private int Run(Func<Installer, int> act) => act(new Installer(_sys, _said.Add));
}
