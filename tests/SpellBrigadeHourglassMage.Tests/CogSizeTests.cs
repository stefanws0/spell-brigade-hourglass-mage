namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

/// <summary>0.9.23: cogs grow a size step per Borrowed Time hit (1-5), crit more and (with Explosion) burst wider.</summary>
public class CogSizeTests
{
    [Fact]
    public void EveryHitGrowsOneStepUpToTheMax()
    {
        int s = 1;
        for (int i = 0; i < 10; i++) s = CogSize.Grow(s, 5);
        Assert.Equal(5, s);
        Assert.Equal(2, CogSize.Grow(1, 5));
        Assert.Equal(5, CogSize.Max(5, 0, 0, 0));
    }

    [Fact]
    public void BiggerCogsCritMoreAndBurstWider()
    {
        Assert.Equal(0f, CogSize.CritBonus(1, 0.05f), 4);
        Assert.Equal(0.2f, CogSize.CritBonus(5, 0.05f), 4);
        Assert.Equal(1f, CogSize.Radius(1, 1f, 0.4f), 4);
        Assert.Equal(2.6f, CogSize.Radius(5, 1f, 0.4f), 4);
    }

    [Fact]
    public void WoundsGrowLateInTheRun()
    {
        Assert.Equal(1f, CogSize.LevelScale(8, 10, 0.1f), 4);
        Assert.Equal(1f, CogSize.LevelScale(10, 10, 0.1f), 4);
        Assert.Equal(1.6f, CogSize.LevelScale(16, 10, 0.1f), 4);
        Assert.Equal(1.7f, CogSize.LevelScale(68, 10, 0.1f), 4); // capped
    }

    [Fact]
    public void AnExplosionBanksTicksIntoACog()
    {
        Assert.Equal(3, CogSize.BankedTicks(300f, 100f, 10));
        Assert.Equal(1, CogSize.BankedTicks(10f, 100f, 10));
        Assert.Equal(10, CogSize.BankedTicks(5000f, 100f, 10));
        Assert.Equal(1, CogSize.BankedTicks(300f, 0f, 10));
    }

    [Fact]
    public void BiggerCogsTickHarder()
    {
        Assert.Equal(1f, CogSize.TickMultiplier(1, 0.15f), 4);
        Assert.Equal(1.6f, CogSize.TickMultiplier(5, 0.15f), 4);
    }

    [Fact]
    public void TheBonusUsesTheGamesCritScale()
    {
        Assert.Equal(46f, CogSize.AddChance(26f, 0.2f), 3); // percent
        Assert.Equal(0.3f, CogSize.AddChance(0.1f, 0.2f), 4); // fraction
    }

    [Fact]
    public void TheLookGrowsWithTheSize()
    {
        Assert.Equal(0f, CogSize.Fill(1, 5), 4);
        Assert.Equal(0.5f, CogSize.Fill(3, 5), 4);
        Assert.Equal(1f, CogSize.Fill(5, 5), 4);
    }
}
