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
        s.Update(100, 100, 0);
        Assert.False(s.Update(31, 100, 0.1f));
        Assert.False(s.Update(30, 100, 1)); // a hit, but exactly 30 % is not below
        Assert.Equal(GrainState.Available, s.State);
    }

    [Fact]
    public void AHitBelowTheThresholdOpensTheBubble()
    {
        var s = New();
        s.Update(50, 100, 0);
        Assert.True(s.Update(29, 100, 1));
        Assert.Equal(GrainState.Active, s.State);
    }

    [Fact]
    public void FirstReadingAlreadyLowDoesNotOpen()
    {
        // joining mid-run or spawning already hurt: no hit has been seen yet
        var s = New();
        Assert.False(s.Update(10, 100, 0));
        Assert.Equal(GrainState.Available, s.State);
    }

    [Fact]
    public void FullCycle()
    {
        var s = New();
        s.Update(40, 100, 9);
        Assert.True(s.Update(29, 100, 10));
        Assert.Equal(GrainState.Active, s.State);
        Assert.Equal(4f, s.ActiveRemaining(10), 3);
        Assert.False(s.Update(29, 100, 13.9f));
        Assert.True(s.Update(29, 100, 14f));
        Assert.Equal(GrainState.Cooldown, s.State);
        Assert.Equal(0.5f, s.CooldownFill(36.5f), 3);
        Assert.False(s.Update(5, 100, 58.9f)); // hit during cooldown: nothing
        Assert.True(s.Update(5, 100, 59f));
        Assert.Equal(GrainState.Available, s.State);
    }

    [Fact]
    public void StillLowAfterCooldownDoesNotRetriggerUntilTheNextHit()
    {
        var s = New();
        s.Update(40, 100, 0);
        s.Update(20, 100, 1);       // opens
        s.Update(20, 100, 5);       // closes
        s.Update(20, 100, 50);      // available again, still at 20 %
        Assert.Equal(GrainState.Available, s.State);
        Assert.False(s.Update(20, 100, 60));
        Assert.False(s.Update(25, 100, 61)); // healing is not a hit
        Assert.Equal(GrainState.Available, s.State);
        Assert.True(s.Update(24, 100, 62));  // next hit
        Assert.Equal(GrainState.Active, s.State);
    }

    [Fact]
    public void HealThenHitAboveThresholdDoesNotOpen()
    {
        var s = New();
        s.Update(20, 100, 0);
        s.Update(80, 100, 1);
        Assert.False(s.Update(70, 100, 2));
        Assert.Equal(GrainState.Available, s.State);
    }

    [Fact]
    public void DownedPlayerDoesNotTriggerAndEndsTheBubble()
    {
        var s = New();
        s.Update(10, 100, 0);
        Assert.False(s.Update(0, 100, 0.5f)); // a hit to 0 is "down", not "below threshold"
        s.Update(50, 100, 1);
        s.Update(10, 100, 1.5f);
        Assert.Equal(GrainState.Active, s.State);
        s.Update(0, 100, 2);
        Assert.Equal(GrainState.Cooldown, s.State);
    }

    [Theory]
    [InlineData(float.NaN, 10f, false)]
    [InlineData(10f, 10f, false)]
    [InlineData(10f, 9.9995f, false)]
    [InlineData(10f, 9f, true)]
    [InlineData(10f, 11f, false)]
    public void WasHit(float last, float now, bool hit) => Assert.Equal(hit, LastGrainState.WasHit(last, now));

    [Fact]
    public void ZeroMaxHealthNeverTriggers() => Assert.False(LastGrainState.IsBelowThreshold(0, 0, 0.3f));

    [Fact]
    public void ChangedEventFires()
    {
        var s = New();
        GrainState? last = null;
        s.Changed += x => last = x;
        s.Update(50, 100, 0);
        s.Update(1, 100, 0.1f);
        Assert.Equal(GrainState.Active, last);
    }

    [Fact]
    public void ForceActivateOnlyWhenReady()
    {
        var s = New();
        Assert.True(s.ForceActivate(0));
        Assert.False(s.ForceActivate(1));
    }

    [Fact]
    public void DebugHotkeyIgnoresCooldownAndHealth()
    {
        var s = New();
        Assert.True(s.ForceActivate(0));
        s.Update(100, 100, 10f);                 // bubble over -> cooldown
        Assert.Equal(GrainState.Cooldown, s.State);
        Assert.False(s.ForceActivate(11f));      // the old hotkey path: blocked by the cooldown
        Assert.True(s.DebugActivate(11f));       // the hotkey now: opens anyway, at full health
        Assert.Equal(GrainState.Active, s.State);
        Assert.True(s.DebugActivate(12f));       // pressed again while open: starts over
        Assert.Equal(12f, s.StateStart);
    }

    [Fact]
    public void DialIsThirtyPercentBiggerThanBefore()
    {
        Assert.Equal(LastGrainSettings.OldDefaultRadius * 1.3f, new LastGrainSettings().Radius, 3);
    }

    [Fact]
    public void BubbleLastsFiftyPercentLongerThanBefore()
    {
        Assert.Equal(LastGrainSettings.OldDefaultDuration * 1.5f, new LastGrainSettings().Duration, 3);
        var s = new LastGrainState(new LastGrainSettings { HpThreshold = 0.3f });
        s.DebugActivate(0f);
        Assert.Equal(6f, s.ActiveRemaining(0f), 3);
        s.Update(20f, 100f, 5.9f);
        Assert.Equal(GrainState.Active, s.State);
    }

    [Fact]
    public void DialTimelineStretchesToTheDuration()
    {
        // unfold at the start and the 1 s outro at the end, whatever the duration: nothing ends early at 4 s
        Assert.Equal(1f, DialTiming.UnfoldProgress(0.4f), 3);
        Assert.Equal(0f, DialTiming.OutroProgress(6f - 4f), 3);           // 4 s into a 6 s bubble: still steady
        Assert.True(DialTiming.Fade(4f, 2f) > 0.99f);
        Assert.Equal(0.5f, DialTiming.OutroProgress(0.5f), 3);
        Assert.Equal(0f, DialTiming.Fade(6f, 0f), 3);
        // the hands keep turning backwards through the steady part and speed up only in the outro
        Assert.True(DialTiming.MinuteAngle(4f, 2f) < DialTiming.MinuteAngle(3f, 3f));
    }

    [Fact]
    public void DefaultSlowIsSeventyPercent()
    {
        var d = new LastGrainSettings();
        Assert.Equal(0.7f, d.SlowFactor);
        Assert.Equal(0.3f, d.SpeedMultiplier, 4);
        Assert.Equal(0.01f, new LastGrainSettings { SlowFactor = 2f }.SpeedMultiplier, 4);
    }

    [Theory]
    [InlineData(0f, 0.3f)]    // most enemies
    [InlineData(0.5f, 0.65f)] // elites (Hoarder, SneakyBug, ...)
    [InlineData(0.75f, 0.825f)] // Hydra, Squid, Toad
    public void GameSpeedAfterResistance(float resistance, float speed) =>
        Assert.Equal(speed, LastGrainSettings.EnemySpeed(0.7f, resistance), 3);
}

