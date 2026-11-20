using System.Net;
using McWod.Core.Config;
using McWod.Core.Tests;
using McWod.Host.DuckDns;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Host.DuckDns;

public sealed class DuckDnsUpdaterTests
{
    private const string Secret = "tok-secret-123";

    private readonly ListLogger<DuckDnsUpdater> _log = new();
    private readonly DuckDnsConfig _cfg = new() { Enabled = true, Domain = "example", Token = Secret, UpdateIntervalHours = 6 };

    [Fact]
    public async Task OkSendsDomainTokenAndEmptyIp()
    {
        var h = new DuckDnsUpdaterStubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("OK\n") });
        Assert.True(await Make(h).UpdateAsync());
        Assert.Equal($"http://fake.invalid/update?domains=example&token={Secret}&ip=&verbose=true", h.Urls.Single());
        Assert.DoesNotContain(_log.Entries, e => e.Message.Contains(Secret, StringComparison.Ordinal));
    }

    [Fact]
    public async Task KoIsFalseAndTokenNotLogged()
    {
        var h = new DuckDnsUpdaterStubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("KO") });
        Assert.False(await Make(h).UpdateAsync());
        Assert.Contains(_log.Entries, e => e.Message.Contains("KO", StringComparison.Ordinal));
        Assert.DoesNotContain(_log.Entries, e => e.Message.Contains(Secret, StringComparison.Ordinal));
    }

    [Fact]
    public async Task NetworkErrorIsFalseAndTokenScrubbed()
    {
        var h = new DuckDnsUpdaterStubHandler(_ => throw new HttpRequestException("fail http://fake.invalid/update?token=" + Secret));
        Assert.False(await Make(h).UpdateAsync());
        Assert.Single(_log.Entries, e => e.Message.Contains("***", StringComparison.Ordinal));
        Assert.DoesNotContain(_log.Entries, e => e.Message.Contains(Secret, StringComparison.Ordinal));
    }

    [Fact]
    public async Task IpChangeIsAnEventAfterTheFirstAnswer()
    {
        var answers = new Queue<string>(["OK\n1.1.1.1\n\nUPDATED", "OK\n1.1.1.1\n\nNOCHANGE", "OK\n2.2.2.2\n\nUPDATED"]);
        var h = new DuckDnsUpdaterStubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(answers.Dequeue()) });
        var u = Make(h);
        var seen = new List<string?>();
        u.Notable += (_, e) => seen.Add(e.Name + ":" + e.Ip);
        Assert.True(await u.UpdateAsync());
        Assert.True(await u.UpdateAsync());
        Assert.Equal(["dyndns_updated:", "dyndns_updated:"], seen);
        Assert.True(await u.UpdateAsync());
        Assert.Equal(["dyndns_updated:", "dyndns_updated:", "dyndns_updated:", "ip_changed:2.2.2.2"], seen);
    }

    [Fact]
    public async Task FailuresAreEventsWithoutToken()
    {
        var answers = new Queue<Func<HttpResponseMessage>>([
            () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("KO") },
            () => throw new HttpRequestException("x " + Secret)]);
        var u = Make(new DuckDnsUpdaterStubHandler(_ => answers.Dequeue()()));
        var seen = new List<(string, string?)>();
        u.Notable += (_, e) => seen.Add((e.Name, e.Reason));
        Assert.False(await u.UpdateAsync());
        Assert.False(await u.UpdateAsync());
        Assert.Equal([("dyndns_failed", "invalid token or domain"), ("dyndns_failed", "not reachable")], seen);
    }

    [Fact]
    public async Task RunUpdatesNowThenEveryInterval()
    {
        var time = new FakeTimeProvider();
        var h = new DuckDnsUpdaterStubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("OK") });
        using var cts = new CancellationTokenSource();
        var run = new DuckDnsUpdater(_cfg, new HttpClient(h), time, _log, "http://fake.invalid/update").RunAsync(cts.Token);
        await McWod.Core.Tests.Wait.Until(() => h.Urls.Count == 1);
        time.Advance(TimeSpan.FromHours(6));
        await McWod.Core.Tests.Wait.Until(() => h.Urls.Count == 2);
        await cts.CancelAsync();
        await run;
    }

    private DuckDnsUpdater Make(DuckDnsUpdaterStubHandler h) =>
        new(_cfg, new HttpClient(h), new FakeTimeProvider(), _log, "http://fake.invalid/update");
}
