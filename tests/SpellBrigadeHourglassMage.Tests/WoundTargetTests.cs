namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

/// <summary>0.9.23: a wound on a target without an Enemy (the spider statues) still finds a hitbox.</summary>
public class WoundTargetTests
{
    private sealed class Hb
    {
        public string Name = "";
    }

    [Fact]
    public void AnEnemysOwnHitboxWins()
    {
        var enemy = new Hb { Name = "enemy" };
        Assert.Same(enemy, WoundTarget.Pick(enemy, new Hb(), new Hb(), new Hb()));
    }

    [Fact]
    public void AStatueWithoutAnEnemyUsesItsOwnHitbox()
    {
        var own = new Hb { Name = "statue" };
        Assert.Same(own, WoundTarget.Pick<Hb>(null, own, new Hb(), new Hb()));
    }

    [Fact]
    public void ThenParentsThenChildrenThenNothing()
    {
        var parent = new Hb();
        var child = new Hb();
        Assert.Same(parent, WoundTarget.Pick<Hb>(null, null, parent, child));
        Assert.Same(child, WoundTarget.Pick<Hb>(null, null, null, child));
        Assert.Null(WoundTarget.Pick<Hb>(null, null, null, null));
    }
}
