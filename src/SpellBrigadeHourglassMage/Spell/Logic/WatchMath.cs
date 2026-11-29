namespace SpellBrigadeHourglassMage.Spell;

using System;

/// <summary>The pocket watch's and the cog bolt's little animations, as plain functions (tested).</summary>
public static class WatchMath
{
    public const float PopTime = 0.2f;
    public const float JumpTime = 0.08f;
    public const float JumpScale = 1.08f;
    public const float WobbleDegrees = 2f;
    public const float WobbleHz = 12f;
    public const float FieldSpin = 220f;      // degrees per second the field's swirl turns
    /// <summary>The vanilla Sawblade's blade spin: its "Rotation" clip turns SawBlade/Blades 360° in 0.8333 s (432°/s).</summary>
    public const float CogSpin = 432f;       // degrees per second (the BoltSpin setting's default)
    public const float SquashTime = 0.08f;
    public const float GearFlight = 0.7f;
    public const float RingTime = 0.25f;
    public const float HitStop = 0.05f;
    public const float MaxStagger = 0.06f;

    private static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;

    /// <summary>The watch appearing: 0 → 1.1 → 1 over 0.2 s (back-ease-out).</summary>
    public static float Pop(float age)
    {
        float t = Clamp01(age / PopTime);
        float s = t - 1f;
        // overshoot tuned so the peak is about 1.1
        return 1f + 2.6f * s * s * s + 1.6f * s * s;
    }

    /// <summary>A banked hit: scale 1.08 for 80 ms (then straight back).</summary>
    public static float Jump(float sinceHit) => sinceHit >= 0f && sinceHit < JumpTime ? JumpScale : 1f;

    /// <summary>The field's one-off brighten after a hit: +60 % fading over 0.15 s.</summary>
    public static float HitFlash(float sinceHit) => sinceHit < 0f ? 0f : 0.6f * Clamp01(1f - sinceHit / 0.15f);

    /// <summary>Lethal wobble: ±2° at 12 Hz (0 when not lethal).</summary>
    public static float Wobble(bool lethal, float now) => lethal ? WobbleDegrees * MathF.Sin(now * WobbleHz * 2f * MathF.PI) : 0f;

    /// <summary>Seconds between tick sounds: 1 s while banking, 0.35 s once lethal (the tick speeds up).</summary>
    public static float TickInterval(bool lethal) => lethal ? 0.35f : 1.0f;

    /// <summary>
    /// The field colour for the bank against the enemy's current health: saturated gold (1, 0.82, 0.30) → a clear orange
    /// (1, 0.40, 0.04) at 50 % → a deep red (0.9, 0.15, 0.08) at lethal. Between 50 % and lethal it only goes half way to red,
    /// so red always means "the burst will kill".
    /// </summary>
    public static (float R, float G, float B) FieldColor(float fill)
    {
        fill = Clamp01(fill);
        (float, float, float) gold = (1f, 0.82f, 0.30f), orange = (1f, 0.40f, 0.04f), red = (0.9f, 0.15f, 0.08f);
        if (fill >= 1f) return red;
        if (fill <= 0.5f) return Lerp(gold, orange, fill / 0.5f);
        return Lerp(orange, red, (fill - 0.5f) / 0.5f * 0.5f);
    }

    /// <summary>
    /// The bank warning when the field has an element's colour (gold > orange > red would clash with Fire): brightness
    /// 1.0 at the pin, 1.4 at 50 %, 1.6 just below lethal; once lethal a fast pulse (8 Hz) and a white-hot core
    /// (<paramref name="fill"/> = bank / current health). Returns the brightness and how far to mix towards white.
    /// </summary>
    public static (float Bright, float White) ElementBank(float fill, float now)
    {
        fill = Clamp01(fill);
        if (fill >= 1f)
        {
            float pulse = 0.5f + 0.5f * MathF.Sin(now * 8f * 2f * MathF.PI);
            return (1.5f + 0.4f * pulse, 0.35f + 0.25f * pulse);
        }

        return (1f + 0.8f * MathF.Min(fill, 0.5f) + 0.4f * MathF.Max(0f, fill - 0.5f), 0f);
    }

    /// <summary>Degrees of the pie's soft edge along the hand (fading out towards the hand).</summary>
    public const float SoftEdge = 10f;

    /// <summary>The burst: the crack glows on the intact case for this long, then the case splits.</summary>
    public const float CrackTime = 0.08f;

    /// <summary>The crack's glow: full at the burst, gone after 0.15 s.</summary>
    public static float Crack(float age) => age < 0f ? 0f : Clamp01(1f - age / 0.15f);

    private static (float, float, float) Lerp((float r, float g, float b) a, (float r, float g, float b) b, float t) =>
        (a.r + (b.r - a.r) * t, a.g + (b.g - a.g) * t, a.b + (b.b - a.b) * t);

    /// <summary>
    /// The cog's rotational smear strength for its spin: 0.4 at a fast 1400°/s, scaled down with the spin (0.12 at the
    /// vanilla 432°/s) and never below 0.05, so a slow cog doesn't wear a blur it wouldn't have.
    /// </summary>
    public static float SmearFade(float spin) => MathF.Max(0.05f, MathF.Min(0.4f, 0.4f * MathF.Abs(spin) / 1400f));

    /// <summary>The cog's launch squash: 1.2 → 1.0 over 80 ms.</summary>
    public static float Squash(float age) => 1f + 0.2f * (1f - Clamp01(age / SquashTime));

    /// <summary>The burst ring: radius from 20 % to 110 % of the splash radius in 0.25 s (ease-out), alpha 1 → 0.</summary>
    public static (float Radius, float Alpha) Ring(float age)
    {
        float u = Clamp01(age / RingTime);
        float e = 1f - (1f - u) * (1f - u) * (1f - u);
        return (0.2f + 0.9f * e, 1f - u);
    }

    /// <summary>
    /// The sprung gear at the burst: an arc up and out over 0.7 s. Returns its offset (sideways, up) in watch radii,
    /// its spin in degrees and its alpha.
    /// </summary>
    public static (float Side, float Up, float Spin, float Alpha) Gear(float age)
    {
        float u = Clamp01(age / GearFlight);
        return (1.6f * u, 3.2f * u - 3.0f * u * u, 900f * u, 1f - u * u);
    }

    /// <summary>
    /// With Last Grain all frozen watches burst together: each waits 0-60 ms by its distance from Horatio
    /// (0 at Horatio, the full 60 ms at the dial's radius), so it reads as a ripple.
    /// </summary>
    public static float Stagger(float distance, float radius) => radius <= 0f ? 0f : MaxStagger * Clamp01(distance / radius);

    /// <summary>Only big bursts shake the camera: bank of at least 2x the enemy's max health.</summary>
    public static bool BigBurst(float bank, float maxHealth) => maxHealth > 0f && bank >= 2f * maxHealth;
}
