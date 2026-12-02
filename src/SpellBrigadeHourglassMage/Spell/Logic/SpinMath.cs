namespace SpellBrigadeHourglassMage.Spell;

using System;

/// <summary>
/// 0.9.18 (Stefan: the effects on the cogs still turn clockwise while the cog turns counter-clockwise): the self-test's
/// spin check as pure math. A layer's on-screen turn between two frames is found by unwrapping a ring band round the
/// cog's centre into angle x radius samples and finding the angular shift that best maps one frame onto the next.
/// Angles are counter-clockwise positive on screen (rows counted upwards, as ReadPixels gives them).
/// </summary>
public static class SpinMath
{
    /// <summary>
    /// Samples <paramref name="gray"/> (w x h, row 0 at the bottom) on an ellipse ring round (cx, cy) with radii rx, ry
    /// (a flat disc seen at an angle) between <paramref name="r0"/> and <paramref name="r1"/> of those radii:
    /// <paramref name="nRad"/> rings of <paramref name="nAng"/> angles each, angle-major per ring.
    /// </summary>
    public static float[] Unwrap(float[] gray, int w, int h, float cx, float cy, float rx, float ry, float r0, float r1, int nAng, int nRad)
    {
        var o = new float[nAng * nRad];
        for (int r = 0; r < nRad; r++)
        {
            float f = r0 + (r1 - r0) * (nRad == 1 ? 0.5f : r / (float)(nRad - 1));
            for (int a = 0; a < nAng; a++)
            {
                double t = 2.0 * Math.PI * a / nAng;
                int x = (int)Math.Round(cx + rx * f * Math.Cos(t));
                int y = (int)Math.Round(cy + ry * f * Math.Sin(t));
                o[r * nAng + a] = x < 0 || y < 0 || x >= w || y >= h ? 0f : gray[y * w + x];
            }
        }

        return o;
    }

    /// <summary>
    /// The angular shift (in samples, counter-clockwise positive) within +-<paramref name="maxShift"/> that best maps
    /// ring <paramref name="a"/> onto ring <paramref name="b"/> (b[t] ~ a[t - shift]), and its normalised correlation.
    /// Each ring row is mean-removed first, so a flat background doesn't pull the answer to 0.
    /// </summary>
    public static (int Shift, float R) BestShift(float[] a, float[] b, int nAng, int maxShift)
    {
        int nRad = a.Length / nAng;
        var am = Centered(a, nAng, nRad);
        var bm = Centered(b, nAng, nRad);
        int best = 0;
        double bestR = double.NegativeInfinity;
        for (int s = -maxShift; s <= maxShift; s++)
        {
            double num = 0, da = 0, db = 0;
            for (int r = 0; r < nRad; r++)
                for (int t = 0; t < nAng; t++)
                {
                    double x = am[r * nAng + ((t - s) % nAng + nAng) % nAng];
                    double y = bm[r * nAng + t];
                    num += x * y;
                    da += x * x;
                    db += y * y;
                }

            double rr = da > 0 && db > 0 ? num / Math.Sqrt(da * db) : 0;
            if (rr > bestR)
            {
                bestR = rr;
                best = s;
            }
        }

        return (best, (float)bestR);
    }

    private static float[] Centered(float[] v, int nAng, int nRad)
    {
        var o = new float[v.Length];
        for (int r = 0; r < nRad; r++)
        {
            double m = 0;
            for (int t = 0; t < nAng; t++) m += v[r * nAng + t];
            m /= nAng;
            for (int t = 0; t < nAng; t++) o[r * nAng + t] = (float)(v[r * nAng + t] - m);
        }

        return o;
    }

    /// <summary>
    /// The verdict for one layer: it turns with the body when its shifts have the body's sign and aren't ~0
    /// (|mean| >= <paramref name="minDeg"/>). Returns "PASS", "FAIL" (turns the other way) or "NONE" (doesn't turn).
    /// </summary>
    public static string Verdict(float bodyDegPerStep, float layerDegPerStep, float minDeg = 1.5f)
    {
        if (Math.Abs(layerDegPerStep) < minDeg) return "NONE";
        return Math.Sign(layerDegPerStep) == Math.Sign(bodyDegPerStep) ? "PASS" : "FAIL";
    }
}
