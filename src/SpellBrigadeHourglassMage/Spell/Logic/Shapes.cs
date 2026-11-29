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

    /// <summary>
    /// <paramref name="count"/> tick marks round a dial of outer radius <paramref name="outer"/>, the first at 12;
    /// every <paramref name="bigEvery"/>-th one (12, 3, 6, 9 for 12/3) is longer and wider. One flat XY mesh.
    /// </summary>
    public static (float[] Xy, int[] Tris) Ticks(int count, float outer, float smallLen, float smallWidth, float bigLen, float bigWidth, int bigEvery)
    {
        var xy = new List<float>();
        var tris = new List<int>();
        for (int k = 0; k < count; k++)
        {
            bool big = bigEvery > 0 && k % bigEvery == 0;
            float len = big ? bigLen : smallLen, w = big ? bigWidth : smallWidth;
            double a = 2 * Math.PI * k / count;
            float dx = (float)Math.Sin(a), dy = (float)Math.Cos(a); // radial direction
            float px = dy, py = -dx;                                // perpendicular
            float r0 = outer - len, r1 = outer;
            AddQuad(xy, tris,
                (dx * r0 - px * w / 2, dy * r0 - py * w / 2), (dx * r1 - px * w / 2, dy * r1 - py * w / 2),
                (dx * r1 + px * w / 2, dy * r1 + py * w / 2), (dx * r0 + px * w / 2, dy * r0 + py * w / 2));
        }

        return (xy.ToArray(), tris.ToArray());
    }

    /// <summary>A clock hand along +Y: <paramref name="width"/> wide, from -<paramref name="tail"/> to <paramref name="length"/>, with a pointed tip.</summary>
    public static (float[] Xy, int[] Tris) Hand(float width, float length, float tail)
    {
        var xy = new List<float>();
        var tris = new List<int>();
        float tip = length - width * 0.9f;
        AddQuad(xy, tris, (-width / 2, -tail), (-width / 2, tip), (width / 2, tip), (width / 2, -tail));
        AddTri(xy, tris, (-width / 2, tip), (0f, length), (width / 2, tip));
        return (xy.ToArray(), tris.ToArray());
    }

    /// <summary>Signed area seen from -Z, Y up (negative = clockwise = Unity's front face).</summary>
    public static float Area((float x, float y) a, (float x, float y) b, (float x, float y) c) =>
        (a.x * b.y - b.x * a.y + b.x * c.y - c.x * b.y + c.x * a.y - a.x * c.y) / 2f;

    private static void AddTri(List<float> xy, List<int> tris, (float x, float y) a, (float x, float y) b, (float x, float y) c)
    {
        if (Area(a, b, c) > 0) (b, c) = (c, b); // make it clockwise
        int i = xy.Count / 2;
        xy.AddRange(new[] { a.x, a.y, b.x, b.y, c.x, c.y });
        tris.AddRange(new[] { i, i + 1, i + 2 });
    }

    private static void AddQuad(List<float> xy, List<int> tris, (float x, float y) a, (float x, float y) b, (float x, float y) c, (float x, float y) d)
    {
        AddTri(xy, tris, a, b, c);
        AddTri(xy, tris, a, c, d);
    }

    /// <summary>
    /// UVs for <see cref="Gear"/> positions onto the Sawblade's painted texture (SawBlade_default_b): the gold bar in
    /// its top strip (u 0.12..0.42 of its 0.02..0.57, v 0.853..0.94). Across the bar = the radius (hole to tooth tip), so the bar's bevel
    /// shades the gear from the hole outwards; along the bar = the angle, mirrored (0 → 0.5 → 0 round the circle) so there
    /// is no seam. Side walls take the bar's middle.
    /// </summary>
    public static float[] GearUv(float[] pos, float hole = 0.3f, float tip = 1f, float halfThickness = 0.15f)
    {
        int n = pos.Length / 3;
        var uv = new float[n * 2];
        for (int i = 0; i < n; i++)
        {
            float x = pos[i * 3], y = pos[i * 3 + 1], z = pos[i * 3 + 2];
            float r = (float)Math.Sqrt(x * x + y * y);
            double a = Math.Atan2(x, y) / (2 * Math.PI);
            if (a < 0) a += 1;
            float along = (float)(1 - Math.Abs(2 * a - 1));
            bool face = Math.Abs(z) > halfThickness * 0.9f;
            float across = face ? Math.Clamp((r - hole) / (tip - hole), 0f, 1f) : 0.5f;
            uv[i * 2] = 0.12f + along * 0.3f;
            uv[i * 2 + 1] = 0.853f + across * 0.087f;
        }

        return uv;
    }
}
