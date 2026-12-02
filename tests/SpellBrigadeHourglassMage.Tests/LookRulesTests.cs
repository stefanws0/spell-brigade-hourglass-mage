namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

public class LookRulesTests
{
    [Fact]
    public void HoratiosHostSpellProjectilesAlwaysGetTheCog()
    {
        // main bolt, split child, burst bolt, or a pooled one that was vanilla before
        Assert.Equal(LookRules.Action.MakeCog, LookRules.Decide(true, true, false));
        Assert.Equal(LookRules.Action.MakeCog, LookRules.Decide(true, true, true));
    }

    [Fact]
    public void PooledCogsGoBackToTheirOwnLook()
    {
        Assert.Equal(LookRules.Action.Restore, LookRules.Decide(true, false, true));  // Reginald's Orb reusing our bolt
        Assert.Equal(LookRules.Action.Restore, LookRules.Decide(false, true, true));  // Horatio's other spell
        Assert.Equal(LookRules.Action.Leave, LookRules.Decide(true, false, false));
        Assert.Equal(LookRules.Action.Leave, LookRules.Decide(false, false, false));
    }

    [Fact]
    public void ShakeGateLetsOneShakeThroughPerGap()
    {
        var g = new ShakeGate(0.6f);
        Assert.True(g.TryShake(10f));
        Assert.False(g.TryShake(10.1f));
        Assert.False(g.TryShake(10.59f));
        Assert.True(g.TryShake(10.6f));
        // 20 pops in one second: 2 shakes
        var h = new ShakeGate(0.6f);
        int n = 0;
        for (int i = 0; i < 20; i++) if (h.TryShake(i * 0.05f)) n++;
        Assert.Equal(2, n);
        Assert.Equal(18, h.Skipped);
    }
}

public class GearScaleTests
{
    [Fact]
    public void AShrunkProjectileHidesTheCogInsteadOfBlowingItUp()
    {
        Assert.Null(GearScale.Local(0.5f, 0f));
        Assert.Null(GearScale.Local(0.5f, 0.0001f)); // was 0.5 / 0.0001 = 5000x: the screen-filling cog
        Assert.Null(GearScale.Local(0.5f, float.NaN));
        Assert.Equal(0.5f, GearScale.Local(0.5f, 1f)!.Value, 4);
        Assert.Equal(1f, GearScale.Local(0.5f, 0.5f)!.Value, 4);
        // the largest local scale it can ever give: world / MinLossy
        Assert.True(GearScale.Local(0.5f, GearScale.MinLossy)!.Value <= 0.5f / GearScale.MinLossy + 1e-4f);
    }

    [Fact]
    public void GuardFlagsHugeOrNearCameraCogs()
    {
        Assert.False(GearScale.Suspicious(1.2f, 20f));
        Assert.True(GearScale.Suspicious(40f, 20f));
        Assert.True(GearScale.Suspicious(1f, 1.5f));
        Assert.True(GearScale.Suspicious(float.NaN, 20f));
    }
}
