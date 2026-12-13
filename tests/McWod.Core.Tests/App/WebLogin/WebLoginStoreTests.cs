using McWod.App.WebLogin;
using McWod.Core.Config;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.App.WebLogin;

public sealed class WebLoginStoreTests : IDisposable
{
    private readonly string dir = Directory.CreateTempSubdirectory("mcwod-login").FullName;
    private readonly FakeTimeProvider time = new(DateTimeOffset.Parse("2026-12-08T12:00:00Z", System.Globalization.CultureInfo.InvariantCulture));
    private readonly WebLoginStore store;

    public WebLoginStoreTests() => store = new WebLoginStore(Path.Combine(dir, "web-login.json"), time);

    public void Dispose() => Directory.Delete(dir, true);

    [Fact]
    public void NoFileMeansNoPassword()
    {
        Assert.False(store.HasPassword);
        Assert.False(store.CheckPassword("Technoblade"));
        Assert.Null(store.Find("anything"));
    }

    [Fact]
    public void LoginsAndPasswordChangeGoToTheLog()
    {
        var got = new List<string>();
        store.Notable += (_, e) => got.Add(e.Name);
        store.SetPassword("Technoblade never dies");
        store.CheckPassword("wrong one");
        store.StartSession();
        Assert.Equal(["setting_changed", "web_login_failed", "web_login"], got);
    }

    [Fact]
    public void TwoStoresOnOneFileLoseNothing()
    {
        var cli = new WebLoginStore(Path.Combine(dir, "web-login.json"), time);
        var tokens = new string[20];
        Parallel.For(0, tokens.Length, i => tokens[i] = (i % 2 == 0 ? store : cli).StartSession().Token);

        Assert.All(tokens, t => Assert.NotNull(store.Find(t)));
    }

    [Fact]
    public void PasswordIsHashedInAnOwnerOnlyFile()
    {
        store.SetPassword("Technoblade never dies");

        Assert.True(store.HasPassword);
        Assert.True(store.CheckPassword("Technoblade never dies"));
        Assert.False(store.CheckPassword("technoblade never dies"));
        var file = Path.Combine(dir, "web-login.json");
        Assert.DoesNotContain("Technoblade", File.ReadAllText(file), StringComparison.Ordinal);
        Assert.Contains("600000", File.ReadAllText(file), StringComparison.Ordinal);
        if (!OperatingSystem.IsWindows())
        {
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(file));
        }
    }

    [Fact]
    public void SessionLastsThirtyDays()
    {
        var s = store.StartSession();

        Assert.Equal(s.Session.Csrf, store.Find(s.Token)?.Csrf);
        Assert.Null(store.Find(s.Token + "x"));
        Assert.DoesNotContain(s.Token, File.ReadAllText(Path.Combine(dir, "web-login.json")), StringComparison.Ordinal);
        time.Advance(TimeSpan.FromDays(30));
        Assert.Null(store.Find(s.Token));
    }

    [Fact]
    public void UseSlidesTheExpiry()
    {
        var s = store.StartSession();
        time.Advance(TimeSpan.FromDays(20));

        Assert.Equal(time.GetUtcNow() + TimeSpan.FromDays(30), store.Renew(s.Token));
        time.Advance(TimeSpan.FromDays(25));
        Assert.NotNull(store.Find(s.Token));
    }

    [Fact]
    public void UnusedSessionStillEndsAfterThirtyDays()
    {
        var s = store.StartSession();
        time.Advance(TimeSpan.FromDays(30));

        Assert.Null(store.Renew(s.Token));
        Assert.Null(store.Find(s.Token));
    }

    [Fact]
    public void RenewWritesAtMostOncePerDay()
    {
        var s = store.StartSession();
        var file = Path.Combine(dir, "web-login.json");
        time.Advance(TimeSpan.FromHours(23));
        var before = File.ReadAllText(file);

        Assert.Null(store.Renew(s.Token));
        Assert.Equal(before, File.ReadAllText(file));
        time.Advance(TimeSpan.FromHours(2));
        Assert.NotNull(store.Renew(s.Token));
        Assert.Null(store.Renew(s.Token));
    }

    [Fact]
    public void LogoutEndsOnlyThatSession()
    {
        var a = store.StartSession();
        var b = store.StartSession();

        store.EndSession(a.Token);

        Assert.Null(store.Find(a.Token));
        Assert.NotNull(store.Find(b.Token));
    }

    [Fact]
    public void NewPasswordEndsAllOtherSessions()
    {
        var mine = store.StartSession();
        var other = store.StartSession();

        store.SetPassword("GommeHD rocks", mine.Token);

        Assert.NotNull(store.Find(mine.Token));
        Assert.Null(store.Find(other.Token));

        store.SetPassword("Paluten rocks");
        Assert.Null(store.Find(mine.Token));
    }

    [Fact]
    public void OtherStoreOnTheSameFileSeesChanges()
    {
        var s = store.StartSession();

        new WebLoginStore(Path.Combine(dir, "web-login.json"), time).SetPassword("Rotpilz123");

        Assert.Null(store.Find(s.Token));
        Assert.True(store.CheckPassword("Rotpilz123"));
    }

    [Fact]
    public void BrokenFileMeansNoPassword()
    {
        File.WriteAllText(Path.Combine(dir, "web-login.json"), "{ nope");

        Assert.False(store.HasPassword);
    }

    [Theory]
    [InlineData(WebConfig.Lan, true, false, true)]
    [InlineData(WebConfig.Lan, true, true, false)]
    [InlineData(WebConfig.Lan, false, false, false)]
    [InlineData(WebConfig.Localhost, true, false, false)]
    public void LockedOutOnlyWhenTheLanNeedsAPasswordThatIsMissing(string reach, bool require, bool has, bool locked) =>
        Assert.Equal(locked, WebLoginStore.LockedOut(new WebConfig { ReachableFrom = reach, RequirePassword = require }, has));

    [Theory]
    [InlineData(7, false)]
    [InlineData(8, true)]
    [InlineData(256, true)]
    [InlineData(257, false)]
    public void PasswordLength(int length, bool ok) =>
        Assert.Equal(ok, WebLoginStore.PasswordProblem(new string('x', length)) is null);
}
