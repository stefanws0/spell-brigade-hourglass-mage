namespace SpellBrigadeHourglassMage.Spell;

using System;

/// <summary>
/// 0.9.8: the stuck cog's teeth edge glow, as pure math. <see cref="Outline"/> finds the cog's silhouette (its largest
/// radius per angle bin) from the mesh's own vertices, so the glow band hugs the real teeth; <see cref="Strength"/> is
/// the glow's alpha: subtle fresh, strong nearly full, flickering ±25 % like the vanilla spells' noise.
/// </summary>
public static class CogRim
{
    /// <summary>The largest radius in each of <paramref name="bins"/> angle bins (XY pairs), gaps filled, lightly smoothed.</summary>
    public static float[] Outline(float[] xy, int bins)
    {
        var r = new float[bins];
        for (int i = 0; i + 1 < xy.Length; i += 2)
        {
            float x = xy[i], y = xy[i + 1];
            float a = MathF.Atan2(y, x);
            int b = (int)((a / (2f * MathF.PI) + 1f) % 1f * bins) % bins;
            float d = MathF.Sqrt(x * x + y * y);
            if (d > r[b]) r[b] = d;
        }

        // empty bins (no vertex at that angle): the nearest filled neighbours
        for (int b = 0; b < bins; b++)
            if (r[b] <= 0f)
            {
                float lo = 0f, hi = 0f;
                for (int k = 1; k < bins && (lo <= 0f || hi <= 0f); k++)
                {
                    if (lo <= 0f) lo = r[(b - k + bins) % bins];
                    if (hi <= 0f) hi = r[(b + k) % bins];
                }

                r[b] = Math.Max(lo, hi);
            }

        // a light 3-tap max-preserving smooth: keeps the teeth, drops single-bin spikes
        var s = new float[bins];
        for (int b = 0; b < bins; b++)
        {
            float a0 = r[(b - 1 + bins) % bins], a1 = r[b], a2 = r[(b + 1) % bins];
            s[b] = 0.25f * a0 + 0.5f * a1 + 0.25f * a2;
            s[b] = Math.Max(s[b], Math.Min(a1, Math.Max(a0, a2)));
        }

        return s;
    }

    /// <summary>The edge glow's alpha for a cog at <paramref name="fill"/> with flicker noise <paramref name="noise"/> (0..1).</summary>
    public static float Strength(float fill, float noise)
    {
        float f = fill < 0f ? 0f : fill > 1f ? 1f : fill;
        float baseA = 0.18f + 0.72f * f * f;                        // subtle fresh, strong nearly full
        float flicker = 1f + 0.25f * (2f * Math.Clamp(noise, 0f, 1f) - 1f); // ±25 %
        return Math.Clamp(baseA * flicker, 0f, 1f);
    }
}
