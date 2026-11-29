namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

public class WatchMathTests
{
    [Fact]
    public void PopsToAbout1Point1ThenSettles()
    {
        Assert.Equal(0f, WatchMath.Pop(0f), 3);
        Assert.Equal(1f, WatchMath.Pop(0.2f), 3);
        float peak = 0f;
        for (int i = 0; i <= 100; i++) peak = System.Math.Max(peak, WatchMath.Pop(0.2f * i / 100f));
        Assert.InRange(peak, 1.07f, 1.13f);
    }

    [Fact]
    public void HitJumpAndFlash()
    {
        Assert.Equal(1.08f, WatchMath.Jump(0.03f));
        Assert.Equal(1f, WatchMath.Jump(0.1f));
        Assert.Equal(0.6f, WatchMath.HitFlash(0f), 3);
        Assert.Equal(0f, WatchMath.HitFlash(0.2f), 3);
    }

    [Fact]
    public void FieldGoesGoldOrangeRed()
    {
        Assert.Equal((1f, 0.82f, 0.30f), WatchMath.FieldColor(0f));
        var half = WatchMath.FieldColor(0.5f);
        Assert.Equal(0.40f, half.G, 3);
        Assert.Equal((0.9f, 0.15f, 0.08f), WatchMath.FieldColor(1f));
        Assert.True(WatchMath.FieldColor(0.9f).G > 0.25f); // not red before it is lethal (red is G 0.15)
        Assert.True(WatchMath.FieldColor(0.5f).G < WatchMath.FieldColor(0f).G - 0.3f); // clearly orange at 50 %
        Assert.Equal(1f, WatchMath.Crack(0f), 3);
        Assert.Equal(0f, WatchMath.Crack(0.2f), 3);
    }

    [Fact]
    public void LethalWobblesAndTicksFaster()
    {
        Assert.Equal(0f, WatchMath.Wobble(false, 0.3f));
        Assert.InRange(WatchMath.Wobble(true, 1f / 48f), 1.99f, 2.01f); // a quarter period at 12 Hz
        Assert.True(WatchMath.TickInterval(true) < WatchMath.TickInterval(false));
    }

    [Fact]
    public void CogSquashRingGearStaggerAndBigBursts()
    {
        Assert.Equal(1.2f, WatchMath.Squash(0f), 3);
        Assert.Equal(1f, WatchMath.Squash(0.08f), 3);
        Assert.Equal((0.2f, 1f), WatchMath.Ring(0f));
        Assert.Equal(1.1f, WatchMath.Ring(WatchMath.RingTime).Radius, 3);
        var g = WatchMath.Gear(0.35f);
        Assert.True(g.Up > 0f && g.Alpha > 0f);
        Assert.Equal(0f, WatchMath.Gear(0.7f).Alpha, 3);
        Assert.Equal(0f, WatchMath.Stagger(0f, 7.8f));
        Assert.Equal(0.06f, WatchMath.Stagger(7.8f, 7.8f), 4);
        Assert.Equal(0.06f, WatchMath.Stagger(20f, 7.8f), 4);
        Assert.True(WatchMath.BigBurst(200f, 100f));
        Assert.False(WatchMath.BigBurst(150f, 100f));
    }
}
