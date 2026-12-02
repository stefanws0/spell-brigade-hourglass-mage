namespace SpellBrigadeHourglassMage.Spell;

/// <summary>
/// 0.9.23 (a native FMOD crash right after a pop in round 28): the checks every mod sound passes before it reaches
/// FMOD: a finite position, and at most one sound of a kind per <c>minGap</c> seconds (Chain fan-out and Last Grain's
/// ripple can pop many cogs in one frame). Pure, tested.
/// </summary>
public static class SoundGate
{
    public static bool Finite(float x, float y, float z) =>
        !float.IsNaN(x) && !float.IsNaN(y) && !float.IsNaN(z) && !float.IsInfinity(x) && !float.IsInfinity(y) && !float.IsInfinity(z) &&
        System.Math.Abs(x) < 1e6f && System.Math.Abs(y) < 1e6f && System.Math.Abs(z) < 1e6f;

    /// <summary>True (and <paramref name="last"/> moved to <paramref name="now"/>) when the last sound is at least <paramref name="minGap"/> old.</summary>
    public static bool Allow(ref float last, float now, float minGap)
    {
        if (now - last < minGap && now >= last) return false;
        last = now;
        return true;
    }
}
