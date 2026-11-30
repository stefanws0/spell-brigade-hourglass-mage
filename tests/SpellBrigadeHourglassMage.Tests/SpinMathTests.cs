namespace SpellBrigadeHourglassMage.Tests;

using System;
using SpellBrigadeHourglassMage.Spell;
using Xunit;

public class SpinMathTests
{
    // a 200x200 image of a spoked pattern turned by `deg` (counter-clockwise on screen, rows counted upwards)
    private static float[] Spokes(float deg, int w = 200, int h = 200)
    {
        var g = new float[w * h];
        double off = deg * Math.PI / 180.0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                double t = Math.Atan2(y - h / 2.0, x - w / 2.0) - off;
                g[y * w + x] = (float)(Math.Sin(5 * t) + 0.5 * Math.Sin(2 * t + 1));
            }

        return g;
    }

    [Theory]
    [InlineData(10f)]
    [InlineData(-10f)]
    [InlineData(4f)]
    public void FindsTheTurnAndItsDirection(float deg)
    {
        var a = SpinMath.Unwrap(Spokes(0f), 200, 200, 100, 100, 80, 80, 0.4f, 0.9f, 360, 6);
        var b = SpinMath.Unwrap(Spokes(deg), 200, 200, 100, 100, 80, 80, 0.4f, 0.9f, 360, 6);
        var (s, r) = SpinMath.BestShift(a, b, 360, 30);
        Assert.InRange(s, (int)deg - 1, (int)deg + 1);
        Assert.True(r > 0.9f);
    }

    [Fact]
    public void VerdictComparesWithTheBody()
    {
        Assert.Equal("PASS", SpinMath.Verdict(-10f, -9f));
        Assert.Equal("FAIL", SpinMath.Verdict(-10f, 8f));
        Assert.Equal("NONE", SpinMath.Verdict(-10f, 0.5f));
    }
}
