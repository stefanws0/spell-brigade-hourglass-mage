namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Core;
using Xunit;

public class LastGrainTests
{
    private static LastGrainState New() => new(new LastGrainSettings { HpThreshold = 0.3f, Duration = 4f, Cooldown = 45f });

    [Fact]
    public void StaysAvailableAboveThreshold()
    {
        var s = New();
        Assert.False(s.Update(31, 100, 0));
        Assert.False(s.Update(30, 100, 1)); // exactly 30 % is not below
        Assert.Equal(GrainState.Available, s.State);
    }

    [Fact]
    public void FullCycle()
    {
        var s = New();
        Assert.True(s.Update(29, 100, 10));
        Assert.Equal(GrainState.Active, s.State);
        Assert.Equal(4f, s.ActiveRemaining(10), 3);
        Assert.False(s.Update(29, 100, 13.9f));
        Assert.True(s.Update(29, 100, 14f));
        Assert.Equal(GrainState.Cooldown, s.State);
        Assert.Equal(0.5f, s.CooldownFill(36.5f), 3);
        Assert.False(s.Update(5, 100, 58.9f)); // still cooling down, even at low health
        Assert.True(s.Update(5, 100, 59f));
        Assert.Equal(GrainState.Available, s.State);
        Assert.True(s.Update(5, 100, 59.1f)); // still low: opens again straight away
        Assert.Equal(GrainState.Active, s.State);
    }

    [Fact]
    public void DownedPlayerDoesNotTriggerAndEndsTheBubble()
    {
        var s = New();
        Assert.False(s.Update(0, 100, 0));
        s.Update(10, 100, 1);
        Assert.Equal(GrainState.Active, s.State);
        s.Update(0, 100, 2);
        Assert.Equal(GrainState.Cooldown, s.State);
    }

    [Fact]
    public void ZeroMaxHealthNeverTriggers() => Assert.False(LastGrainState.IsBelowThreshold(0, 0, 0.3f));

    [Fact]
    public void ChangedEventFires()
    {
        var s = New();
        GrainState? last = null;
        s.Changed += x => last = x;
        s.Update(1, 100, 0);
        Assert.Equal(GrainState.Active, last);
    }

    [Fact]
    public void SpeedMultiplierFromSlowFactor()
    {
        Assert.Equal(0.4f, new LastGrainSettings { SlowFactor = 0.6f }.SpeedMultiplier, 4);
        Assert.Equal(0.01f, new LastGrainSettings { SlowFactor = 2f }.SpeedMultiplier, 4);
    }
}
