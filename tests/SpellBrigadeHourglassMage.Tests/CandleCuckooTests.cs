namespace SpellBrigadeHourglassMage.Tests;

using System;
using System.IO;
using System.Linq;
using SpellBrigadeHourglassMage.Core;
using Xunit;

public class FlameMotionTests
{
    private static string Asset(string f) => Path.Combine(HgmMeshTests.RepoRoot(), "assets", f);

    [Fact]
    public void FlickersAroundOne()
    {
        var f = new FlameMotion();
        float lo = 9, hi = 0;
        for (int i = 0; i < 600; i++)
        {
            f.Update(0.01f);
            lo = Math.Min(lo, f.ScaleY);
            hi = Math.Max(hi, f.ScaleY);
            Assert.InRange(Math.Abs(f.SwayX), 0, 7);
        }

        Assert.InRange(lo, 0.8f, 0.97f);
        Assert.InRange(hi, 1.03f, 1.2f);
        Assert.Equal(0f, f.FlareAmount);
    }

    /// <summary>0.8.18: the sheet's frames run through one loop at Fps, the inner layer a few frames ahead.</summary>
    [Fact]
    public void SheetFramesLoopAtTheirRate()
    {
        var f = new FlameMotion();
        int n = FlameMotion.Columns * FlameMotion.Rows;
        var seen = new System.Collections.Generic.HashSet<int>();
        for (int i = 0; i < n; i++)
        {
            Assert.Equal(i, f.Frame());
            Assert.Equal((i + FlameMotion.InnerOffset) % n, f.Frame(FlameMotion.InnerOffset));
            seen.Add(f.Frame());
            f.Update(1f / FlameMotion.Fps + 1e-4f);
        }

        Assert.Equal(n, seen.Count);
        Assert.Equal(0, f.Frame());                       // back round
    }

    [Fact]
    public void FrameOffsetsTileTheSheetTopRowFirst()
    {
        Assert.Equal((0f, 0.5f), FlameMotion.FrameOffset(0));          // top-left
        Assert.Equal((0.75f, 0.5f), FlameMotion.FrameOffset(3));
        Assert.Equal((0f, 0f), FlameMotion.FrameOffset(4));            // bottom row
        Assert.Equal((0.75f, 0f), FlameMotion.FrameOffset(7));
    }

    [Fact]
    public void FlameSheetHasItsFramesAndTheGlowIsSquare()
    {
        var im = File.ReadAllBytes(Asset(Skins.CandleClock.FlameTexture!));
        int w = (im[16] << 24) | (im[17] << 16) | (im[18] << 8) | im[19], h = (im[20] << 24) | (im[21] << 16) | (im[22] << 8) | im[23];
        Assert.Equal(w / FlameMotion.Columns * 2, h / FlameMotion.Rows);   // 1:2 frames
        Assert.Equal(6, im[25]);                                            // RGBA: the colour is in the texture
        var g = File.ReadAllBytes(Asset(Skins.CandleClock.FlameGlowTexture!));
        Assert.Equal((g[16] << 24) | (g[17] << 16) | (g[18] << 8) | g[19], (g[20] << 24) | (g[21] << 16) | (g[22] << 8) | g[23]);
    }

    [Fact]
    public void FlaresForTheSlowThenSettles()
    {
        var f = new FlameMotion();
        f.Flare(6f);
        f.Update(0.3f);
        Assert.Equal(1f, f.FlareAmount, 3);
        Assert.True(f.ScaleY > 1.05f);                   // grows (FlareScale 1.2 with the flicker on top)
        f.Update(5.5f);
        Assert.Equal(1f, f.FlareAmount, 3);
        f.Update(0.25f);                                  // 6.05 s: on its way down
        Assert.InRange(f.FlareAmount, 0.1f, 0.99f);
        f.Update(1f);
        Assert.Equal(0f, f.FlareAmount);
    }
}

public class CuckooMotionTests
{
    [Fact]
    public void HiddenUntilPopped()
    {
        var c = new CuckooMotion();
        c.Update(1f);
        Assert.False(c.Visible);
        Assert.Equal(0f, c.Out);
    }

    [Fact]
    public void SlidesOutCallsAndGoesBack()
    {
        var c = new CuckooMotion();
        c.Pop();
        c.Update(0.15f);
        Assert.True(c.Visible);
        Assert.InRange(c.Out, 0.3f, 0.95f);
        c.Update(0.3f);                                    // calling
        Assert.Equal(1f, c.Out);
        float maxBob = 0;
        for (int i = 0; i < 120; i++)
        {
            c.Update(0.01f);
            maxBob = Math.Max(maxBob, c.Bob);
        }

        Assert.InRange(maxBob, 15f, 26f);
        c.Update(1f);
        Assert.False(c.Visible);
    }

