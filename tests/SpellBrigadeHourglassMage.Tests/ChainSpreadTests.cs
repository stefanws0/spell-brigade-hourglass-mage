namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

/// <summary>0.9.23 (Stefan: cogs should spread): Chain fans out and carries on death; Lightning arcs may plant cogs.</summary>
public class ChainSpreadTests
{
    [Fact]
    public void AFanOfTwoOverTwoBouncesMakesSevenCogs()
    {
        Assert.Equal(7, WoundVariants.ChainCogsPerCast(2, 2));
        Assert.Equal(3, WoundVariants.ChainCogsPerCast(1, 2)); // the old single line
        Assert.Equal(1, WoundVariants.ChainCogsPerCast(2, 0));
    }

    [Fact]
    public void APopBouncesToTheFanUntilTheMaxDepth()
    {
        Assert.Equal(2, WoundVariants.ChainTargets(true, 0, 2, 2));
        Assert.Equal(2, WoundVariants.ChainTargets(true, 1, 2, 2));
        Assert.Equal(0, WoundVariants.ChainTargets(true, 2, 2, 2));
        Assert.Equal(0, WoundVariants.ChainTargets(false, 0, 2, 2));
        Assert.Equal(1, WoundVariants.ChainTargets(true, 0, 2, 0));
    }

    [Fact]
    public void ChainOrOverkillCarriesACogOnDeath()
    {
        Assert.True(WoundVariants.CarriesOnDeath(true, false, false));
        Assert.True(WoundVariants.CarriesOnDeath(false, true, true));
        Assert.False(WoundVariants.CarriesOnDeath(false, true, false));
        Assert.False(WoundVariants.CarriesOnDeath(false, false, true));
    }

    [Fact]
    public void ArcCogsNeverSpreadFurther()
    {
        Assert.True(WoundVariants.ArcPlants(true, false, false));
        Assert.False(WoundVariants.ArcPlants(true, true, false)); // planted by an arc: plants no more
        Assert.False(WoundVariants.ArcPlants(true, false, true)); // already has a cog
        Assert.False(WoundVariants.ArcPlants(false, false, false));
    }

    [Fact]
    public void OnlyAFreshDirectHitSplits()
    {
        Assert.Equal(2, WoundVariants.SplitCount(true, true, 2));
        Assert.Equal(0, WoundVariants.SplitCount(false, true, 2)); // a split cog, Chain bounce or Overkill jump: no split
        Assert.Equal(0, WoundVariants.SplitCount(true, false, 2)); // a cog extending an existing wound: no split
        Assert.Equal(0, WoundVariants.SplitCount(true, true, 0));
    }

    [Fact]
    public void PlusOneSplitAddsAGenerationUpToThree()
    {
        // base: the hit splits into 2, those don't split
        Assert.Equal(2, WoundVariants.Splits(0, true, 2, 0, 3));
        Assert.Equal(0, WoundVariants.Splits(1, true, 2, 0, 3));
        // 1 pick: the split cogs split again, their children don't
        Assert.Equal(2, WoundVariants.Splits(1, true, 2, 1, 3));
        Assert.Equal(0, WoundVariants.Splits(2, true, 2, 1, 3));
        // capped at 3 picks
        Assert.Equal(4, WoundVariants.Generations(5, 3));
        Assert.Equal(0, WoundVariants.Splits(4, true, 2, 5, 3));
        // Chain bounces, Overkill jumps and arc cogs (-1) and an extended wound never split
        Assert.Equal(0, WoundVariants.Splits(-1, true, 2, 3, 3));
        Assert.Equal(0, WoundVariants.Splits(0, false, 2, 3, 3));
    }

    [Fact]
    public void SevenFifteenThirtyOneCogsAHit()
    {
        Assert.Equal(3, WoundVariants.CogsPerHit(2, WoundVariants.Generations(0, 3)));
        Assert.Equal(7, WoundVariants.CogsPerHit(2, WoundVariants.Generations(1, 3)));
        Assert.Equal(15, WoundVariants.CogsPerHit(2, WoundVariants.Generations(2, 3)));
        Assert.Equal(31, WoundVariants.CogsPerHit(2, WoundVariants.Generations(3, 3)));
        Assert.Equal(1, WoundVariants.MaxStacks(WoundVariants.ExtraCog, 3));
        Assert.Equal(1, WoundVariants.MaxStacks(WoundVariants.Chain, 3));
    }

    [Fact]
    public void EachGenerationIsHalfAsStrong()
    {
        Assert.Equal(1f, WoundVariants.SplitScale(0, 0.5f), 4);
        Assert.Equal(0.5f, WoundVariants.SplitScale(1, 0.5f), 4);
        Assert.Equal(0.125f, WoundVariants.SplitScale(3, 0.5f), 4);
    }

    [Fact]
    public void BouncesFallOffAtTheNewRate()
    {
        Assert.Equal(0.6f, WoundVariants.ChainScale(1, 0.6f), 4);
        Assert.Equal(0.36f, WoundVariants.ChainScale(2, 0.6f), 4);
    }
}
