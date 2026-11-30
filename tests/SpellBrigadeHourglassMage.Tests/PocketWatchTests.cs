namespace SpellBrigadeHourglassMage.Tests;

using System;
using System.IO;
using System.Linq;
using SpellBrigadeHourglassMage.Core;
using Xunit;

public class ClockHandsMotionTests
{
    private static float Diff(float a, float b) => Math.Abs(((a - b) % 360f + 540f) % 360f - 180f);

    [Fact]
    public void StartsAtTenPastTen()
    {
        var m = new ClockHandsMotion();
        m.Update(0f);
        Assert.Equal(60f, m.Minute);
        Assert.Equal(305f, m.Hour);
    }

    [Fact]
    public void MinuteTicksOneStepPerSecondHourCreeps()
    {
        var m = new ClockHandsMotion();
        for (int i = 0; i < 300; i++) m.Update(0.01f); // 3 s
        m.Update(0.5f);                                // well after the third tick landed
        Assert.True(Diff(m.Minute, 60f + 18f) < 0.01f, $"minute {m.Minute}");
        Assert.True(Diff(m.Hour, 305f + 1.5f) < 0.01f, $"hour {m.Hour}");
    }

    [Fact]
    public void TickOvershootsALittleThenLands()
    {
        var m = new ClockHandsMotion();
        m.Update(1.0f);           // first tick starts
        float peak = 0;
        for (int i = 0; i < 30; i++)
        {
            m.Update(0.01f);
            peak = Math.Max(peak, m.Minute - 60f);
        }

        Assert.InRange(peak, 6.1f, 7f); // small overshoot past the 6 degree step
        Assert.True(Math.Abs(m.Minute - 66f) < 0.01f);
    }

    [Fact]
    public void ShowSpinsSnapsOntoTwelveThenTicksFromThere()
    {
        var m = new ClockHandsMotion();
        m.Update(3.5f);                                     // somewhere after 10:10
        m.Show(1.8f);
        m.Update(0.1f);
        Assert.Equal(ClockHandsMotion.Phase.Showing, m.State);
        m.Update(ClockHandsMotion.ShowDelay + ClockHandsMotion.ShowSpinTime - 0.1f - 0.001f);
        Assert.InRange(m.Minute, 0f, ClockHandsMotion.ShowSnapBack + 1f);   // came out of the spin just past 12
        m.Update(ClockHandsMotion.ShowSnapTime + 0.01f);
        Assert.Equal(ClockHandsMotion.Phase.Frozen, m.State);
        Assert.Equal(0f, m.Minute, 3);
        Assert.Equal(0f, m.Hour, 3);
        m.Update(1f);                                       // past the hold: ticking from 12:00
        Assert.Equal(ClockHandsMotion.Phase.Ticking, m.State);
        m.Update(1.5f);
        Assert.Equal(ClockHandsMotion.Step, m.Minute, 2);
    }

    [Fact]
    public void RewindSpinsBackTwoTurnsFreezesThenTicksOn()
    {
        var m = new ClockHandsMotion();
        m.Update(2.5f);
        float min0 = m.Minute, hour0 = m.Hour;
        m.Rewind(6f);
        m.Update(0.15f);
        Assert.Equal(ClockHandsMotion.Phase.Rewinding, m.State);
        float travelled = 0, prev = min0;
        for (int i = 0; i < 45; i++)
        {
            m.Update(0.01f);
            travelled += (prev - m.Minute + 540f) % 360f - 180f; // backwards = positive
            prev = m.Minute;
        }

        Assert.True(travelled > 0, "hands go backwards");
        m.Update(0.2f);                       // 0.6 s rewind done
        Assert.Equal(ClockHandsMotion.Phase.Frozen, m.State);
        Assert.True(Diff(m.Minute, min0) < 0.01f && Diff(m.Hour, hour0) < 0.01f, "two full turns end where they started");
        m.Update(3f);
        Assert.Equal(ClockHandsMotion.Phase.Frozen, m.State);
        Assert.True(Diff(m.Minute, min0) < 0.01f, "still while the slow lasts");
        m.Update(2.5f);                       // past 6 s
        Assert.Equal(ClockHandsMotion.Phase.Ticking, m.State);
        m.Update(1.5f);
        Assert.True(Diff(m.Minute, min0 + 6f) < 0.01f, "ticks on from where it stopped");
    }

