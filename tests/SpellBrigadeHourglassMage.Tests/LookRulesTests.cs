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

public class RecentIdsTests
{
    [Fact]
    public void KeepsTheNewestIdsUpToItsCap()
    {
        var r = new RecentIds(3);
        r.Remember("1"); r.Remember("2"); r.Remember("3");
        Assert.True(r.Contains("1"));
        r.Remember("4");
        Assert.False(r.Contains("1"));
        Assert.True(r.Contains("4"));
        r.Remember("4"); // a repeat doesn't push anything out
        Assert.True(r.Contains("2"));
        Assert.Equal(3, r.Count);
    }
}

public class ChainScoreTests
{
    [Xunit.Fact]
    public void SeekHealthyPrefersMostHealthAndAvoidsDying()
    {
        float Near(float d) => SpellBrigadeHourglassMage.Spell.WoundTarget.ChainScore(false, d, true, 10f, 100f, 0.15f);
        float Hp(float d, float hp, bool enemy = true) => SpellBrigadeHourglassMage.Spell.WoundTarget.ChainScore(true, d, enemy, hp, 100f, 0.15f);
        Xunit.Assert.True(Near(1f) < Near(4f));                 // off: the nearest
        Xunit.Assert.True(Hp(25f, 90f) < Hp(1f, 50f));          // on: the most health
        Xunit.Assert.True(Hp(25f, 20f) < Hp(1f, 10f));          // one under 15 % only last
        Xunit.Assert.True(Hp(25f, 5f) < Hp(1f, 90f, enemy: false)); // enemies before statues
        Xunit.Assert.True(Hp(1f, 50f) < Hp(4f, 50f));          // ties: the nearer
    }
}

public class SplitHomingTests
{
    [Xunit.Fact]
    public void ChildTurnsToTheFreeEnemyNearestItsOwnSide()
    {
        // parent flies +Z; enemies ahead-left (-X) and ahead-right (+X)
        var targets = new[] { (-3f, 3f), (3f, 3f) };
        var left = SpellBrigadeHourglassMage.Spell.SplitHoming.Angle(0f, 1f, 0f, 0f, -45f, targets);
        var right = SpellBrigadeHourglassMage.Spell.SplitHoming.Angle(0f, 1f, 0f, 0f, 45f, targets);
        Xunit.Assert.Equal(-45f, left!.Value, 2);
        Xunit.Assert.Equal(45f, right!.Value, 2);
        // nothing within 90 degrees of its direction: vanilla
        Xunit.Assert.Null(SpellBrigadeHourglassMage.Spell.SplitHoming.Angle(0f, 1f, 0f, 0f, 45f, new[] { (-3f, -3f) }));
        Xunit.Assert.Null(SpellBrigadeHourglassMage.Spell.SplitHoming.Angle(0f, 1f, 0f, 0f, 45f, System.Array.Empty<(float, float)>()));
        // behind-right (135) from a +45 child: 90 off, allowed at the edge
        Xunit.Assert.Equal(90f, SpellBrigadeHourglassMage.Spell.SplitHoming.Angle(0f, 1f, 0f, 0f, 45f, new[] { (3f, 0f) })!.Value, 2);
    }
}
