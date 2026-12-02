namespace SpellBrigadeHourglassMage.Core;

using System;

public enum SaveResult
{
    /// <summary>The hit goes through unchanged.</summary>
    Pass = 0,

    /// <summary>The hit lands in the short immunity after a save: no damage.</summary>
    Block = 1,

    /// <summary>The hit would have killed: it leaves 1 health instead, the save goes on cooldown.</summary>
    Saved = 2,
}

/// <summary>
/// 0.9.29 (Stefan: a separate cheat-death save): Last Grain's save. A hit that would take the Hourglass Mage to 0
/// health leaves him at 1 instead, opens the bubble at once (even while Last Grain itself is recharging), grants a
/// short immunity, and goes on its own cooldown. The game's one-hit curse is never touched. Pure, tested.
/// </summary>
public sealed class CheatDeath
{
    public bool Enabled = true;
    public float Cooldown = 180f;
    public float Immunity = 0.5f;

    public float LastSave { get; private set; } = float.NegativeInfinity;
    public float ImmuneUntil { get; private set; } = float.NegativeInfinity;
    public int Saves { get; private set; }

    public bool Ready(float now) => Enabled && now - LastSave >= Cooldown;

    public bool Immune(float now) => now < ImmuneUntil;

    /// <summary>
    /// A hit of <paramref name="amount"/> on <paramref name="current"/> health at <paramref name="now"/>. May lower
    /// <paramref name="amount"/> (to 0 while immune, to current - 1 for a save).
    /// </summary>
    public SaveResult OnDamage(ref float amount, float current, float now, bool oneHitCurse)
    {
        if (!Enabled || oneHitCurse || amount <= 0f || current <= 0f) return SaveResult.Pass;
        if (Immune(now))
        {
            amount = 0f;
            return SaveResult.Block;
        }

        if (amount < current || !Ready(now)) return SaveResult.Pass;
        amount = Math.Max(0f, current - 1f);
        LastSave = now;
        ImmuneUntil = now + Math.Max(0f, Immunity);
        Saves++;
        return SaveResult.Saved;
    }

    /// <summary>0..1 progress of the save's cooldown (1 = ready; never used = 1).</summary>
    public float CooldownFill(float now) =>
        float.IsNegativeInfinity(LastSave) || Cooldown <= 0f ? 1f : Math.Clamp((now - LastSave) / Cooldown, 0f, 1f);

    /// <summary>A new run (or a new body): the save is ready again.</summary>
    public void Reset()
    {
        LastSave = float.NegativeInfinity;
        ImmuneUntil = float.NegativeInfinity;
    }
}
