namespace SpellBrigadeHourglassMage.Core;

using System;

/// <summary>
/// The brass-and-sepia Last Grain (look "D", Stefan's pick 2026-11-29): its timeline as plain functions of the
/// seconds since activation (<c>t</c>) and the seconds left (<c>rem</c>), so it can be tested.
/// 0-0.30 anticipation (sand drawn in, interior darkens 18 %); 0.30 impact (flash, shockwave, shake); 0.30-0.65 the
/// dial pops in with a back-ease overshoot; a tick every 1 s (hand jumps 30° backwards); the last 1 s is the release
/// (hand races backwards, the dial shrinks into Horatio and fades to 60 %).
/// </summary>
public static class BrassTiming
{
    public const float Impact = 0.30f;
    public const float PopTime = 0.35f;
    public const float SepiaFadeIn = 0.08f;
    public const float TickEvery = 1.0f;
    public const float TickStep = 30f;
    public const float TickEase = 0.25f;
    public const float Release = 1.0f;
    public const float FinalTicks = 3.0f;
    public const float FlashTime = 0.15f;
    public const float ShockTime = 0.4f;

    public static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;

    public static float EaseOut(float t) { t = Clamp01(t); return 1f - (1f - t) * (1f - t) * (1f - t); }

    public static float EaseIn(float t) { t = Clamp01(t); return t * t * t; }

    /// <summary>1 + 2.9(t-1)³ + 1.9(t-1)² (the mockup's curve): 0 → 1 with about 12 % overshoot at t ≈ 0.56.</summary>
    public static float BackOut(float t)
    {
        t = Clamp01(t);
        float s = t - 1f;
        return 1f + 2.9f * s * s * s + 1.9f * s * s;
    }

    /// <summary>0 before the last second, then 0 → 1 over it.</summary>
    public static float ReleaseProgress(float rem) => Clamp01(1f - rem / Release);

    /// <summary>The dial's radius factor: nothing during the anticipation, a back-ease pop, then the ease-in shrink.</summary>
    public static float Scale(float t, float rem)
    {
        if (t < Impact) return 0f;
        float pop = BackOut((t - Impact) / PopTime);
        return Math.Max(0f, pop * (1f - EaseIn(ReleaseProgress(rem))));
    }

    /// <summary>Overall alpha: full, then 1 - 0.4 ease_in(u) during the release.</summary>
    public static float Fade(float rem) => 1f - EaseIn(ReleaseProgress(rem)) * 0.4f;

    /// <summary>Sepia strength factor (0..1, times the configured SepiaStrength): fades in over 0.08 s after the impact.</summary>
    public static float Sepia(float t, float rem) => Clamp01((t - Impact) / SepiaFadeIn) * Fade(rem);

    /// <summary>Extra darkening of the interior: up to 18 % during the anticipation, handed over to the sepia after the impact.</summary>
    public static float Darken(float t)
    {
        if (t < Impact) return 0.18f * EaseOut(t / Impact);
        return 0.18f * (1f - Clamp01((t - Impact) / SepiaFadeIn));
    }

    /// <summary>How many ticks have struck by time t (ticks at Impact + k s, k ≥ 1, none in the release).</summary>
    public static int Ticks(float t, float duration)
    {
        int n = (int)Math.Floor((t - Impact) / TickEvery + 1e-4);
        if (n < 1) return 0;
        int max = Math.Max(0, (int)Math.Floor((duration - Release - Impact) / TickEvery + 1e-4));
        return Math.Min(n, max);
    }

    /// <summary>Seconds since the last tick (∞ before the first).</summary>
    public static float SinceTick(float t, float duration)
    {
        int n = Ticks(t, duration);
        return n == 0 ? float.PositiveInfinity : t - (Impact + n * TickEvery);
    }

    /// <summary>
    /// The hand's angle in degrees, clockwise from 12 (negative = backwards): -30° per tick with a 0.25 s back-ease,
    /// then -720 u² extra during the release.
    /// </summary>
    public static float HandAngle(float t, float rem)
    {
        float duration = t + rem;
        int n = Ticks(t, duration);
        float a = 0f;
        if (n > 0)
        {
            float since = SinceTick(t, duration);
            a = -TickStep * (n - 1) - TickStep * BackOut(since / TickEase);
        }

        float u = ReleaseProgress(rem);
        return a - 720f * u * u;
    }

    /// <summary>Edge alpha bonus after a tick: +0.25, decaying exp(-9 s).</summary>
    public static float EdgePulse(float t, float duration)
    {
        float s = SinceTick(t, duration);
        return float.IsInfinity(s) ? 0f : 0.25f * MathF.Exp(-9f * s);
    }

    /// <summary>The impact flash on the hourglass: 1 → 0 over 0.15 s from the impact.</summary>
    public static float Flash(float t) => t < Impact ? 0f : 1f - Clamp01((t - Impact) / FlashTime);

    /// <summary>The shockwave: radius factor 0.15 → 1.1 (ease-out) and alpha 1 → 0 over 0.4 s from the impact; (0, 0) outside.</summary>
    public static (float Radius, float Alpha) Shock(float t)
    {
        if (t < Impact || t > Impact + ShockTime) return (0f, 0f);
        float u = (t - Impact) / ShockTime;
        return (0.15f + 0.95f * EaseOut(u), 1f - u);
    }

    /// <summary>Sand drawn into the hourglass during the anticipation: 1 while it lasts.</summary>
    public static bool Anticipating(float t) => t < Impact;

    /// <summary>The tick about to strike uses the final-seconds sound in the last 3 s.</summary>
    public static bool FinalTick(float rem) => rem <= FinalTicks + 1e-4f;
}
