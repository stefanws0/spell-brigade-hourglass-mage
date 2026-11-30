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
    public void BouncesFallOffAtTheNewRate()
    {
        Assert.Equal(0.6f, WoundVariants.ChainScale(1, 0.6f), 4);
        Assert.Equal(0.36f, WoundVariants.ChainScale(2, 0.6f), 4);
    }
}
