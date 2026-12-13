using McWod.App.Settings;

namespace McWod.Core.Tests.App.Settings;

public class SettingTests
{
    [Fact]
    public void FreshSettingIsUnchanged() => Assert.False(new Setting<bool>("Cracked", false).Changed);

    [Fact]
    public void EditMarksChangedAndBackClears()
    {
        var s = new Setting<string>("MOTD", "Hi") { Value = "Yo" };
        Assert.True(s.Changed);
        s.Value = "Hi";
        Assert.False(s.Changed);
    }

    [Fact]
    public void DescribeUsesOnOffAndInvariantNumbers()
    {
        Assert.Equal("Cracked: off -> on", new Setting<bool>("Cracked", false) { Value = true }.Describe());
        Assert.Equal("Idle: 10 -> 15", new Setting<int>("Idle", 10) { Value = 15 }.Describe());
    }

    [Fact]
    public void NumberStaysInsideLimits()
    {
        var n = new NumberSetting("Idle minutes", 10, 1, 120) { Value = 500 };
        Assert.Equal(120, n.Value);
        n.Value = -3;
        Assert.Equal(1, n.Value);
    }

    [Fact]
    public void ChoiceIgnoresUnknownOption()
    {
        var c = new ChoiceSetting<string>("Mode", "normal", ["easy", "normal", "hard"]) { Value = "insane" };
        Assert.Equal("normal", c.Value);
        c.Value = "hard";
        Assert.True(c.Changed);
    }

    [Fact]
    public void GateLocksWithItsReasonAndBeatsNothingBut()
    {
        var gate = "turn it on";
        var s = new Setting<bool>("Flag", false) { Gate = () => gate };
        Assert.False(s.Enabled);
        Assert.Equal("turn it on", s.Reason);
        gate = null!;
        Assert.True(s.Enabled);
        Assert.Null(s.Reason);
    }

    [Fact]
    public void DependencyLocksWithReason()
    {
        var kick = new Setting<bool>("Kick idle", true);
        var minutes = new NumberSetting("Minutes", 10, 1, 60) { Gate = () => kick.Value ? null : "needs kick on" };
        Assert.True(minutes.Enabled);
        Assert.Null(minutes.Reason);
        kick.Value = false;
        Assert.False(minutes.Enabled);
        Assert.Equal("needs kick on", minutes.Reason);
    }

    [Fact]
    public void LockWhenWinsAndFollowsLiveState()
    {
        string? why = null;
        var s = new Setting<bool>("Type", false) { Gate = () => "needs compose", LockWhen = () => why };
        Assert.Equal("needs compose", s.Reason);
        why = "wait for the change";
        Assert.False(s.Enabled);
        Assert.Equal("wait for the change", s.Reason);
        var free = new Setting<bool>("Type", false) { LockWhen = () => why };
        why = null;
        Assert.True(free.Enabled);
        Assert.Null(free.Reason);
    }

    [Fact]
    public void RiskShowsOnlyForDangerousValue()
    {
        var s = new Setting<bool>("Cracked", false) { RiskyWhen = v => v, RiskText = "anyone can join as anyone" };
        Assert.Null(s.Warning);
        s.Value = true;
        Assert.Equal("anyone can join as anyone", s.Warning);
    }

    [Fact]
    public void TypingIsOnlyAskedForTheValuesThatSayso()
    {
        var s = new Setting<int>("Version", 5) { RiskyWhen = _ => true, RiskText = "risky", TypedWhen = v => v < 5, BackupAdvised = true };
        var m = new SettingsModel { ConfirmWord = "world" };
        m.Add(s);
        s.Value = 6;
        Assert.False(m.RiskNeedsTyping);
        Assert.True(m.RiskNeedsBackup);
        s.Value = 4;
        Assert.True(m.RiskNeedsTyping);
    }

    [Fact]
    public void BackupNoteTellsTheLastBackup()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.Equal(BackupAdvice.Text + "\nLast backup: 2h 0m ago.", BackupAdvice.Note(now.AddHours(-2), now));
        Assert.EndsWith("Last backup: none found.", BackupAdvice.Note(null, now), StringComparison.Ordinal);
    }
}
