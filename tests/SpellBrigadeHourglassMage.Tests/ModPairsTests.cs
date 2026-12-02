namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

/// <summary>0.9.23: the Elements mod's pairs fire both halves on a wound's tick (Lightning + Air = 111).</summary>
public class ModPairsTests
{
    [Fact]
    public void LightningRodIsAirPlusLightning()
    {
        Assert.Equal((103, 3), ModPairs.Halves(111));
        Assert.True(ModPairs.HasLightning(111));
        Assert.False(ModPairs.HasEarth(111));
    }

    [Fact]
    public void EveryModPairHasTwoHalves()
    {
        for (int v = 105; v <= 115; v++) Assert.NotNull(ModPairs.Halves(v));
        Assert.Equal((101, 103), ModPairs.Halves(115));
        Assert.Equal((101, 3), ModPairs.Halves(106));
        Assert.True(ModPairs.HasEarth(106) && ModPairs.HasLightning(106));
    }

    [Fact]
    public void VanillaAndSinglesAreNotModPairs()
    {
        Assert.Null(ModPairs.Halves(3));
        Assert.Null(ModPairs.Halves(101));
        Assert.Null(ModPairs.Halves(104));
        Assert.Null(ModPairs.Halves(116));
        Assert.True(ModPairs.HasLightning(3));
        Assert.True(ModPairs.HasEarth(102));
        Assert.False(ModPairs.HasLightning(110));
    }
}