public class CheatDeathTests
{
    private static SpellBrigadeHourglassMage.Core.CheatDeath New() => new() { Cooldown = 180f, Immunity = 0.5f };

    [Xunit.Fact]
    public void ALethalHitLeavesOneHealthThenTheNextKills()
    {
        var s = New();
        float hit = 1200f;
        Xunit.Assert.Equal(SpellBrigadeHourglassMage.Core.SaveResult.Saved, s.OnDamage(ref hit, 600f, 10f, false));
        Xunit.Assert.Equal(599f, hit);
        // within the immunity: nothing lands
        float again = 500f;
        Xunit.Assert.Equal(SpellBrigadeHourglassMage.Core.SaveResult.Block, s.OnDamage(ref again, 1f, 10.4f, false));
        Xunit.Assert.Equal(0f, again);
        // after it, within the cooldown: the hit kills
        float late = 2f;
        Xunit.Assert.Equal(SpellBrigadeHourglassMage.Core.SaveResult.Pass, s.OnDamage(ref late, 1f, 11f, false));
        Xunit.Assert.Equal(2f, late);
        Xunit.Assert.Equal(0f, s.CooldownFill(10f));
        Xunit.Assert.Equal(0.5f, s.CooldownFill(100f), 3);
        // ready again after 180 s
        float later = 50f;
        Xunit.Assert.Equal(SpellBrigadeHourglassMage.Core.SaveResult.Saved, s.OnDamage(ref later, 20f, 190f, false));
        Xunit.Assert.Equal(19f, later);
        Xunit.Assert.Equal(2, s.Saves);
    }

    [Xunit.Fact]
    public void NonLethalCurseAndOffPassThrough()
    {
        var s = New();
        float small = 100f;
        Xunit.Assert.Equal(SpellBrigadeHourglassMage.Core.SaveResult.Pass, s.OnDamage(ref small, 600f, 1f, false));
        Xunit.Assert.Equal(100f, small);
        Xunit.Assert.Equal(1f, s.CooldownFill(1f)); // unused: ready
        float curse = 600f;
        Xunit.Assert.Equal(SpellBrigadeHourglassMage.Core.SaveResult.Pass, s.OnDamage(ref curse, 600f, 1f, oneHitCurse: true));
        Xunit.Assert.Equal(600f, curse);
        float dead = 10f;
        Xunit.Assert.Equal(SpellBrigadeHourglassMage.Core.SaveResult.Pass, s.OnDamage(ref dead, 0f, 1f, false));
        s.Enabled = false;
        float off = 900f;
        Xunit.Assert.Equal(SpellBrigadeHourglassMage.Core.SaveResult.Pass, s.OnDamage(ref off, 600f, 1f, false));
        Xunit.Assert.Equal(900f, off);
    }

    [Xunit.Fact]
    public void ExactlyLethalAndResetCount()
    {
        var s = New();
        float exact = 600f;
        Xunit.Assert.Equal(SpellBrigadeHourglassMage.Core.SaveResult.Saved, s.OnDamage(ref exact, 600f, 5f, false));
        Xunit.Assert.Equal(599f, exact);
        Xunit.Assert.False(s.Ready(6f));
        s.Reset();
        Xunit.Assert.True(s.Ready(6f));
        Xunit.Assert.False(s.Immune(5.1f));
    }
}
