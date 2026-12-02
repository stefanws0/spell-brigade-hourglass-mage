namespace SpellBrigadeHourglassMage.Spell;

using System;

/// <summary>
/// 0.9.8: the stuck cog's teeth edge glow, as pure math. <see cref="Outline"/> finds the cog's silhouette (its largest
/// radius per angle bin) from the mesh's own vertices, so the glow band hugs the real teeth; <see cref="Strength"/> is
/// the glow's alpha: subtle fresh, strong nearly full, flickering ±40 % (0.9.16; was ±25 %, too faint to see).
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

    /// <summary>
    /// 0.9.17 (Stefan: the edge only on the teeth's outer faces, not in the gaps between them): which outline bins are a
    /// tooth's top land. A bin is a tip when its radius is above <see cref="TipCut"/> of the way from the root (the
    /// smallest radius) to the tips (the largest); the tips then grow by <paramref name="grow"/> bins each side, so the
    /// band wraps a little round the tooth's outer corners. A cog without teeth (radii within 0.05) is all tip.
    /// </summary>
    public static bool[] Tips(float[] r, int grow = 1)
    {
        int n = r.Length;
        var tip = new bool[n];
        if (n == 0) return tip;
        float lo = float.MaxValue, hi = 0f;
        foreach (var x in r)
        {
            lo = Math.Min(lo, x);
            hi = Math.Max(hi, x);
        }

        if (hi - lo < 0.05f)
        {
            for (int b = 0; b < n; b++) tip[b] = true;
            return tip;
        }

        float cut = lo + TipCut * (hi - lo);
        var core = new bool[n];
        for (int b = 0; b < n; b++) core[b] = r[b] >= cut;
        for (int b = 0; b < n; b++)
        {
            if (!core[b]) continue;
            for (int k = -grow; k <= grow; k++) tip[((b + k) % n + n) % n] = true;
        }

        return tip;
    }

    /// <summary>How far from the root to the tip radius a bin must reach to count as a tooth tip.</summary>
    public const float TipCut = 0.6f;

    /// <summary>The edge glow's alpha for a cog at <paramref name="fill"/> with flicker noise <paramref name="noise"/> (0..1).</summary>
    public static float Strength(float fill, float noise)
    {
        float f = fill < 0f ? 0f : fill > 1f ? 1f : fill;
        float baseA = 0.85f + 0.15f * f * f; // 0.9.17 round 2: nearly full from fresh (the buzzsaw's teeth always glow; the thrown cog read dim)
        return Math.Clamp(baseA, 0f, 1f) * Dim(noise);
    }

    /// <summary>
    /// 0.9.17 round 1 (a +-40 % swing on a full edge clipped at white, so nothing showed): the flicker DIMS the edge,
    /// from 1 down to 1 - <see cref="RimDim"/>, on stretched Perlin noise; a dimmer edge always reads.
    /// </summary>
    public static float Dim(float noise)
    {
        float n = Math.Clamp((Math.Clamp(noise, 0f, 1f) - 0.5f) * 2.5f, -1f, 1f);
        return 1f - RimDim * (0.5f + 0.5f * n);
    }

    /// <summary>How far the edge flicker dims it at most.</summary>
    public const float RimDim = 0.8f; // round 8: dimming to half didn't show in 0.12 s frames

    /// <summary>
    /// 0.9.16 (0.9.13 review: the flicker measured under 3 %): Perlin noise sits mostly in 0.3..0.7, so it is stretched
    /// 2.5x round 0.5 (clamped) before the +-<paramref name="amount"/> swing; the swing then really reaches its ends.
    /// </summary>
    public static float Flicker(float noise, float amount)
    {
        float n = Math.Clamp((Math.Clamp(noise, 0f, 1f) - 0.5f) * 2.5f, -1f, 1f);
        return 1f + amount * n;
    }

    /// <summary>0.9.16: the rim's and the flying cog core's swing, and their noise speed (Hz; was 7 and 6).</summary>
    public const float RimFlicker = 0.4f, CoreFlicker = 0.3f, FlickerHz = 6f;

    /// <summary>
    /// The rim's colour from the element's swirl colour (brightest channel 1): warm hues close to the cog's brass
    /// (red full, little blue: Default, Fire, Fire+Fire, Earth) move three quarters of the way to a hot (1, 0.9, 0.6) so the edge
    /// reads against the brass. Never past 1 per channel.
    /// </summary>
    /// <summary>How far warm hues move towards the hot tint, and how much more alpha they get.</summary>
    public const float WarmLerp = 0.65f, WarmAlpha = 1.1f; // round 7: 0.35 made warm tips vanish into the brass // round 6 review: 0.85 to near-white and HDR 2.2 clipped the side teeth to flat white

    /// <summary>
    /// 0.9.15 (0.9.13 review: a cream tint over brass still reads as brass): warm rims also glow brighter (HDR, so the
    /// bloom lifts them off the brass); a near-white glow can't hue-shift, so this stays clear of the magenta problem.
    /// </summary>
    public const float WarmGlow = 1.8f, CoolGlow = 0.6f; // round 12: the cool flicker peak clipped to white // round 5: cool caps bloomed to white; round 6: warm ones clipped

    /// <summary>The edge's alpha cap, a little under 1 so the tip colour never saturates to white on the brass highlight.</summary>
    public const float MaxAlpha = 0.85f; // 0.9.17 round 2: HDR 3 bloomed the element colour to white; lower keeps it saturated

    /// <summary>0.9.17 (0.9.16 review: Ice and Air edges faint): cool edges get a little more alpha too.</summary>
    public const float CoolAlpha = 1.25f;

    /// <summary>
    /// 0.9.18 round 11 review: the tip colour some elements' buzzsaw teeth actually render at in game (measured on the
    /// side-by-side captures), where the material's edge colour lands off once lit and bloomed: Lightning a cyan-blue,
    /// Dark a blue-violet, FireLightning a soft red-orange, Earth and Air a warm yellow, DarkDouble a silver. Null: use
    /// the material's edge colour (Default, Fire, Ice match; Acid stays the clear green Stefan asked for).
    /// </summary>
    public static Rgb? RenderedTip(int element) => element switch
    {
        3 => new Rgb(0.2f, 0.62f, 1f), // round 14 review: still pale grey-blue; a saturated sky blue
        10 => new Rgb(0.55f, 0.88f, 1f), // round 14 review: Ice's tips read green-cyan (149) against its buzzsaw's 190
        1 => new Rgb(1f, 0.45f, 0.12f), // 0.9.23 matrix review: (1, 0.62, 0.25) still read as Default's cream: a deeper orange
        15 => new Rgb(0.53f, 0.25f, 0.9f),
        5 => new Rgb(0.9f, 0.6f, 0.55f), // round 12 review: salmon, as its buzzsaw reads
        4 => new Rgb(0.12f, 0.42f, 1f), // 0.9.23: LightningDouble read lavender (like DarkIce): a stronger blue (review 2: still periwinkle)
        18 => new Rgb(0.42f, 0.3f, 1f), // 0.9.23 review 2: DarkLightning read near-white lavender: an electric violet
        20 => new Rgb(0.4f, 0.45f, 1f), // 0.9.23 review 2: DarkIce read near-white lavender: a cold blue-violet
        16 => new Rgb(0.62f, 0.35f, 1f), // 0.9.23: the silver read white, weaker than Dark: a bright violet
        // 0.9.23 (matrix review: Earth read cream like Default, the Earth/Air pairs with Fire or Ice gold or white)
        101 or 102 => new Rgb(0.55f, 0.24f, 0.06f), // an earth brown (reviews 2-4: lighter ambers read as the body's gold; its cap is opaque)
        103 or 104 => new Rgb(0.62f, 0.92f, 0.72f), // sage
        105 => new Rgb(0.9f, 0.22f, 0.04f), // EarthFire: magma red-orange (review 3: orange read as the body's gold)
        110 => new Rgb(1f, 0.3f, 0.08f), // AirFire: thermal red-orange (review 3: weak against the gold)
        108 => new Rgb(0.3f, 0.62f, 1f), // EarthIce: ice blue (review 2: (0.5, 0.78, 1) read near-white)
        113 => new Rgb(0.35f, 0.72f, 1f), // AirIce: ice blue (review 3: near-white)
        115 => new Rgb(0.55f, 0.32f, 0.12f), // EarthAir: a sandy brown (reviews 2-4; its cap is opaque)
        _ => null,
    };

    /// <summary>The brightest a tip cap's colour channel may be (round 11 review: Air and DarkDouble tips read as flat white slabs).</summary>
    public const float CapMax = 0.86f;

    public static (Rgb Colour, bool Warm) Tint(Rgb c)
    {
        bool warm = c.R >= 0.9f && c.B < 0.4f && c.G < 0.95f && c.G >= 0.2f; // round 10: a pure red (FireLightning) isn't 'warm brass', it stays red
        if (!warm)
        {
            // 0.9.17 (0.9.16 review: Acid's yellow-green edge merged into the brass): a yellow-green hue, not warm,
            // moves most of the way to a clear green
            bool brassy = c.G >= 0.8f && c.R >= 0.45f && c.B < 0.35f;
            if (brassy) return (c.Lerp(new Rgb(0.15f, 1f, 0.3f), 0.85f), false); // round 3: a deeper green, so it reads on gold
            // round 7: a dark hue (Lightning's (0, 0.23, 1)) mixed with the gold underneath into violet: lift it a little
            float lum = 0.2126f * c.R + 0.7152f * c.G + 0.0722f * c.B;
            // round 10: a dark blue (Lightning) read periwinkle: towards a sky blue, as the buzzsaw's blue teeth read
            bool darkBlue = lum < 0.3f && c.B >= c.R && c.B >= c.G;
            return (darkBlue ? c.Lerp(new Rgb(0.55f, 0.85f, 1f), 0.5f) : c, false); // Dark (lum 0.4) stays violet, red stays red
        }

        var hot = c.Lerp(new Rgb(1f, 0.92f, 0.6f), WarmLerp); // round 8: a pale yellow (cream read as brass) // 0.9.15: 0.85 towards (1, 0.95, 0.8) (0.9.13 review: still read as brass)
        return (new Rgb(Math.Min(1f, hot.R), Math.Min(1f, hot.G), Math.Min(1f, hot.B)), true);
    }
}
