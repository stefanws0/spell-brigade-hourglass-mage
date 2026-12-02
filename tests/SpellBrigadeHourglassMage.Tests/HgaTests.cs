namespace SpellBrigadeHourglassMage.Tests;

using System;
using System.IO;
using System.Linq;
using System.Text;
using SpellBrigadeHourglassMage.Core;
using Xunit;

public class HgaTests
{
    private static void Str(BinaryWriter w, string s)
    {
        var b = Encoding.UTF8.GetBytes(s);
        w.Write(b.Length);
        w.Write(b);
    }

    private static void Pose(BinaryWriter w, float x, Q q)
    {
        w.Write(x); w.Write(0f); w.Write(0f);
        w.Write(q.X); w.Write(q.Y); w.Write(q.Z); w.Write(q.W);
    }

    private static Q RotY(float deg) => new(0, MathF.Sin(deg * MathF.PI / 360f), 0, MathF.Cos(deg * MathF.PI / 360f));

    /// <summary>Two bones (Root, Child at x=1), a 4-frame looping clip turning Root 0/90/180/270° and a 2-frame one-shot.</summary>
    internal static byte[] Synthetic()
    {
        var ms = new MemoryStream();
        var w = new BinaryWriter(ms);
        w.Write(Encoding.ASCII.GetBytes("HGA1"));
        w.Write(1);
        w.Write(2);
        foreach (var (name, parent, x) in new[] { ("Root", -1, 0f), ("Child", 0, 1f) })
        {
            Str(w, name);
            w.Write(parent);
            Pose(w, x, Q.Identity);
            for (int k = 0; k < 16; k++) w.Write(k % 5 == 0 ? 1f : 0f);
        }

        w.Write(2);
        Str(w, "Spin");
        w.Write(4f);
        w.Write(4);
        w.Write((byte)1);
        for (int f = 0; f < 4; f++)
        {
            Pose(w, 0, RotY(90 * f));
            Pose(w, 1, Q.Identity);
        }

        Str(w, "Once");
        w.Write(2f);
        w.Write(2);
        w.Write((byte)0);
        for (int f = 0; f < 2; f++)
        {
            Pose(w, f, Q.Identity);
            Pose(w, 1, Q.Identity);
        }

        return ms.ToArray();
    }

    [Fact]
    public void ReadsBonesAndClips()
    {
        var h = HgaFile.Read(Synthetic());
        Assert.Equal(new[] { "Root", "Child" }, h.Bones.Select(b => b.Name));
        Assert.Equal(0, h.Bones[1].Parent);
        Assert.Equal(1f, h.Clips["Spin"].Length);
        Assert.True(h.Clips["Spin"].Loop);
        Assert.False(h.Clips["Once"].Loop);
    }

    [Fact]
    public void LoopWrapsFromLastFrameToFirst()
    {
        var h = HgaFile.Read(Synthetic());
        var p = new BonePose[2];
        h.Sample(h.Clips["Spin"], 0.875f, p); // halfway between frame 3 (270°) and frame 0 (360°)
        Assert.InRange(Q.AngleDeg(p[0].Rot, RotY(315)), 0, 1f);
        h.Sample(h.Clips["Spin"], 1.25f, p);  // wraps to frame 1
        Assert.InRange(Q.AngleDeg(p[0].Rot, RotY(90)), 0, 1f);
    }

    [Fact]
    public void OneShotHoldsItsLastFrame()
    {
        var h = HgaFile.Read(Synthetic());
        var p = new BonePose[2];
        h.Sample(h.Clips["Once"], 10f, p);
        Assert.Equal(1f, p[0].Pos.X, 4);
        h.Sample(h.Clips["Once"], 0.25f, p);
        Assert.Equal(0.5f, p[0].Pos.X, 4);
    }

    [Fact]
    public void WorldPositionsFollowTheParent()
    {
        var h = HgaFile.Read(Synthetic());
        var p = new BonePose[2];
        h.Sample(h.Clips["Spin"], 0.25f, p); // root turned 90° about Y
        var w = h.WorldPositions(p);
        Assert.InRange(w[1].Z, -1.001f, -0.999f); // +X turned 90° about +Y lands on -Z
    }