    [Fact]
    public void FullRewindTravelIsTwoTurns()
    {
        var m = new ClockHandsMotion();
        m.Rewind(0f);
        double total = 0, prev = m.Minute;
        for (int i = 0; i < 600; i++)
        {
            m.Update(0.001f);
            double d = (prev - m.Minute + 540.0) % 360.0 - 180.0;
            total += d;
            prev = m.Minute;
        }

        Assert.InRange(total, 715, 725);
    }

    [Fact]
    public void WrapsIntoRange()
    {
        Assert.Equal(350f, ClockHandsMotion.Wrap(-10f));
        Assert.Equal(10f, ClockHandsMotion.Wrap(730f));
        Assert.Equal(0f, ClockHandsMotion.EaseInOut(0f));
        Assert.Equal(1f, ClockHandsMotion.EaseInOut(1f), 4);
        Assert.Equal(1f, ClockHandsMotion.EaseOutBack(1f), 4);
    }
}

public class SkinsTests
{
    [Fact]
    public void IdsAreDistinctAndModded()
    {
        Assert.Equal(1000, Skins.Sandglass.SkinId);
        Assert.Equal(1001, Skins.PocketWatch.SkinId);
        Assert.True(Skins.IsOurs(1001));
        Assert.False(Skins.IsOurs(117));
        Assert.Equal(Skins.All.Count, Skins.All.Select(s => s.SkinId).Distinct().Count());
        Assert.Equal(Skins.All.Count, Skins.All.Select(s => s.PrefabName).Distinct().Count());
        Assert.Equal(Skins.All.Count, Skins.All.Select(s => s.NameKey).Distinct().Count());
    }

    [Fact]
    public void SandglassKeepsItsHashAndKeys()
    {
        Assert.Equal(Ids.HashSeed, Skins.Sandglass.HashSeed);
        Assert.Equal(Texts.SkinNameKey, Skins.Sandglass.NameKey);
        Assert.Equal(Texts.SkinDescriptionKey, Skins.Sandglass.DescriptionKey);
        Assert.NotEqual(Ids.Fnv1a(Skins.Sandglass.HashSeed), Ids.Fnv1a(Skins.PocketWatch.HashSeed));
    }

    [Fact]
    public void SecondPrefabAvoidsTheFirstsHash()
    {
        var taken = new System.Collections.Generic.HashSet<uint> { Ids.Fnv1a(Skins.PocketWatch.HashSeed) };
        var h = Ids.PickFreeHash(taken, Skins.PocketWatch.HashSeed);
        Assert.DoesNotContain(h, taken);
    }

    [Fact]
    public void RestoreFallsBackWhenSwitchedOffOrUnknown()
    {
        Assert.Equal(1001, Skins.Restore(1001, _ => true));
        Assert.Equal(1000, Skins.Restore(1001, _ => false));
        Assert.Equal(1000, Skins.Restore(117, _ => true));
        Assert.Equal(1000, Skins.Restore(1000, _ => false));
    }

    [Fact]
    public void SkinTextsAreAdded()
    {
        var e = Texts.Entries(new LastGrainSettings());
        Assert.Equal("Pocket Watch", e.Single(x => x.Key == "Skin_HourglassMage_1").Text);
        Assert.Contains(e, x => x.Key == "Skin_Description_HourglassMage_1");
    }
}

public class PocketWatchAssetTests
{
    private static string Asset(string f) => Path.Combine(HgmMeshTests.RepoRoot(), "assets", f);

