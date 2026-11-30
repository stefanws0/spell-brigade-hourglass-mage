namespace SpellBrigadeHourglassMage.Tests;

using System;
using System.Collections.Generic;
using System.Linq;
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

    private sealed record T(long Key, float X, float Z, float Hp);

    private static List<(T Item, float SqrDistance)> Around(IEnumerable<T> enemies, IEnumerable<T> statues, float range) =>
        WoundTarget.Around(enemies, statues, t => t.Key, t => (t.X, t.Z), t => t.Hp > 0f, 0f, 0f, range).ToList();

    [Fact]
    public void StatuesAreTargetsNextToEnemies()
    {
        var enemy = new T(1, 1f, 0f, 10f);
        var statue = new T(2, 0f, 1.5f, 765f);
        var hits = Around(new[] { enemy }, new[] { statue }, 2f);
        Assert.Equal(2, hits.Count);
        Assert.Contains(hits, h => h.Item == statue && Math.Abs(h.SqrDistance - 2.25f) < 1e-4f);
    }

    [Fact]
    public void OutOfRangeDeadAndDuplicatesAreLeftOut()
    {
        var far = new T(3, 5f, 0f, 10f);
        var dead = new T(4, 0.5f, 0f, 0f);
        var twice = new T(5, 0.2f, 0f, 10f);
        var hits = Around(new[] { far, dead, twice }, new[] { twice }, 2f);
        Assert.Single(hits);
        Assert.Same(twice, hits[0].Item);
    }

    [Fact]
    public void ChainPrefersAnEnemyOverACloserStructure()
    {
        float enemyFar = WoundTarget.Preference(25f, true);  // an enemy 5 m away
        float boxNear = WoundTarget.Preference(1f, false);   // a scroll box 1 m away
        Assert.True(enemyFar < boxNear);
        Assert.True(WoundTarget.Preference(1f, false) < WoundTarget.Preference(4f, false)); // among structures, the nearer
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
