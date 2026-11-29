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
}
