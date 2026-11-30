namespace SpellBrigadeHourglassMage.Spell;

using System;

/// <summary>How a wound counts what it pays out.</summary>
public enum WoundMode
{
    /// <summary>A share (Wound.Record) of all the damage the enemy takes.</summary>
    PercentOfDamage,

    /// <summary>Every hit on the enemy adds one tick of the cog's own damage, up to Wound.MaxTicks.</summary>
    HitTicks,
}

/// <summary>Whether a wound also hurts while it's stuck (damage over time), and how that sits with the pop.</summary>
public enum TickFinishMode
{
    /// <summary>Dark ticks stop at half the corruption threshold, Ice ticks only chill.</summary>
    Capped,

    /// <summary>As Capped below 70 % fill; from 70 % Dark ticks may corrupt fully and Ice ticks may freeze (8 %).</summary>
    NearFull,

    /// <summary>No Dark cap; the 8 % Ice freeze from any fill.</summary>
    Always,
}

/// <summary>When the tick procs may finish the job (0.9.10).</summary>
public static class TickFinish
{
    public const float NearFull = 0.7f, FreezeChance = 0.08f;

    public static bool Unlocked(TickFinishMode mode, float fill) => Unlocked(mode, fill, NearFull);

    /// <summary>0.9.21: with the NearFull threshold from the config (Wound.TickNearFullAt).</summary>
    public static bool Unlocked(TickFinishMode mode, float fill, float nearFull) =>
        mode == TickFinishMode.Always || mode == TickFinishMode.NearFull && fill >= nearFull;
}

public enum WoundDotMode
{
    /// <summary>A small hit every DotInterval (DotFraction x the cog's damage) and the full pop (the default).</summary>
    TicksPlusPop,

    /// <summary>The small hits grow with the counted ticks (+20 % per tick); the pop pays half.</summary>
    GrowingTicks,

    /// <summary>Only the growing small hits; no pop payout.</summary>
    TicksOnly,

    /// <summary>No small hits; only the pop (0.8.0-0.8.3).</summary>
    PopOnly,
}

/// <summary>Borrowed Time's tuning (BepInEx sections [BorrowedTime] and [BorrowedTime.Wound]). Plain numbers, so the rules can be tested.</summary>
public sealed class BorrowedTimeSettings
{
    /// <summary>Seconds between casts at base Cast Speed.</summary>
    public float Cooldown = 4f;

    /// <summary>Bolts per cast at base Projectiles.</summary>
    public int Bolts = 1;

    /// <summary>Bolt hit damage as a share of the donor spell's base damage (0.5 = half a basic projectile).</summary>
    public float BoltDamageFactor = 0.5f;

    /// <summary>Seconds a stuck cog records before it pops (at base Lifetime).</summary>
    public float WoundDuration = 3f;

    /// <summary>Share of ALL damage the wounded enemy takes that the cog records.</summary>
    public float WoundRecord = 0.4f;

    /// <summary>The longest a wound can run after extensions (each new cog on it adds a second).</summary>
    public float WoundMaxDuration = 5f;

    /// <summary>Recorded damage (as a share of the enemy's max health) at which the cog is fully grown.</summary>
    public float GrowAtFractionOfMaxHp = 0.5f;

    /// <summary>How the wound counts (default HitTicks, while Stefan decides).</summary>
    public WoundMode Mode = WoundMode.HitTicks;

    /// <summary>HitTicks: the most hits a wound counts.</summary>
    public int MaxTicks = 10;

    public WoundDotMode DotMode = WoundDotMode.TicksPlusPop;
    public float DotFraction = 0.2f;
    public float DotInterval = 0.5f;

    /// <summary>When the wounded enemy dies first, the recording goes to the nearest enemy within this many metres.</summary>
    public float TransferRadius = 3f;
}

/// <summary>The numbers of Borrowed Time, kept free of Unity and the game.</summary>
public static class BorrowedTimeMath
{
    /// <summary>The donor spell's FireRate stat for a given cooldown (the game waits 1 / FireRate seconds between casts).</summary>
    public static float FireRateFor(float cooldownSeconds) => cooldownSeconds <= 0.01f ? 100f : 1f / cooldownSeconds;

    /// <summary>
    /// A base value scaled by how far the spell's stat has moved from its base: e.g. the wound duration with the
    /// Lifetime stat (a +50 % Lifetime upgrade = a 4.5 s wound).
    /// </summary>
    public static float ScaleByStat(float baseValue, float statNow, float statBase)
    {
        if (statBase <= 0f || statNow <= 0f || float.IsNaN(statNow) || float.IsNaN(statBase)) return baseValue;
        return baseValue * (statNow / statBase);
    }

    /// <summary>Progress 0 at the start and 1 at the end of a timer.</summary>
    public static float Progress(float now, float start, float duration)
    {
        if (duration <= 0f) return 1f;
        float p = (now - start) / duration;
        return p < 0f ? 0f : p > 1f ? 1f : p;
    }
}
