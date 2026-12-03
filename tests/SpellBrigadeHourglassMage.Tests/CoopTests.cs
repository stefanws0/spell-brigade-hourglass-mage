namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

/// <summary>0.9.22: the co-op rules (live co-op can't be tested here).</summary>
public class CoopTests
{
    [Fact]
    public void OwnerAndNonPlayerHitsAreWholeTicksTeammatesWeighted()
    {
        Assert.Equal(1f, CoopRules.TickWeight(7, 7, 0.5f));
        Assert.Equal(1f, CoopRules.TickWeight(null, 7, 0.5f));
        Assert.Equal(0.5f, CoopRules.TickWeight(3, 7, 0.5f));
        Assert.Equal(1f, CoopRules.TickWeight(3, 7, 4f));
        Assert.Equal(0f, CoopRules.TickWeight(3, 7, -1f));
        Assert.Equal(1f, CoopRules.TickWeight(3, 7, float.NaN));
    }

    [Fact]
    public void TeammateHalfTicksAddUpToWholeOnes()
    {
        var book = new WoundBook<int>();
        var (w, _) = book.Stick(1, 7, 0f, 3f, 5f, 100f, () => 0);
        Assert.False(book.Record(1, 10f, WoundMode.HitTicks, 0.4f, 10, 0.5f));
        Assert.Equal(0, w.Ticks);
        Assert.True(book.Record(1, 10f, WoundMode.HitTicks, 0.4f, 10, 0.5f));
        Assert.Equal(1, w.Ticks);
        Assert.Equal(0f, w.TickCredit, 4);
        // an owner hit after a half: one tick, the half kept
        Assert.False(book.Record(1, 10f, WoundMode.HitTicks, 0.4f, 10, 0.5f));
        Assert.True(book.Record(1, 10f, WoundMode.HitTicks, 0.4f, 10, 1f));
        Assert.Equal(2, w.Ticks);
        Assert.Equal(0.5f, w.TickCredit, 4);
    }

    [Fact]
    public void WeightOneIsTheOldRuleAndTheCapHolds()
    {
        var book = new WoundBook<int>();
        var (w, _) = book.Stick(1, 7, 0f, 3f, 5f, 100f, () => 0);
        for (int i = 0; i < 12; i++) Assert.True(book.Record(1, 10f, WoundMode.HitTicks, 0.4f, 10));
        Assert.Equal(10, w.Ticks);
        // full: a teammate's part tick changes nothing and reports no hit
        Assert.False(book.Record(1, 10f, WoundMode.HitTicks, 0.4f, 10, 0.5f));
        Assert.Equal(10, w.Ticks);
        Assert.False(book.Record(1, 10f, WoundMode.HitTicks, 0.4f, 10, 0f));
        Assert.False(book.Record(2, 10f, WoundMode.HitTicks, 0.4f, 10, 1f));
    }

    [Fact]
    public void PercentModeScalesTheShareByTheWeight()
    {
        var book = new WoundBook<int>();
        var (w, _) = book.Stick(1, 7, 0f, 3f, 5f, 100f, () => 0);
        Assert.True(book.Record(1, 100f, WoundMode.PercentOfDamage, 0.4f, 0, 0.5f));
        Assert.Equal(20f, w.Recorded, 4);
    }

    [Fact]
    public void HastePicksOnlyALocalTeammateNotYetHasted()
    {
        // host (0) is Horatio: the remote client 1 isn't picked, nor the caster himself
        Assert.False(CoopRules.HasteTarget(1, 0, 0, false));
        Assert.False(CoopRules.HasteTarget(0, 0, 0, false));
        // a client's Horatio (1) hastes the host (0), whose game runs here
        Assert.True(CoopRules.HasteTarget(0, 1, 0, false));
        Assert.False(CoopRules.HasteTarget(0, 1, 0, true));
        // 0.9.36: through the game's networked buff a remote teammate qualifies too, never the caster or one hasted
        Assert.True(CoopRules.HasteTarget(2, 0, 0, false, networked: true));
        Assert.False(CoopRules.HasteTarget(0, 0, 0, false, networked: true));
        Assert.False(CoopRules.HasteTarget(2, 0, 0, true, networked: true));
    }

    [Theory]
    [InlineData(1.5f, 3.4f, 3.9f)]  // the old 1.5 s covered no cast
    [InlineData(4.5f, 3.4f, 4.5f)]
    [InlineData(4.5f, 6f, 6.5f)]    // a slower cast still gets one
    public void SoloHasteAlwaysCoversTheNextCast(float configured, float interval, float expected)
    {
        Assert.Equal(expected, CoopRules.HasteSoloSeconds(configured, interval), 3);
    }

    [Fact]
    public void AHitStartsACastOnlyWhenNoneWasSeenJustNow()
    {
        Assert.True(CoopRules.CastFromHit(null, 5f, 2f));
        Assert.False(CoopRules.CastFromHit(4.2f, 5f, 2f));
        Assert.True(CoopRules.CastFromHit(2.5f, 5f, 2f));
    }
}