    [Fact]
    public void NlerpTakesTheShortWay()
    {
        var a = RotY(10);
        var b = RotY(350);
        var neg = new Q(-b.X, -b.Y, -b.Z, -b.W); // same rotation, other hemisphere
        Assert.InRange(Q.AngleDeg(Q.Nlerp(a, neg, 0.5f), RotY(0)), 0, 0.5f);
    }

    [Fact]
    public void MixerCrossfadesAndFlips()
    {
        var m = new ClipMixer { CrossfadeTime = 0.1f, FlipBlend = 0.1f };
        m.Advance(0.05f, true, 1, 0.7f);
        Assert.Equal(0.5f, m.RunWeight, 3);
        m.Advance(0.2f, true, 2, 0.7f);
        Assert.Equal(1f, m.RunWeight);
        Assert.Equal(0.45f, m.RunTime, 3); // 0.05 + 0.2 * 2
        m.Advance(0.05f, false, 1, 0.7f);
        Assert.Equal(0.5f, m.RunWeight, 3);
        m.PlayFlip();
        m.Advance(0.05f, false, 1, 0.7f);
        Assert.Equal(0.5f, m.FlipWeight(0.7f), 3);
        m.Advance(0.3f, false, 1, 0.7f);
        Assert.Equal(1f, m.FlipWeight(0.7f));
        m.Advance(0.4f, false, 1, 0.7f);
        Assert.Equal(0f, m.FlipWeight(0.7f)); // done
        Assert.Equal(-1f, m.FlipTime);
    }

    [Fact]
    public void HeldFlipStaysPutUntilReleasedOrReplayed()
    {
        var m = new ClipMixer();
        m.HoldFlip(0.3f);
        m.Advance(1f, false, 1, 0.8f);                 // longer than the clip: still held
        Assert.Equal(0.3f, m.FlipTime, 3);
        m.HoldFlip(-1f);
        Assert.Equal(-1f, m.FlipTime);
        m.HoldFlip(0.2f);
        m.PlayFlip();                                   // Last Grain or Select restarts it, and it runs again
        m.Advance(0.1f, false, 1, 0.8f);
        Assert.Equal(0.1f, m.FlipTime, 3);
    }

    [Fact]
    public void FrozenAnimatorStopsTime()
    {
        var m = new ClipMixer();
        m.Advance(0f, true, 1, 0.7f);
        Assert.Equal(0f, m.RunTime);
        Assert.Equal(0f, m.IdleTime);
    }

    // ---------- the shipped skeleton and clips ----------

    private static HgaFile Shipped() =>
        HgaFile.Read(File.ReadAllBytes(Path.Combine(HgmMeshTests.RepoRoot(), "assets", "HourglassMage.hga")));

    [Fact]
    public void ShippedFileHasTheClips()
    {
        var h = Shipped();
        Assert.Equal(20, h.BoneCount);
        Assert.Equal(90, h.Clips["Idle"].Frames); // one slow breath, 3 s
        Assert.True(h.Clips["Idle"].Loop);
        Assert.Equal(0.5333f, h.Clips["Run"].Length, 3); // the game's Move clip is 0.534 s
        Assert.True(h.Clips["Run"].Loop);
        Assert.False(h.Clips["Flip"].Loop);
        Assert.True(h.Clips["MenuIdle"].Loop); // select-screen pose (0.5.1)
        Assert.Equal(168, h.Clips["MenuIdle"].Frames); // 12 ticks of 14 frames, both arms round the dial
        Assert.False(h.Clips["Select"].Loop);
        Assert.Equal(24, h.Clips["Select"].Frames);
        foreach (var n in new[] { "Root", "Pelvis", "Head", "Neck", "Hand.L", "Foot.R", "FlapFront", "FlapBack" }) Assert.True(h.IndexOf(n) >= 0, n);
    }

