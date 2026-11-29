namespace SpellBrigadeHourglassMage.Core;

using System;

/// <summary>
/// The clock dial's life cycle, shared by both renderers (game-shader dial and fallback): unfold, numerals appearing
/// clockwise, backwards hands that race in the last second, tick pulse, outro fade.
/// </summary>
public static class DialTiming
{
    public const float Unfold = 0.4f;
    public const float Outro = 1.0f;
    public const float MinuteSpeed = 150f; // degrees per second, backwards
    public const float HourSpeed = 40f;

    public static float UnfoldProgress(float elapsed) => Math.Clamp(elapsed / Unfold, 0f, 1f);

    /// <summary>0 until the last second, then up to 1 when the dial closes.</summary>
    public static float OutroProgress(float remaining) => Math.Clamp(1f - remaining / Outro, 0f, 1f);

    /// <summary>Overall visibility: quick fade-in at the start, fade-out over the last second.</summary>
    public static float Fade(float elapsed, float remaining) => (1f - OutroProgress(remaining)) * Math.Clamp(elapsed / 0.08f, 0f, 1f);

    public static float EaseOutBack(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        const float c1 = 1.70158f, c3 = c1 + 1f;
        return 1f + c3 * MathF.Pow(t - 1f, 3) + c1 * MathF.Pow(t - 1f, 2);
    }

    /// <summary>Dial radius: pops out with a small overshoot, shrinks 15 % in the last second.</summary>
    public static float Radius(float radius, float elapsed, float remaining) =>
        radius * Math.Max(0.01f, EaseOutBack(UnfoldProgress(elapsed))) * (1f - 0.15f * OutroProgress(remaining));

    /// <summary>Numeral i (0 = XII, clockwise) fades in during the unfold.</summary>
    public static float NumeralAlpha(int i, float elapsed) => Math.Clamp(UnfoldProgress(elapsed) * 13f - i, 0f, 1f);

    /// <summary>Hand clock: real time, plus the extra turn of the last-second race (speed 1 → 4).</summary>
    public static float HandTime(float elapsed, float remaining)
    {
        float o = OutroProgress(remaining);
        return elapsed + 1.5f * o * o * Outro;
    }

    /// <summary>Unity yaw in degrees (positive = clockwise from above); both hands run backwards.</summary>
    public static float MinuteAngle(float elapsed, float remaining) => -MinuteSpeed * HandTime(elapsed, remaining);

    public static float HourAngle(float elapsed, float remaining) => 180f - HourSpeed * HandTime(elapsed, remaining);

    /// <summary>A short flash when the dial has finished unfolding.</summary>
    public static float TickPulse(float elapsed) => elapsed > Unfold ? MathF.Exp(-(elapsed - Unfold) * 7f) : 0f;
}
