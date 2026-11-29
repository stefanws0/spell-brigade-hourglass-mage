namespace SpellBrigadeHourglassMage.Spell;

using System;

/// <summary>Borrowed Time's tuning (BepInEx section [BorrowedTime]). Plain numbers, so the rules can be tested.</summary>
public sealed class BorrowedTimeSettings
{
    /// <summary>Seconds between casts at base Cast Speed.</summary>
    public float Cooldown = 2.5f;

    /// <summary>Bolts per cast at base Projectiles.</summary>
    public int Bolts = 1;

    /// <summary>Bolt hit damage as a share of the donor spell's base damage (0.5 = half a basic projectile).</summary>
    public float BoltDamageFactor = 0.5f;

    /// <summary>Seconds from the pin to the burst at base Lifetime.</summary>
    public float ClockDuration = 3f;

    /// <summary>Share of every damage the clocked enemy takes that goes into the bank.</summary>
    public float BankShare = 0.4f;

    /// <summary>Bank cap as a multiple of the enemy's max health when it was clocked.</summary>
    public float BankCapMultiplier = 5f;

    /// <summary>Share of the bank that enemies near the clocked one take.</summary>
    public float SplashShare = 0.5f;

    /// <summary>Splash radius in metres at base Size.</summary>
    public float SplashRadius = 2.5f;
}

/// <summary>The numbers of Borrowed Time, kept free of Unity and the game.</summary>
public static class BorrowedTimeMath
{
    /// <summary>The donor spell's FireRate stat for a given cooldown (the game waits 1 / FireRate seconds between casts).</summary>
    public static float FireRateFor(float cooldownSeconds) => cooldownSeconds <= 0.01f ? 100f : 1f / cooldownSeconds;

    /// <summary>The most a clock can hold: <paramref name="capMultiplier"/> x the enemy's max health at pin time.</summary>
    public static float Cap(float maxHealthAtPin, float capMultiplier) => Math.Max(0f, maxHealthAtPin) * Math.Max(0f, capMultiplier);

    /// <summary>A bank after banking <paramref name="share"/> of <paramref name="damage"/>, never above <paramref name="cap"/>.</summary>
    public static float AddToBank(float bank, float damage, float share, float cap)
    {
        if (damage <= 0f || share <= 0f || float.IsNaN(damage) || float.IsInfinity(damage)) return Math.Min(bank, cap);
        return Math.Min(cap, bank + damage * share);
    }

    /// <summary>What a splashed enemy takes from a burst.</summary>
    public static float Splash(float bank, float splashShare) => Math.Max(0f, bank) * Math.Max(0f, splashShare);

    /// <summary>
    /// A base value scaled by how far the spell's stat has moved from its base: e.g. the clock duration with the
    /// Lifetime stat (a +50 % Lifetime upgrade = a 4.5 s clock), the splash radius with Size.
    /// </summary>
    public static float ScaleByStat(float baseValue, float statNow, float statBase)
    {
        if (statBase <= 0f || statNow <= 0f || float.IsNaN(statNow) || float.IsNaN(statBase)) return baseValue;
        return baseValue * (statNow / statBase);
    }

    /// <summary>
    /// The clock's fill: how much of the enemy's remaining health the burst would take, 0..1 (full = the burst kills).
    /// </summary>
    public static float Fill(float bank, float currentHealth)
    {
        if (bank <= 0f) return 0f;
        if (currentHealth <= 0f) return 1f;
        return Math.Min(1f, bank / currentHealth);
    }

    /// <summary>The hand's progress round the dial, 0 at the pin and 1 at 12 o'clock (the burst).</summary>
    public static float Progress(float now, float start, float duration)
    {
        if (duration <= 0f) return 1f;
        float p = (now - start) / duration;
        return p < 0f ? 0f : p > 1f ? 1f : p;
    }

    /// <summary>The bank pie's colour band: 0 below 60 % of lethal, 1 from 60 %, 2 once the burst will kill.</summary>
    public static int BankBand(float fill) => fill >= 1f ? 2 : fill > 0.6f ? 1 : 0;
}
