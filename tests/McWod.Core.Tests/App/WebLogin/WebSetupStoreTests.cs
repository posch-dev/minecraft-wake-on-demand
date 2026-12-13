using System.Net;
using System.Net.Sockets;
using McWod.App.WebLogin;
using McWod.Core.Config;
using McWod.Core.Tests;

namespace McWod.Core.Tests.App.WebLogin;

[Collection(SerialTests.Name)]
public sealed class WebSetupStoreTests : IDisposable
{
    private readonly string dir = Directory.CreateTempSubdirectory("mcwod-setup").FullName;
    private readonly WebSetupStore store;

    public WebSetupStoreTests() => store = new WebSetupStore(WebSetupStore.PathNextTo(Path.Combine(dir, "config.yml")));

    private string Config => Path.Combine(dir, "config.yml");

    public void Dispose() => Directory.Delete(dir, true);

    [Fact]
    public void TokenIsShortAndHasNoLookAlikes()
    {
        for (var i = 0; i < 200; i++)
        {
            Assert.Matches("^[A-HJ-NP-Z2-9]{4}-[A-HJ-NP-Z2-9]{4}$", store.Start(28565).Token);
        }
    }

    [Fact]
    public void FileIsOwnerOnlyNextToTheConfig()
    {
        store.Start(28565);

        Assert.Equal(28565, store.Read()!.Port);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(dir, "web-setup.json")));
        }
    }

    [Fact]
    public void CheckIgnoresCaseSpacesAndDash()
    {
        var t = store.Start(28565).Token;

        Assert.True(store.Check(t));
        Assert.True(store.Check(" " + t.Replace("-", " ", StringComparison.Ordinal).ToLowerInvariant() + " "));
        Assert.False(store.Check(t[..^1] + (t[^1] == 'A' ? 'B' : 'A')));
        Assert.False(store.Check(string.Empty));
        Assert.False(store.Check(null));
    }

    [Fact]
    public void NewTokenEndsTheOldOne()
    {
        var old = store.Start(28565).Token;
        var now = store.Start(28565).Token;

        Assert.NotEqual(old, now);
        Assert.False(store.Check(old));
    }

    [Fact]
    public void NoSetupFileNoTokenFits()
    {
        Assert.Null(store.Read());
        Assert.False(store.Check("ABCD-EFGH"));
    }

    [Fact]
    public void ActiveWithoutConfigOrWhenSetupIsNewer()
    {
        Assert.True(store.Active(Config));

        File.WriteAllText(Config, "x: y");
        Assert.False(store.Active(Config));

        store.Start(28565);
        File.SetLastWriteTimeUtc(Config, DateTime.UtcNow.AddMinutes(-1));
        Assert.True(store.Active(Config));

        File.SetLastWriteTimeUtc(Config, DateTime.UtcNow.AddMinutes(1));
        Assert.False(store.Active(Config));
    }

    [Fact]
    public void EndRemovesTheFile()
    {
        store.Start(28565);
        store.End();

        Assert.Null(store.Read());
    }

    [Theory]
    [InlineData(80)]
    [InlineData(1023)]
    [InlineData(65536)]
    public void PortOutOfRangeIsRefused(int port) =>
        Assert.Equal("Pick a port from 1024 to 65535.", WebSetupStore.PortProblem(port));

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("80")]
    [InlineData("70000")]
    public void TypedNonsenseIsRefused(string text) =>
        Assert.StartsWith("Pick a port from 1024", WebSetupStore.PortProblem(text));

    [Fact]
    public void ProgressIsKeptWithoutSecretsAndDroppedWithANewToken()
    {
        Assert.False(store.SaveProgress(Config, new SetupProgress()));
        store.Start(31000);

        Assert.True(store.SaveProgress(Config, new SetupProgress { Step = 3, SignedIn = "192.168.1.50 me", Draft = { Ip = "192.168.1.50", SshUser = "me" } }));

        var p = store.Read()!.Progress!;
        Assert.Equal(3, p.Step);
        Assert.Equal("192.168.1.50", p.Draft.Ip);
        Assert.DoesNotContain("password", File.ReadAllText(WebSetupStore.PathNextTo(Config)), StringComparison.OrdinalIgnoreCase);
        store.Start(31000);
        Assert.Null(store.Read()!.Progress);
    }

    [Fact]
    public void NoProgressOnceTheConfigIsWritten()
    {
        store.Start(31000);
        Assert.True(store.SaveProgress(Config, new SetupProgress { Step = 4 }));
        new ConfigDraft { Ip = "192.168.1.50", Mac = "aa:bb:cc:dd:ee:ff", SshUser = "me" }.Save(Config);

        // 2nd device still typing
        Assert.False(store.SaveProgress(Config, new SetupProgress { Step = 5 }));
        Assert.Equal(4, store.Read()!.Progress!.Step);
        Assert.False(store.Active(Config));
    }

    [Fact]
    public void TypedPortIsTrimmedAndChecked()
    {
        var l = new TcpListener(IPAddress.Any, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        try
        {
            Assert.Contains("in use", WebSetupStore.PortProblem($" {port} "));
        }
        finally
        {
            l.Stop();
        }

        Assert.Null(WebSetupStore.PortProblem($" {port} "));
    }

    [Fact]
    public void BusyPortIsRefusedFreeIsTaken()
    {
        var l = new TcpListener(IPAddress.Any, 0);
        l.Start();
        var port = ((IPEndPoint)l.LocalEndpoint).Port;
        try
        {
            Assert.Equal($"Port {port} is in use. Pick another one with --port.", WebSetupStore.PortProblem(port));
        }
        finally
        {
            l.Stop();
        }

        Assert.Null(WebSetupStore.PortProblem(port));
    }
}