    [Fact]
    public void LongerVisitForTheBirdDance()
    {
        var c = new CuckooMotion();
        c.Pop(1.8f);
        c.Update(CuckooMotion.SlideTime + 1.5f);
        Assert.Equal(1f, c.Out, 3);                 // a default visit would already be going back in
        c.Update(0.3f + CuckooMotion.SlideTime + 0.01f);
        Assert.False(c.Visible);
        c.Pop();                                    // the next visit is a default one again
        c.Update(CuckooMotion.SlideTime + CuckooMotion.CallTime + CuckooMotion.SlideTime + 0.01f);
        Assert.False(c.Visible);
    }

    [Fact]
    public void PopWhileGoingInTurnsRound()
    {
        var c = new CuckooMotion();
        c.Pop();
        c.Update(CuckooMotion.SlideTime + CuckooMotion.CallTime + 0.15f); // half way back in
        float o = c.Out;
        Assert.InRange(o, 0.2f, 0.9f);
        c.Pop();
        c.Update(0f);
        Assert.InRange(c.Out, o - 0.01f, o + 0.01f);     // no jump
        c.Update(CuckooMotion.SlideTime);
        Assert.Equal(1f, c.Out);
    }
}

public class CandleCuckooAssetTests
{
    private static string Asset(string f) => Path.Combine(HgmMeshTests.RepoRoot(), "assets", f);

    [Theory]
    [InlineData(1002)]
    [InlineData(1003)]
    public void RigsAreHoratiosAndMeshesLowPoly(int id)
    {
        var s = Skins.ById(id)!;
        var own = HgaFile.Read(File.ReadAllBytes(Asset(Skins.Sandglass.AnimFile)));
        var a = HgaFile.Read(File.ReadAllBytes(Asset(s.AnimFile)));
        Assert.Equal(own.Bones.Select(b => (b.Name, b.Parent)), a.Bones.Select(b => (b.Name, b.Parent)));
        Assert.Equal(own.Clips.Keys.OrderBy(k => k), a.Clips.Keys.OrderBy(k => k));
        var m = HgmMesh.Read(File.ReadAllBytes(Asset(s.MeshFile)));
        Assert.InRange(m.Triangles.Length / 3, 5000, 7000);
        Assert.All(m.BoneNames, n => Assert.True(a.IndexOf(n) >= 0, n));
        var (min, max) = m.Bounds();
        Assert.InRange(max.Y - min.Y, 2.0f, 2.2f);
        Assert.True(File.Exists(Asset(s.TextureFile)));
    }

    [Fact]
    public void FlameSitsOnTheWick()
    {
        var l = FlameLayout.Parse(File.ReadAllText(Asset(Skins.CandleClock.FlameLayout!)))!;
        var m = HgmMesh.Read(File.ReadAllBytes(Asset(Skins.CandleClock.MeshFile)));
        var (_, max) = m.Bounds();
        Assert.InRange(l.Pivot[1], max.Y - 0.03f, max.Y + 0.01f);   // at the top of the candle
        Assert.True(File.Exists(Asset(Skins.CandleClock.FlameTexture!)));
        Assert.Null(FlameLayout.Parse("{"));
    }

    [Fact]
    public void CuckooHandsAndBird()
    {
        var hl = ClockHandsLayout.Parse(File.ReadAllText(Asset(Skins.Cuckoo.HandsLayout!)))!;
        var h = HgmMesh.Read(File.ReadAllBytes(Asset(Skins.Cuckoo.HandsMesh!)));
        foreach (var p in h.Positions)
        {
            float r = MathF.Sqrt((p.X - hl.Pivot[0]) * (p.X - hl.Pivot[0]) + (p.Y - hl.Pivot[1]) * (p.Y - hl.Pivot[1]));
            Assert.True(r < hl.FaceRadius, $"hand off the small dial: {p}");
            Assert.True(p.Z > hl.Pivot[2] - 0.001f);
        }

        var bl = BirdLayout.Parse(File.ReadAllText(Asset(Skins.Cuckoo.BirdLayout!)))!;
        var bird = HgmMesh.Read(File.ReadAllBytes(Asset(Skins.Cuckoo.BirdMesh!)));
        Assert.Equal(new[] { "Bird" }, bird.BoneNames);
        Assert.True(bl.Out[2] > 0.1f, "slides out towards the front (+Z)");
        Assert.True(bird.Triangles.Length / 3 < 1000);
    }

    [Fact]
    public void AllSkinsHaveTextsAndDistinctPrefabs()
    {
        var e = Texts.Entries(new LastGrainSettings());
        foreach (var s in Skins.All) Assert.Contains(e, x => x.Key == s.NameKey);
        Assert.Equal(Skins.All.Count, Skins.All.Select(s => Ids.Fnv1a(s.HashSeed)).Distinct().Count());
        Assert.Equal(1002, Skins.Restore(1002, _ => true));
        Assert.Equal(1000, Skins.Restore(1003, id => id != 1003));
    }
}
