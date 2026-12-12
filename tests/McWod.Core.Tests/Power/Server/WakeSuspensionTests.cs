using McWod.Core.Events;
using McWod.Power.Server;
using Microsoft.Extensions.Time.Testing;

namespace McWod.Core.Tests.Power.Server;

public sealed class WakeSuspensionTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("mcwod-hold").FullName;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 11, 20, 18, 0, 0, TimeSpan.Zero));
    private readonly List<WebhookEvent> _notes = [];

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void RunsOutByItselfAndSaysSo()
    {
        using var s = Make();
        s.Suspend(TimeSpan.FromMinutes(5));
        Assert.Equal("18:05", s.UntilText());
        _time.Advance(TimeSpan.FromMinutes(4));
        Assert.NotNull(s.Until);
        _time.Advance(TimeSpan.FromMinutes(1));
        Assert.Null(s.Until);
        Assert.Equal(["wake_suspended:18:05", "wake_resumed:"], _notes.Select(e => $"{e.Name}:{e.Until}"));
    }

    [Fact]
    public void ResumeEndsEarlyOnceAndOldTimerStaysQuiet()
    {
        using var s = Make();
        s.Suspend(TimeSpan.FromMinutes(5));
        Assert.True(s.Resume());
        Assert.False(s.Resume());
        _time.Advance(TimeSpan.FromMinutes(6));
        Assert.Equal(2, _notes.Count);
    }

    [Fact]
    public void SecondSuspendReplacesTheFirst()
    {
        using var s = Make();
        s.Suspend(TimeSpan.FromMinutes(5));
        s.Suspend(TimeSpan.FromHours(1));
        _time.Advance(TimeSpan.FromMinutes(6));
        Assert.Equal("19:00", s.UntilText());
        Assert.DoesNotContain(_notes, e => e.Name == "wake_resumed");
    }

    [Fact]
    public void SurvivesRestartButNotExpiry()
    {
        var file = Path.Combine(_dir, "wake-suspend");
        using (var s = Make(file))
        {
            s.Suspend(TimeSpan.FromMinutes(30));
        }

        using var again = Make(file);
        Assert.Equal("18:30", again.UntilText());
        _time.Advance(TimeSpan.FromMinutes(31));
        Assert.Null(again.Until);
        Assert.False(File.Exists(file));

        // expired while McWOD was off: dropped silently
        File.WriteAllText(file, _time.GetUtcNow().AddMinutes(-1).ToString("O"));
        using var stale = Make(file);
        Assert.Null(stale.Until);
        Assert.False(File.Exists(file));
    }

    [Fact]
    public void GarbageFileIsIgnored()
    {
        var file = Path.Combine(_dir, "wake-suspend");
        File.WriteAllText(file, "nonsense");
        using var s = Make(file);
        Assert.Null(s.Until);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1441)]
    public void RejectsOutOfRange(int minutes)
    {
        using var s = Make();
        Assert.Throws<ArgumentOutOfRangeException>(() => s.Suspend(TimeSpan.FromMinutes(minutes)));
    }

    [Theory]
    [InlineData(1, "1 min")]
    [InlineData(30, "30 min")]
    [InlineData(60, "1 h")]
    [InlineData(300, "5 h")]
    public void Labels(int minutes, string label) => Assert.Equal(label, WakeSuspension.Label(minutes));

    private WakeSuspension Make(string? file = null)
    {
        var s = new WakeSuspension(_time, file);
        s.Notable += (_, e) => _notes.Add(e);
        return s;
    }
}
