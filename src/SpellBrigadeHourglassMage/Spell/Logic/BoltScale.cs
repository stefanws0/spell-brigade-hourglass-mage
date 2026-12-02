namespace SpellBrigadeHourglassMage.Spell;

using System;

/// <summary>
/// 0.9.27 (Stefan, option A: FireLightning didn't follow its factor): the per-element factor also applies to Borrowed
/// Time's own bolt hit, before the game removes health and runs the element's effects, so the hit, the burn it lights
/// (a share of the hit) and the chain it starts all scale with it, like the wound's own damage. Pure, tested.
/// </summary>
public static class BoltScale
{
    /// <summary>What the bolt hit's damage is multiplied by: the element's factor for a Horatio's own bolt hit, else 1.</summary>
    public static float HitFactor(bool enabled, bool ownBoltHit, float elementFactor)
    {
        if (!enabled || !ownBoltHit) return 1f;
        if (float.IsNaN(elementFactor) || elementFactor < 0f) return 1f;
        return elementFactor;
    }

    /// <summary>
    /// The factor that keeps a combo's total where it was once the factor covers everything. Before, only the wound's
    /// share <paramref name="woundShare"/> of the total (measured at the old factor) was scaled; the rest wasn't:
    /// total = s T + (1 - s) T, unscaled = s T / old + (1 - s) T, so the new factor is 1 / (s / old + 1 - s).
    /// </summary>
    public static float Rebased(float oldFactor, float woundShare)
    {
        if (oldFactor <= 0f) return oldFactor;
        float s = Math.Max(0f, Math.Min(1f, woundShare));
        return 1f / (s / oldFactor + 1f - s);
    }
}
