namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Spell;
using Xunit;

public class ShapesTests
{
    /// <summary>Signed area seen from -Z with Y up: negative = clockwise = Unity's front face.</summary>
    private static float Area(float[] xy, int a, int b, int c, int stride = 2)
    {
        float ax = xy[a * stride], ay = xy[a * stride + 1], bx = xy[b * stride], by = xy[b * stride + 1], cx = xy[c * stride], cy = xy[c * stride + 1];
        return (ax * by - bx * ay + bx * cy - cx * by + cx * ay - ax * cy) / 2f;
    }

    [Fact]
    public void EmptyArcForNoFill()
    {
        var (xy, tris) = Shapes.Arc(0.4f, 0.5f, 0f, 48);
        Assert.Empty(xy);
        Assert.Empty(tris);
    }

    [Fact]
    public void ArcStartsAtTwelveAndGoesClockwise()
    {
        var (xy, tris) = Shapes.Arc(0.4f, 0.5f, 0.25f, 48);
        Assert.Equal(12 * 6, tris.Length);
        Assert.Equal(0f, xy[0], 4);       // first inner point straight up
        Assert.Equal(0.4f, xy[1], 4);
        Assert.Equal(0.5f, xy[^2], 4);    // last outer point at 3 o'clock
        Assert.Equal(0f, xy[^1], 4);
        for (int t = 0; t < tris.Length; t += 3) Assert.True(Area(xy, tris[t], tris[t + 1], tris[t + 2]) < 0f);
    }

    [Fact]
    public void FullPieCoversTheCircle()
    {
        var (xy, tris) = Shapes.Arc(0f, 1f, 1f, 32);
        float area = 0f;
        for (int t = 0; t < tris.Length; t += 3) area -= Area(xy, tris[t], tris[t + 1], tris[t + 2]);
        Assert.InRange(area, 3.0f, 3.1416f);
    }

    [Fact]
    public void GearFrontFacesTheCamera()
    {
        var (pos, nor, tris) = Shapes.Gear(8, 0.78f, 1f, 0.3f, 0.25f);
        Assert.Equal(pos.Length, nor.Length);
        Assert.Equal(0, tris.Length % 3);
        // the first face (z = -t/2) is the front: its triangles are clockwise seen from -Z
        int frontTris = 8 * 4 * 2;
        for (int t = 0; t < frontTris * 3; t += 3) Assert.True(Area(pos, tris[t], tris[t + 1], tris[t + 2], 3) < 0f);
        foreach (var i in tris) Assert.InRange(i, 0, pos.Length / 3 - 1);
    }

    [Fact]
    public void TicksAreTwelveFrontFacingQuadsBigAtQuarters()
    {
        var (xy, tris) = Shapes.Ticks(12, 0.41f, 0.07f, 0.04f, 0.13f, 0.075f, 3);
        Assert.Equal(12 * 6, tris.Length);
        for (int t = 0; t < tris.Length; t += 3) Assert.True(Area(xy, tris[t], tris[t + 1], tris[t + 2]) < 0f);
        float TickArea(int k)
        {
            float a = 0f;
            for (int t = k * 6; t < k * 6 + 6; t += 3) a -= Area(xy, tris[t], tris[t + 1], tris[t + 2]);
            return a;
        }

        Assert.True(TickArea(0) > 2.5f * TickArea(1)); // 12 o'clock is a big one
        Assert.Equal(TickArea(0), TickArea(3), 4);     // so is 3
        // the 12 o'clock tick points straight up
        Assert.Equal(0.41f, Math.Max(xy[3], xy[5]), 3);
    }

    [Fact]
    public void HandPointsUpAndFacesTheCamera()
    {
        var (xy, tris) = Shapes.Hand(0.075f, 0.34f, 0.06f);
        Assert.Equal(9, tris.Length);
        for (int t = 0; t < tris.Length; t += 3) Assert.True(Area(xy, tris[t], tris[t + 1], tris[t + 2]) < 0f);
        float top = float.MinValue;
        for (int i = 1; i < xy.Length; i += 2) top = Math.Max(top, xy[i]);
        Assert.Equal(0.34f, top, 4);
    }

    [Fact]
    public void BankPieTurnsOrangeThenRed()
    {
        Assert.Equal(0, BorrowedTimeMath.BankBand(0.6f));
        Assert.Equal(1, BorrowedTimeMath.BankBand(0.61f));
        Assert.Equal(2, BorrowedTimeMath.BankBand(1f));
    }

    [Fact]
    public void GearUvsStayOnTheGoldBar()
    {
        var (pos, _, _) = Shapes.Gear(8, 0.72f, 1f, 0.3f, 0.3f);
        var uv = Shapes.GearUv(pos);
        Assert.Equal(pos.Length / 3 * 2, uv.Length);
        for (int i = 0; i < uv.Length; i += 2)
        {
            Assert.InRange(uv[i], 0.12f, 0.4201f);
            Assert.InRange(uv[i + 1], 0.853f, 0.9401f);
        }
    }
}