    /// <summary>Bind poses must be the inverse of the rest skeleton, or the mesh would be offset at rest.</summary>
    [Fact]
    public void BindPosesMatchTheRestSkeleton()
    {
        var h = Shipped();
        var world = h.WorldPositions(h.RestPose());
        for (int i = 0; i < h.BoneCount; i++)
        {
            var m = h.Bones[i].Bindpose; // row-major: bone-space position of the bone's own origin must be ~0
            var p = world[i];
            float x = m[0] * p.X + m[1] * p.Y + m[2] * p.Z + m[3];
            float y = m[4] * p.X + m[5] * p.Y + m[6] * p.Z + m[7];
            float z = m[8] * p.X + m[9] * p.Y + m[10] * p.Z + m[11];
            Assert.True(MathF.Sqrt(x * x + y * y + z * z) < 1e-3f, $"{h.Bones[i].Name}: {x}, {y}, {z}");
        }
    }

    /// <summary>The model faces Unity +Z and stands on y = 0: the toes are in front of the heels, the head is up.</summary>
    [Fact]
    public void SkeletonStandsTheRightWayRound()
    {
        var h = Shipped();
        var w = h.WorldPositions(h.RestPose());
        Assert.True(w[h.IndexOf("Head")].Y > 1.5f);
        Assert.True(w[h.IndexOf("Foot.L")].Y < 0.15f);
        Assert.True(w[h.IndexOf("Hand.L")].X < 0 && w[h.IndexOf("Hand.R")].X > 0); // Unity: .L on -X like Eugenie
        Assert.True(w[h.IndexOf("FlapFront")].Z > w[h.IndexOf("FlapBack")].Z);
    }

    [Theory]
    [InlineData("Idle")]
    [InlineData("Run")]
    public void LoopsAreSeamless(string clip)
    {
        var h = Shipped();
        var c = h.Clips[clip];
        int nb = h.BoneCount;
        float maxStep = 0, wrap = 0;
        for (int f = 0; f < c.Frames; f++)
        {
            int g = (f + 1) % c.Frames;
            float d = 0;
            for (int b = 0; b < nb; b++) d = Math.Max(d, Q.AngleDeg(c.Poses[f * nb + b].Rot, c.Poses[g * nb + b].Rot));
            if (g == 0) wrap = d;
            else maxStep = Math.Max(maxStep, d);
        }

        Assert.True(wrap <= maxStep * 1.25f + 0.5f, $"wrap {wrap:0.0}° vs largest step {maxStep:0.0}°");
    }

    [Fact]
    public void RunHopsLowestWhenAFootLands()
    {
        var h = Shipped();
        var c = h.Clips["Run"];
        int pelvis = h.IndexOf("Pelvis");
        var pose = new BonePose[h.BoneCount];
        var heights = Enumerable.Range(0, c.Frames).Select(f =>
        {
            h.Sample(c, f / c.Fps, pose);
            return h.WorldPositions(pose)[pelvis].Y;
        }).ToArray();
        int low = Array.IndexOf(heights, heights.Min());
        Assert.Contains(low, new[] { 1, 2, 3, 9, 10, 11 }); // contacts at 12.5 % and 62.5 % of 16 frames
    }

    [Fact]
    public void FlipTurnsTheGlassAllTheWayRound()
    {
        var h = Shipped();
        var c = h.Clips["Flip"];
        int head = h.IndexOf("Head");
        var first = c.Poses[head].Rot;
        var last = c.Poses[(c.Frames - 1) * h.BoneCount + head].Rot;
        float most = Enumerable.Range(0, c.Frames).Max(f => Q.AngleDeg(first, c.Poses[f * h.BoneCount + head].Rot));
        Assert.True(most > 150f); // it goes (about) upside down on the way round
        Assert.True(Q.AngleDeg(first, last) < 15f);
    }

    /// <summary>The own-skeleton mesh only uses bones the animation file has, and stands where the skeleton does.</summary>
    [Fact]
    public void OwnMeshFitsTheOwnSkeleton()
    {
        var h = Shipped();
        var m = HgmMesh.Read(File.ReadAllBytes(Path.Combine(HgmMeshTests.RepoRoot(), "assets", "HourglassMage_own.hgm")));
        var map = m.RemapBones(h.Bones.Select(b => b.Name).ToList());
        Assert.All(map, i => Assert.InRange(i, 0, h.BoneCount - 1));
        Assert.True(m.FrontFacingShare() > 0.95f);
        var (min, max) = m.Bounds();
        Assert.InRange(min.Y, -0.05f, 0.05f);
        Assert.InRange(max.Y, 1.9f, 2.2f);
    }
}
