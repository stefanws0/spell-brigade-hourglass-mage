namespace SpellBrigadeHourglassMage.Spell;

using System;

/// <summary>
/// Temporal Wound (0.8.0, Stefan's pick): the cog sticks in the enemy, records a share of all the damage it takes, and
/// pops for that as one hit. Its look and timing as plain functions (tested).
/// </summary>
public static class WoundMath
{
    /// <summary>The vanilla Sawblade's blade spin: its "Rotation" clip turns SawBlade/Blades 360° in 0.8333 s.</summary>
    public const float CogSpin = 432f;

    public const float SquashTime = 0.08f;
    public const float PulseTime = 0.08f;
    public const float PulseScale = 1.06f;
    public const float SpinStart = -120f;   // degrees per second, backwards while recording
    public const float SpinFull = -600f;
    public const float GrowTo = 1.6f;
    public const float PopTime = 0.45f;
    public const float PopHeight = 1.2f;
    public const float RingTime = 0.35f;
    public const float RingFrom = 0.3f;     // metres
    public const float RingTo = 1.4f;
    public const float ExtendBy = 1f;
    public const float MaxStagger = 0.06f;

    private static float Clamp01(float x) => x < 0f ? 0f : x > 1f ? 1f : x;

    /// <summary>What a hit of <paramref name="damage"/> adds to the recording (junk and healing add nothing).</summary>
    public static float Record(float recorded, float damage, float share)
    {
        if (damage <= 0f || share <= 0f || float.IsNaN(damage) || float.IsInfinity(damage)) return recorded;
        return recorded + damage * share;
    }

    /// <summary>
    /// The wound's payout by the mode: PercentOfDamage = what it recorded; HitTicks = ticks x the cog's damage x its
    /// Chain scale. The one place the amount is decided.
    /// </summary>
    public static float Payout<T>(Wound<T> w, WoundMode mode) =>
        mode == WoundMode.HitTicks ? w.Ticks * Math.Max(0f, w.TickDamage) * w.Scale : w.Recorded;

    /// <summary>
    /// 0.9.17 (Stefan: the cogs feel weak early): what the pop pays. HitTicks: as <see cref="Payout{T}"/>, but a cog's
    /// first pop (not a Chain bounce) counts at least <paramref name="minTicks"/> ticks. Early in a run only Borrowed
    /// Time hits an enemy, so a cog counted 1-2 ticks and popped for about one bolt; later several spells hit the same
    /// enemies and the pops reach their ticks on their own, so the floor changes little there. The cog's look (its
    /// fill) still follows the real ticks.
    /// </summary>
    /// 0.9.29 (Stefan: each red about x1.3): a Chain bounce's cog counts at least <paramref name="bounceMinTicks"/>
    /// (0 = no floor, as before; its Scale still carries the Falloff).
    public static float PopAmount<T>(Wound<T> w, WoundMode mode, int minTicks, int bounceMinTicks = 0) =>
        mode == WoundMode.HitTicks
            ? Math.Max(w.Ticks, w.Depth == 0 ? minTicks : bounceMinTicks) * Math.Max(0f, w.TickDamage) * w.Scale
            : w.Recorded;

    /// <summary>
    /// 0.9.17: the pop floor at party level <paramref name="level"/>: <paramref name="minTicks"/> up to
    /// <paramref name="fullUntil"/>, fading linearly to 0 at <paramref name="goneAt"/> (rounded), so it lifts the early
    /// game only. A level below 1 (unknown) counts as early.
    /// </summary>
    public static int FloorAt(int minTicks, int level, int fullUntil, int goneAt)
    {
        if (minTicks <= 0 || level <= fullUntil) return Math.Max(0, minTicks);
        if (level >= goneAt || goneAt <= fullUntil) return 0;
        float k = 1f - (float)(level - fullUntil) / (goneAt - fullUntil);
        return (int)Math.Round(minTicks * k, MidpointRounding.AwayFromZero);
    }

    /// <summary>The wound's fill 0..1 for the cog's look, by the mode (HitTicks: ticks / max ticks).</summary>
    public static float Fill<T>(Wound<T> w, WoundMode mode, int maxTicks, float growAt) =>
        mode == WoundMode.HitTicks ? Clamp01((float)w.Ticks / Math.Max(1, maxTicks)) : Fill(w.Recorded, w.MaxHealth, growAt);

    /// <summary>The cog's fill 0..1: the recording against <paramref name="growAt"/> x the enemy's max health.</summary>
    public static float Fill(float recorded, float maxHealth, float growAt)
    {
        float full = Math.Max(1f, maxHealth) * Math.Max(0.01f, growAt);
        return Clamp01(recorded / full);
    }

