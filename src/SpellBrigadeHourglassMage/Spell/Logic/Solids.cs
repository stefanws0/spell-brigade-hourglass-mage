namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;

/// <summary>
/// Small solid parts for the painted frames (the clock's rim, studs, crown, hand and hub, the cog's spokes and hub)
/// and the swirl fields, built in code without Unity types. Every solid lies in the XY plane, extruded along Z and
/// centred on z = 0; its front face is at z = -thickness/2, facing -Z (the camera side of a billboard).
/// Triangles are wound so Unity sees them from the side their normal points to.
/// </summary>
public static class Solids
{
    public sealed class Mesh
    {
        public readonly List<float> Pos = new(), Nor = new();
        public readonly List<int> Tris = new();
        public int VertexCount => Pos.Count / 3;

        /// <summary>One triangle with a flat normal; swaps b and c when needed so its front faces <paramref name="n"/>.</summary>
        public void Tri((float x, float y, float z) a, (float x, float y, float z) b, (float x, float y, float z) c, (float x, float y, float z) n)
        {
            // Unity: the front face's normal is cross(b - a, c - a) (left-handed, clockwise seen from the front)
            float ux = b.x - a.x, uy = b.y - a.y, uz = b.z - a.z, vx = c.x - a.x, vy = c.y - a.y, vz = c.z - a.z;
            float cx = uy * vz - uz * vy, cy = uz * vx - ux * vz, cz = ux * vy - uy * vx;
            if (cx * n.x + cy * n.y + cz * n.z < 0) (b, c) = (c, b);
            int i = VertexCount;
            foreach (var p in new[] { a, b, c })
            {
                Pos.AddRange(new[] { p.x, p.y, p.z });
                Nor.AddRange(new[] { n.x, n.y, n.z });
            }

            Tris.AddRange(new[] { i, i + 1, i + 2 });
        }

        public void Quad((float, float, float) a, (float, float, float) b, (float, float, float) c, (float, float, float) d, (float, float, float) n)
        {
            Tri(a, b, c, n);
            Tri(a, c, d, n);
        }
    }

    /// <summary>A convex polygon (xy pairs, any winding) extruded to <paramref name="thickness"/>.</summary>
    public static Mesh Prism(IReadOnlyList<(float x, float y)> poly, float thickness)
    {
        var m = new Mesh();
        float h = thickness / 2f;
        int n = poly.Count;
        float cx = 0, cy = 0;
        foreach (var (x, y) in poly)
        {
            cx += x / n;
            cy += y / n;
        }

        for (int i = 1; i + 1 < n; i++)
        {
            m.Tri((poly[0].x, poly[0].y, -h), (poly[i].x, poly[i].y, -h), (poly[i + 1].x, poly[i + 1].y, -h), (0, 0, -1));
            m.Tri((poly[0].x, poly[0].y, h), (poly[i].x, poly[i].y, h), (poly[i + 1].x, poly[i + 1].y, h), (0, 0, 1));
        }

        for (int i = 0; i < n; i++)
        {
            var (x0, y0) = poly[i];
            var (x1, y1) = poly[(i + 1) % n];
            float ex = x1 - x0, ey = y1 - y0, len = (float)Math.Sqrt(ex * ex + ey * ey);
            if (len < 1e-6f) continue;
            float nx = ey / len, ny = -ex / len;
            if (nx * ((x0 + x1) / 2 - cx) + ny * ((y0 + y1) / 2 - cy) < 0) (nx, ny) = (-nx, -ny);
            m.Quad((x0, y0, -h), (x1, y1, -h), (x1, y1, h), (x0, y0, h), (nx, ny, 0));
        }

        return m;
    }

    /// <summary>A flat-shaded ring (rim) from <paramref name="inner"/> to <paramref name="outer"/>.</summary>
    public static Mesh Tube(float outer, float inner, float thickness, int segments) => TubeArc(outer, inner, thickness, 0f, 1f, segments);

