namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

public class SolidsTests
{
    /// <summary>Every triangle's cross(b - a, c - a) agrees with its stored normal (Unity's front-face rule).</summary>
    private static void AssertWound(Solids.Mesh m)
    {
        Assert.Equal(0, m.Tris.Count % 3);
        for (int t = 0; t < m.Tris.Count; t += 3)
        {
            int a = m.Tris[t] * 3, b = m.Tris[t + 1] * 3, c = m.Tris[t + 2] * 3;
            float ux = m.Pos[b] - m.Pos[a], uy = m.Pos[b + 1] - m.Pos[a + 1], uz = m.Pos[b + 2] - m.Pos[a + 2];
            float vx = m.Pos[c] - m.Pos[a], vy = m.Pos[c + 1] - m.Pos[a + 1], vz = m.Pos[c + 2] - m.Pos[a + 2];
            float cx = uy * vz - uz * vy, cy = uz * vx - ux * vz, cz = ux * vy - uy * vx;
            Assert.True(cx * m.Nor[a] + cy * m.Nor[a + 1] + cz * m.Nor[a + 2] >= -1e-9f);
        }
    }

    [Fact]
    public void PrismsTubesDiscsAndBarsFaceOutwards()
    {
        AssertWound(Solids.Tube(0.25f, 0.22f, 0.04f, 48));
        AssertWound(Solids.Disc(0.03f, 0.02f, 10));
        AssertWound(Solids.Bar(0.03f, -0.02f, 0.2f, 0.02f, pointed: true));
        AssertWound(Solids.Prism(new (float, float)[] { (0, 0), (1, 0), (1, 1), (0, 1) }, 0.1f));
    }

    [Fact]
    public void FrontFaceIsTowardsMinusZ()
    {
        var m = Solids.Disc(1f, 0.2f, 8);
        bool sawFront = false;
        for (int i = 0; i < m.VertexCount; i++)
            if (m.Pos[i * 3 + 2] < -0.09f && m.Nor[i * 3 + 2] < -0.9f)
                sawFront = true;
        Assert.True(sawFront);
    }

    [Fact]
    public void SwirlKeepsAbsoluteUAndRadialV()
    {
        var (xy, uv, tris) = Solids.Swirl(0f, 1f, 0.25f, 0.5f, 48, 4);
        Assert.Equal(xy.Length, uv.Length);
        Assert.Equal(12 * 4 * 6, tris.Length);
        Assert.Equal(0.5f, uv[0], 4);     // starts at half a turn: u carries the absolute angle
        Assert.Equal(0f, uv[1], 4);       // outer row has v = 0
        Assert.Equal(1f, uv[^1], 4);      // inner row has v = 1
        for (int t = 0; t < tris.Length; t += 3)
        {
            float ax = xy[tris[t] * 2], ay = xy[tris[t] * 2 + 1], bx = xy[tris[t + 1] * 2], by = xy[tris[t + 1] * 2 + 1], cx = xy[tris[t + 2] * 2], cy = xy[tris[t + 2] * 2 + 1];
            float area = (ax * by - bx * ay + bx * cy - cx * by + cx * ay - ax * cy) / 2f;
            Assert.True(area <= 1e-9f); // clockwise from -Z (inner triangles at r = 0 may be degenerate)
        }
    }
}