    /// <summary>Backwards spin in degrees per second: -120 empty, -600 full.</summary>
    public static float Spin(float fill) => SpinStart + (SpinFull - SpinStart) * Clamp01(fill);

    /// <summary>The stuck cog's scale: 1.0 empty, 1.6 full, ease-out.</summary>
    public static float Scale(float fill)
    {
        float t = Clamp01(fill);
        float e = 1f - (1f - t) * (1f - t);
        return 1f + (GrowTo - 1f) * e;
    }

    /// <summary>One damage-over-time hit while the cog is stuck (0 for PopOnly).</summary>
    public static float DotDamage(WoundDotMode mode, float cogDamage, float fraction, int ticks) => mode switch
    {
        WoundDotMode.PopOnly => 0f,
        WoundDotMode.TicksPlusPop => Math.Max(0f, cogDamage) * fraction,
        _ => Math.Max(0f, cogDamage) * fraction * (1f + 0.2f * Math.Max(0, ticks)),
    };

    /// <summary>How much of the pop's payout is paid in this mode.</summary>
    public static float PopShare(WoundDotMode mode) => mode switch
    {
        WoundDotMode.GrowingTicks => 0.5f,
        WoundDotMode.TicksOnly => 0f,
        _ => 1f,
    };

    /// <summary>From this fill up the cog is "about to pop": full backwards spin and a pulsing halo.</summary>
    public const float AboutToPop = 0.7f;

    /// <summary>The cog's diameter for its fill: <paramref name="min"/> fresh, <paramref name="max"/> at the most ticks.</summary>
    public static float Size(float fill, float min, float max) => min + (max - min) * Clamp01(fill);

    /// <summary>The backwards spin: up to full speed at <see cref="AboutToPop"/>.</summary>
    public static float SpinFor(float fill) => Spin(fill >= AboutToPop ? 1f : fill / AboutToPop);

    /// <summary>The "about to pop" halo's alpha: 0 below 70 %, then pulsing at 4 Hz.</summary>
    public static float Halo(float fill, float now) =>
        fill < AboutToPop ? 0f : 0.55f + 0.35f * MathF.Sin(now * 4f * 2f * MathF.PI);

    /// <summary>The field's brightness: x1.0 empty, x1.8 full (the colour itself stays at or below 1: no clipping).</summary>
    public static float Emission(float fill) => 1f + 0.8f * Clamp01(fill);

    /// <summary>A recorded hit pulses the cog: +6 % for 80 ms.</summary>
    public static float Pulse(float sinceHit) => sinceHit >= 0f && sinceHit < PulseTime ? PulseScale : 1f;

    /// <summary>The thrown cog's launch squash: 1.2 -> 1.0 over 80 ms.</summary>
    public static float Squash(float age) => 1f + 0.2f * (1f - Clamp01(age / SquashTime));

    /// <summary>The thrown cog's rotational smear for its spin: 0.4 at 1400°/s, 0.12 at the vanilla 432°/s, never under 0.05.</summary>
    public static float SmearFade(float spin) => MathF.Max(0.05f, MathF.Min(0.4f, 0.4f * MathF.Abs(spin) / 1400f));

    /// <summary>A new cog on an already wounded enemy: +1 s, never past <paramref name="max"/>.</summary>
    public static float Extend(float duration, float max) => Math.Max(duration, Math.Min(max, duration + ExtendBy));

    /// <summary>The pop: the cog flies up 1.2 m in a 0.45 s arc and fades. Returns height, sideways drift, alpha.</summary>
    public static (float Up, float Side, float Alpha) Pop(float age)
    {
        float u = Clamp01(age / PopTime);
        float up = PopHeight * (2f * u - u * u); // decelerating rise
        return (up, 0.35f * u, 1f - u * u);
    }

    /// <summary>The pop ring: radius 0.3 -> 1.4 m in 0.35 s (ease-out), alpha 1 -> 0.</summary>
    public static (float Radius, float Alpha) Ring(float age)
    {
        float u = Clamp01(age / RingTime);
        float e = 1f - (1f - u) * (1f - u) * (1f - u);
        return (RingFrom + (RingTo - RingFrom) * e, 1f - u);
    }

    /// <summary>When Last Grain ends, frozen wounds pop 0-60 ms apart by their distance from its centre (the ripple).</summary>
    public static float Stagger(float distance, float radius) => radius <= 0f ? 0f : MaxStagger * Clamp01(distance / radius);
}