    /// <summary>Part of a ring: <paramref name="fraction"/> of a turn from <paramref name="start"/> (turns after 12, clockwise), closed with end caps.</summary>
    public static Mesh TubeArc(float outer, float inner, float thickness, float start, float fraction, int segmentsPerCircle)
    {
        int segments = Math.Max(1, (int)Math.Round(segmentsPerCircle * fraction));
        var m = new Mesh();
        float h = thickness / 2f;
        for (int i = 0; i < segments; i++)
        {
            double a0 = 2 * Math.PI * (start + fraction * i / segments), a1 = 2 * Math.PI * (start + fraction * (i + 1) / segments), am = (a0 + a1) / 2;
            float s0 = (float)Math.Sin(a0), c0 = (float)Math.Cos(a0), s1 = (float)Math.Sin(a1), c1 = (float)Math.Cos(a1);
            float sm = (float)Math.Sin(am), cm = (float)Math.Cos(am);
            (float, float, float) O(float s, float c, float z) => (s * outer, c * outer, z);
            (float, float, float) I(float s, float c, float z) => (s * inner, c * inner, z);
            m.Quad(I(s0, c0, -h), O(s0, c0, -h), O(s1, c1, -h), I(s1, c1, -h), (0, 0, -1));
            m.Quad(I(s0, c0, h), O(s0, c0, h), O(s1, c1, h), I(s1, c1, h), (0, 0, 1));
            m.Quad(O(s0, c0, -h), O(s1, c1, -h), O(s1, c1, h), O(s0, c0, h), (sm, cm, 0));
            m.Quad(I(s0, c0, -h), I(s1, c1, -h), I(s1, c1, h), I(s0, c0, h), (-sm, -cm, 0));
        }

        if (fraction < 0.999f)
        {
            foreach (var (turn, sign) in new[] { (start, -1f), (start + fraction, 1f) })
            {
                double a = 2 * Math.PI * turn;
                float sa = (float)Math.Sin(a), ca = (float)Math.Cos(a);
                // the cap's normal is along the clockwise tangent (cos a, -sin a), outwards at the end, backwards at the start
                var n = (ca * sign, -sa * sign, 0f);
                m.Quad((sa * inner, ca * inner, -h), (sa * outer, ca * outer, -h), (sa * outer, ca * outer, h), (sa * inner, ca * inner, h), n);
            }
        }

        return m;
    }

    /// <summary>A regular polygon disc (stud, hub) of radius <paramref name="r"/>.</summary>
    public static Mesh Disc(float r, float thickness, int sides)
    {
        var poly = new List<(float, float)>();
        for (int i = 0; i < sides; i++) poly.Add(((float)Math.Sin(2 * Math.PI * i / sides) * r, (float)Math.Cos(2 * Math.PI * i / sides) * r));
        return Prism(poly, thickness);
    }

    /// <summary>A bar along +Y from <paramref name="from"/> to <paramref name="to"/>, <paramref name="width"/> wide, pointed when <paramref name="pointed"/>.</summary>
    public static Mesh Bar(float width, float from, float to, float thickness, bool pointed = false)
    {
        float w = width / 2f;
        var poly = new List<(float, float)> { (-w, from), (w, from) };
        if (pointed)
        {
            poly.Add((w, to - width));
            poly.Add((0f, to));
            poly.Add((-w, to - width));
        }
        else
        {
            poly.Add((w, to));
            poly.Add((-w, to));
        }

        return Prism(poly, thickness);
    }

    /// <summary>
    /// A flat swirl field laid out like the Sawblade's own VfxSwirl / VfxSwirlRim meshes, so their MagicCone materials
    /// draw on it as they do on the Sawblade: u runs once round the circle (absolute angle / 360°, so a partial arc keeps
    /// the same texture), v = 0 at <paramref name="outer"/> and 1 at <paramref name="inner"/>. Covers
    /// <paramref name="fraction"/> of the circle starting <paramref name="start"/> of a turn after 12, clockwise as seen
    /// from -Z. Returns xy, uv and triangles (front facing -Z).
    /// </summary>
    public static (float[] Xy, float[] Uv, int[] Tris) Swirl(float inner, float outer, float fraction, float start, int segmentsPerCircle, int rings = 4, float uOffset = 0f, float twist = 0.7f)
    {
        fraction = Math.Clamp(fraction, 0f, 1f);
        int segs = (int)Math.Round(fraction * segmentsPerCircle);
        if (segs <= 0) return (Array.Empty<float>(), Array.Empty<float>(), Array.Empty<int>());
        var xy = new List<float>();
        var uv = new List<float>();
        var tris = new List<int>();
        int cols = segs + 1;
        for (int j = 0; j <= rings; j++)
        {
            float v = (float)j / rings;                      // 0 outer .. 1 inner
            float r = outer + (inner - outer) * v;
            for (int k = 0; k <= segs; k++)
            {
                float turn = start + fraction * k / segs;
                double a = 2 * Math.PI * turn;
                xy.Add((float)Math.Sin(a) * r);
                xy.Add((float)Math.Cos(a) * r);
                uv.Add(turn + uOffset + twist * v); // the Sawblade's VfxSwirl twists u with the radius (a spiral)
                uv.Add(v);
            }
        }

        for (int j = 0; j < rings; j++)
        for (int k = 0; k < segs; k++)
        {
            int a = j * cols + k, b = a + 1, c = a + cols, d = c + 1; // a,b on the outer row; c,d inner
            // clockwise seen from -Z (Y up, X right): outer k -> outer k+1 -> inner k+1
            tris.AddRange(new[] { a, b, d, a, d, c });
        }

        return (xy.ToArray(), uv.ToArray(), tris.ToArray());
    }
}
