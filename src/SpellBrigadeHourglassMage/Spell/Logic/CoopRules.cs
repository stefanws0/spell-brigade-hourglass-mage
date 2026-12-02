namespace SpellBrigadeHourglassMage.Spell;

using System;

/// <summary>0.9.22: the small co-op rules (pure, unit-tested; live co-op is untested).</summary>
public static class CoopRules
{
    /// <summary>
    /// How much of a tick a hit on a wound is worth: a hit by the cog's owner, or by anything that's no player (a
    /// corrupted enemy, a burst), a whole tick; a teammate's hit <paramref name="otherWeight"/> (Wound.OtherPlayerTickWeight).
    /// </summary>
    public static float TickWeight(ulong? player, ulong owner, float otherWeight)
    {
        if (player == null || player.Value == owner) return 1f;
        if (float.IsNaN(otherWeight)) return 1f;
        return Math.Max(0f, Math.Min(1f, otherWeight));
    }

    /// <summary>
    /// Haste's teammate cog (stopgap until a network message exists): only a player whose game runs on this machine can
    /// get the cast speed, so only those are picked; never the caster, never one already hasted.
    /// </summary>
    public static bool HasteTarget(ulong candidate, ulong caster, ulong localClient, bool alreadyHasted) =>
        candidate != caster && candidate == localClient && !alreadyHasted;

    /// <summary>
    /// A client's Horatio: the host may never see his bolt leave (so no cast starts, no +1 cog, no Haste). His first bolt
    /// hit starts one when no cast of his was seen within <paramref name="window"/> seconds.
    /// </summary>
    public static bool CastFromHit(float? lastCastAt, float now, float window) =>
        lastCastAt == null || now - lastCastAt.Value > window;
}
