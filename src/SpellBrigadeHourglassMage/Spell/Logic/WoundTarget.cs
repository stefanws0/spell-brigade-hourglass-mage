namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;

/// <summary>
/// 0.9.23 (Stefan: cogs did nothing on the spider statue objectives): what a wound hits through. A statue
/// (PetrifiedEnemy) has an EnemyHealthContainer, a Hitbox and a SpellTarget but no Enemy component, so the hitbox
/// came only from the Enemy and the small hits and the pop were silently dropped. The hitbox is now the Enemy's, else
/// the one on the health container's object, its parents, then its children.
/// </summary>
public static class WoundTarget
{
    /// <summary>0.9.23: Chain, Overkill and the transfer go to an enemy before a statue or structure in range.</summary>
    public static float Preference(float sqrDistance, bool isEnemy) => isEnemy ? sqrDistance : sqrDistance + 10000f;

    public static T? Pick<T>(T? fromEnemy, T? onObject, T? inParent, T? inChildren) where T : class =>
        fromEnemy ?? onObject ?? inParent ?? inChildren;

    /// <summary>
    /// The targets around a point: the enemies, then the statues (objective pieces with health but no Enemy), each once
    /// (by <paramref name="key"/>), those with health left and within <paramref name="range"/> on the ground plane.
    /// </summary>
    public static IEnumerable<(T Item, float SqrDistance)> Around<T>(IEnumerable<T> enemies, IEnumerable<T> statues, Func<T, long> key,
        Func<T, (float X, float Z)> position, Func<T, bool> alive, float atX, float atZ, float range)
    {
        var seen = new HashSet<long>();
        float r2 = range * range;
        foreach (var list in new[] { enemies, statues })
        foreach (var t in list)
        {
            if (t == null || !alive(t) || !seen.Add(key(t))) continue;
            var (x, z) = position(t);
            float d = (x - atX) * (x - atX) + (z - atZ) * (z - atZ);
            if (d <= r2) yield return (t, d);
        }
    }
}
