using System.Text;
using McWod.Core.Tests.Host.Install;
using McWod.Host.Update;

namespace McWod.Core.Tests.Host.Update;

[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class UpdaterTests : IDisposable
{
    private const string Api = "http://api.test";
    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-update").FullName;
    private readonly FakeSystem _sys = new() { Root = false };
    private readonly Dictionary<string, byte[]> _files = [];
    private readonly List<HttpRequestMessage> _requests = [];
    private readonly List<string> _said = [];

    public UpdaterTests()
    {
        _sys.Self = Path.Combine(_dir, "mcwod");
        File.WriteAllText(_sys.Self, "old build");
        Release("v1.2.0");
    }

    public void Dispose()
    {
        File.SetUnixFileMode(_dir, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        Directory.Delete(_dir, true);
    }

    [Theory]
    [InlineData("v1.2.0", "1.1.9", true)]
    [InlineData("v1.10.0", "1.9.0", true)]
    [InlineData("v1.2.0", "1.2.0", false)]
    [InlineData("v1.2.0", "1.3.0", false)]
    [InlineData("v1.2.0-rc1", "1.1.0", true)]
    [InlineData("v1.2.0", "garbage", true)]
    [InlineData("nightly", "1.0.0", false)]
    public void ComparesVersions(string tag, string current, bool newer) => Assert.Equal(newer, Updater.IsNewer(tag, current));

    [Fact]
    public async Task CheckGivesNewerVersionWithUserAgent()
    {
        Assert.Equal("1.2.0", await Make("1.1.0").CheckAsync(CancellationToken.None));
        Assert.Null(await Make("1.2.0").CheckAsync(CancellationToken.None));
        Assert.Equal($"{Api}/repos/owner/name/releases/latest", _requests[0].RequestUri!.ToString());
        Assert.NotEmpty(_requests[0].Headers.UserAgent);
    }

    [Fact]
    public async Task RootHandsTheVersionToTheHelper()
    {
        _sys.Root = true;
        Assert.True(await Update("1.1.0"));
        Assert.Equal(["install -d -m 755 /usr/local/lib", "chmod 755 /usr/local/lib/mcwod-helper.sh", "/bin/sh /usr/local/lib/mcwod-helper.sh install", "/bin/sh /usr/local/lib/mcwod-helper.sh update 1.2.0"], _sys.Calls);
        Assert.Contains("\"update \"*)", _sys.Written["/usr/local/lib/mcwod-helper.sh"], StringComparison.Ordinal);

        _sys.Failing = "/bin/sh";
        Assert.False(await Update("1.1.0"));
    }

    [Fact]
    public async Task NotRootSaysSudo()
    {
        Assert.False(await Update("1.1.0"));
        Assert.Contains("Run: sudo " + _sys.Self + " update", _said);
        AssertUntouched();
    }

    [Fact]
    public async Task UpToDateDownloadsNothing()
    {
        Assert.True(await Update("1.2.0"));
        Assert.Single(_requests);
        Assert.Equal("old build", File.ReadAllText(_sys.Self));
    }

    [Fact]
    public async Task NoReleaseIsAClearError()
    {
        _files.Clear();
        Assert.False(await Update("1.1.0"));
        Assert.Contains(_said, s => s.StartsWith("ERROR: Could not find a release", StringComparison.Ordinal));
        AssertUntouched();
    }

    [Fact]
    public async Task BadTagIsNotUsedInAUrl()
    {
        _files[$"{Api}/repos/owner/name/releases/latest"] = Encoding.UTF8.GetBytes("""{"tag_name":"../../x"}""");
        Assert.False(await Update("1.1.0"));
        Assert.Single(_requests);
    }

    [Fact]
    public async Task ContainerOnlyPointsToTheImage()
    {
        _sys.Existing.Add("/.dockerenv");
        Assert.False(await Update("1.1.0"));
        Assert.Contains("docker compose pull", _said[0], StringComparison.Ordinal);
        Assert.Empty(_requests);
        AssertUntouched();
    }

    [Fact]
    public void RecordVersionSeesAChange()
    {
        var f = Path.Combine(_dir, ".mcwod-version");
        Assert.False(Updater.RecordVersion(f, "1.1.0"));
        Assert.False(Updater.RecordVersion(f, "1.1.0"));
        Assert.True(Updater.RecordVersion(f, "1.2.0"));
        Assert.Equal("1.2.0", File.ReadAllText(f).Trim());
    }

    private void AssertUntouched()
    {
        Assert.Equal("old build", File.ReadAllText(_sys.Self));
        Assert.Empty(_sys.Calls);
    }

    private void Release(string tag) =>
        _files[$"{Api}/repos/owner/name/releases/latest"] = Encoding.UTF8.GetBytes($$"""{"tag_name":"{{tag}}","name":"x"}""");

    private Updater Make(string current)
    {
        var env = new Dictionary<string, string> { ["MCWOD_API_BASE"] = Api };
        return new Updater(new HttpClient(new UpdaterStub(_requests, _files)), _sys, "owner/name", current, k => env.GetValueOrDefault(k));
    }

    private Task<bool> Update(string current) => Make(current).UpdateAsync(_said.Add, CancellationToken.None);
}
