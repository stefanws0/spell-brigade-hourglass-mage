namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;

/// <summary>Flat and extruded shapes built in code (no Unity types, so they can be tested).</summary>
public static class Shapes
{
    /// <summary>
    /// A ring sector in the XY plane, from 12 o'clock clockwise (as seen from -Z) over <paramref name="fraction"/> of
    /// the circle. <paramref name="inner"/> = 0 gives a pie. Triangles face -Z (Unity's clockwise front face).
    /// Returns xy pairs and triangle indices; empty for fraction &lt;= 0.
    /// </summary>
    public static (float[] Xy, int[] Tris) Arc(float inner, float outer, float fraction, int segmentsPerCircle)
    {
        fraction = Math.Clamp(fraction, 0f, 1f);
        int segs = (int)Math.Round(fraction * segmentsPerCircle);
        if (segs <= 0) return (Array.Empty<float>(), Array.Empty<int>());
        var xy = new List<float>();
        var tris = new List<int>();
        double step = 2 * Math.PI / segmentsPerCircle;
        if (inner <= 0f)
        {
            xy.Add(0f);
            xy.Add(0f);
            for (int i = 0; i <= segs; i++)
            {
                xy.Add((float)(Math.Sin(i * step) * outer));
                xy.Add((float)(Math.Cos(i * step) * outer));
            }

            for (int i = 0; i < segs; i++) tris.AddRange(new[] { 0, i + 1, i + 2 });
            return (xy.ToArray(), tris.ToArray());
        }

        for (int i = 0; i <= segs; i++)
        {
            float s = (float)Math.Sin(i * step), c = (float)Math.Cos(i * step);
            xy.Add(s * inner);
            xy.Add(c * inner);
            xy.Add(s * outer);
            xy.Add(c * outer);
        }

        for (int i = 0; i < segs; i++)
        {
            int a = i * 2, b = a + 1, c2 = a + 2, d = a + 3; // a,c2 inner; b,d outer
            tris.AddRange(new[] { a, b, d });
            tris.AddRange(new[] { a, d, c2 });
        }

        return (xy.ToArray(), tris.ToArray());
    }

    /// <summary>
    /// A cogwheel lying in the XY plane, extruded along Z by <paramref name="thickness"/> (centred on z = 0): a
    /// toothed outline (teeth from <paramref name="root"/> to <paramref name="tip"/>) round a hole of radius
    /// <paramref name="hole"/>. Front (-Z) and back (+Z) faces plus the outer side walls; flat-shaded side normals.
    /// Returns positions (xyz), normals (xyz) and triangles.
    /// </summary>
    public static (float[] Pos, float[] Normals, int[] Tris) Gear(int teeth, float root, float tip, float hole, float thickness)
    {
        teeth = Math.Max(3, teeth);
        // outline: per tooth 4 points (root start, tip start, tip end, root end)
        var outline = new List<(float x, float y)>();
        double toothArc = 2 * Math.PI / teeth;
        for (int t = 0; t < teeth; t++)
        {
            double a0 = t * toothArc;
            foreach (var (frac, r) in new[] { (0.0, root), (0.18, tip), (0.47, tip), (0.65, root) })
            {
                double a = a0 + frac * toothArc;
                outline.Add(((float)(Math.Sin(a) * r), (float)(Math.Cos(a) * r)));
            }
        }

        int n = outline.Count;
        var pos = new List<float>();
        var nor = new List<float>();
        var tris = new List<int>();
        float zf = -thickness / 2f, zb = thickness / 2f;

        void Face(float z, float nz, bool front)
        {
            int baseIdx = pos.Count / 3;
            for (int i = 0; i < n; i++)
            {
                var (x, y) = outline[i];
                double a = Math.Atan2(x, y);
                // the hole: a point at the same angle on the hole circle
                pos.AddRange(new[] { x, y, z, (float)(Math.Sin(a) * hole), (float)(Math.Cos(a) * hole), z });
                nor.AddRange(new[] { 0f, 0f, nz, 0f, 0f, nz });
            }

            for (int i = 0; i < n; i++)
            {
                int o0 = baseIdx + i * 2, h0 = o0 + 1, o1 = baseIdx + (i + 1) % n * 2, h1 = o1 + 1;
                // outline runs clockwise seen from -Z
                if (front) tris.AddRange(new[] { h0, o0, o1, h0, o1, h1 });
                else tris.AddRange(new[] { h0, o1, o0, h0, h1, o1 });
            }
        }

        Face(zf, -1f, true);
        Face(zb, 1f, false);

        for (int i = 0; i < n; i++)
        {
            var (x0, y0) = outline[i];
            var (x1, y1) = outline[(i + 1) % n];
            float ex = x1 - x0, ey = y1 - y0;
            float len = (float)Math.Sqrt(ex * ex + ey * ey);
            if (len < 1e-6f) continue;
            // outward normal of a clockwise outline (seen from -Z, Y up): (-ey, ex) rotated → (ey, -ex)
            float nx = -ey / len, ny = ex / len;
            if (nx * (x0 + x1) + ny * (y0 + y1) < 0) { nx = -nx; ny = -ny; }
            int b = pos.Count / 3;
            pos.AddRange(new[] { x0, y0, zf, x1, y1, zf, x1, y1, zb, x0, y0, zb });
            for (int k = 0; k < 4; k++) nor.AddRange(new[] { nx, ny, 0f });
            tris.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
        }

        return (pos.ToArray(), nor.ToArray(), tris.ToArray());
    }
}
