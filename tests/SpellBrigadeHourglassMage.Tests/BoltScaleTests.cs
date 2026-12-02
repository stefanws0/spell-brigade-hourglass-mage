namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

public class BoltScaleTests
{
    [Fact]
    public void OnlyTheOwnBoltHitScales()
    {
        Assert.Equal(1.5f, BoltScale.HitFactor(true, true, 1.5f), 4);
        Assert.Equal(0.8f, BoltScale.HitFactor(true, true, 0.8f), 4);
        Assert.Equal(1f, BoltScale.HitFactor(true, false, 1.5f), 4); // a wound proc, another spell, a chain bounce
        Assert.Equal(1f, BoltScale.HitFactor(false, true, 1.5f), 4); // switched off
        Assert.Equal(1f, BoltScale.HitFactor(true, true, float.NaN), 4);
        Assert.Equal(1f, BoltScale.HitFactor(true, true, -1f), 4);
    }

    [Fact]
    public void RebasedKeepsTheTotal()
    {
        // all of it was scaled: the factor stays
        Assert.Equal(1.4f, BoltScale.Rebased(1.4f, 1f), 4);
        // none of it was scaled: the old factor did nothing, so the new one is 1
        Assert.Equal(1f, BoltScale.Rebased(0.5f, 0f), 4);
        // half of a total of 100 came from wounds scaled by 0.5: unscaled it is 50 + 100 = 150... per unit:
        // unscaled = 0.5 / 0.5 + 0.5 = 1.5, so a factor of 1/1.5 on everything gives the same total
        Assert.Equal(1f / 1.5f, BoltScale.Rebased(0.5f, 0.5f), 4);
        // a factor of 1 stays 1 at any share
        Assert.Equal(1f, BoltScale.Rebased(1f, 0.3f), 4);
        // shares outside 0-1 are clamped
        Assert.Equal(1.4f, BoltScale.Rebased(1.4f, 3f), 4);
    }

    [Fact]
    public void RebasedFactorTimesUnscaledTotalMatchesTheOldTotal()
    {
        float old = 0.51f, s = 0.11f; // FireLightning in the 0.9.26 rounds
        float total = 1f;                         // measured, wound part s scaled by old
        float unscaled = s * total / old + (1 - s) * total;
        Assert.Equal(total, BoltScale.Rebased(old, s) * unscaled, 4);
    }
}