    [Fact]
    public void RigHasHoratiosBonesAndClips()
    {
        var own = HgaFile.Read(File.ReadAllBytes(Asset(Skins.Sandglass.AnimFile)));
        var pw = HgaFile.Read(File.ReadAllBytes(Asset(Skins.PocketWatch.AnimFile)));
        Assert.Equal(own.Bones.Select(b => (b.Name, b.Parent)), pw.Bones.Select(b => (b.Name, b.Parent)));
        Assert.Equal(own.Clips.Keys.OrderBy(k => k), pw.Clips.Keys.OrderBy(k => k));
        foreach (var k in own.Clips.Keys)
        {
            if (k == "Select") continue;   // 0.8.5: the Pocket Watch has its own select clip (presenting the watch)
            Assert.Equal(own.Clips[k].Frames, pw.Clips[k].Frames);
            Assert.Equal(own.Clips[k].Loop, pw.Clips[k].Loop);
        }
    }

    [Fact]
    public void MeshIsLowPolyWeightedToTheRig()
    {
        var m = HgmMesh.Read(File.ReadAllBytes(Asset(Skins.PocketWatch.MeshFile)));
        var a = HgaFile.Read(File.ReadAllBytes(Asset(Skins.PocketWatch.AnimFile)));
        Assert.InRange(m.Triangles.Length / 3, 5000, 7000);
        Assert.All(m.BoneNames, n => Assert.True(a.IndexOf(n) >= 0, n));
        var (min, max) = m.Bounds();
        Assert.InRange(max.Y - min.Y, 2.0f, 2.2f);   // Horatio's height
        Assert.InRange(min.Y, -0.01f, 0.01f);        // feet on the ground
        Assert.True(m.FrontFacingShare() > 0.9f);
    }

    [Fact]
    public void ModelToBoneIsTheBindpose()
    {
        var a = HgaFile.Read(File.ReadAllBytes(Asset(Skins.PocketWatch.AnimFile)));
        int head = a.IndexOf("Head");
        var t = a.ModelToBone(head);
        var bp = a.Bones[head].Bindpose;
        var p = new V3(0.1f, 1.3f, 0.2f);
        var r = t.Rot.Rotate(p);
        var got = new V3(r.X + t.Pos.X, r.Y + t.Pos.Y, r.Z + t.Pos.Z);
        var want = new V3(bp[0] * p.X + bp[1] * p.Y + bp[2] * p.Z + bp[3], bp[4] * p.X + bp[5] * p.Y + bp[6] * p.Z + bp[7],
            bp[8] * p.X + bp[9] * p.Y + bp[10] * p.Z + bp[11]);
        Assert.True(Math.Abs(got.X - want.X) < 1e-4 && Math.Abs(got.Y - want.Y) < 1e-4 && Math.Abs(got.Z - want.Z) < 1e-4, $"{got} vs {want}");
    }

    [Fact]
    public void HandsSitOnTheFace()
    {
        var l = ClockHandsLayout.Parse(File.ReadAllText(Asset(Skins.PocketWatch.HandsLayout!)))!;
        Assert.NotNull(l);
        var h = HgmMesh.Read(File.ReadAllBytes(Asset(Skins.PocketWatch.HandsMesh!)));
        Assert.Equal(new[] { "HandHour", "HandMinute" }, h.BoneNames.OrderBy(n => n));
        Assert.True(File.Exists(Asset(Skins.PocketWatch.HandsTexture!)));
        // in front of the face (towards +Z, the character's front), within the face's radius of the pivot
        foreach (var p in h.Positions)
        {
            Assert.True(p.Z > l.Pivot[2] - 0.001f, $"behind the face: {p}");
            float r = MathF.Sqrt((p.X - l.Pivot[0]) * (p.X - l.Pivot[0]) + (p.Y - l.Pivot[1]) * (p.Y - l.Pivot[1]));
            Assert.True(r < l.FaceRadius, $"off the face: {p}");
        }

        Assert.Equal(1f, l.Normal[2], 3);
    }

    [Fact]
    public void BadLayoutIsNull() => Assert.Null(ClockHandsLayout.Parse("{oops"));
}
