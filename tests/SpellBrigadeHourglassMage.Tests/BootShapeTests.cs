using System;
using System.IO;
using System.Linq;
using SpellBrigadeHourglassMage.Core;
using Xunit;

namespace SpellBrigadeHourglassMage.Tests;

/// <summary>
/// 0.8.12: the skins' boots ride their feet rigidly. Every frame of every clip, each boot below its cuff (the top
/// 5 cm blends into the shin) is skinned like the game and taken into its foot bone's space; its bounding box there
/// stays within 3 % of the rest pose's. (In 0.8.11 they were split between the foot, the shin and the pelvis and swelled by 21-35 % in the run.)
/// </summary>
public class BootShapeTests
{

    private static string Asset(string f) => Path.Combine(HgmMeshTests.RepoRoot(), "assets", f);

    /// <summary>Per skin: Blender z (Unity y) below which the boot is rigid on its foot (the cuff blend starts there:
    /// the boots= rule in tools/blender/skins/build_menu.sh minus 5 cm).</summary>
    [Theory]
    [InlineData("PocketWatch", 0.12f)]
    [InlineData("Candle", 0.185f)]
    [InlineData("Cuckoo", 0.185f)]
    public void BootsKeepTheirShapeInEveryClip(string key, float belowCuff)
    {
        var skin = Skins.All.First(s => s.Key == key);
        var mesh = HgmMesh.Read(File.ReadAllBytes(Asset(skin.MeshFile)));
        var hga = HgaFile.Read(File.ReadAllBytes(Asset(skin.AnimFile)));
        int[] remap = mesh.RemapBones(hga.Bones.Select(b => b.Name).ToList());   // per weight slot
        var toBone = Enumerable.Range(0, hga.BoneCount).Select(hga.ModelToBone).ToArray();

        foreach (var (side, sign) in new[] { ("L", -1f), ("R", 1f) })      // Unity x = -Blender x: his left is -x
        {
            int foot = hga.IndexOf($"Foot.{side}"), shin = hga.IndexOf($"Shin.{side}");
            var boot = Enumerable.Range(0, mesh.VertexCount).Where(v =>
            {
                var p = mesh.Positions[v];
                if (p.Y >= belowCuff || p.X * sign <= 0.02f) return false;
                int best = 0;
                for (int k = 1; k < 4; k++) if (mesh.Weights[v * 4 + k] > mesh.Weights[v * 4 + best]) best = k;
                int b = remap[v * 4 + best];
                return b == foot || b == shin;
            }).ToArray();
            Assert.True(boot.Length > 30, $"{side} boot: only {boot.Length} vertices found");

            var rest = Box(boot.Select(v => Apply(toBone[foot], mesh.Positions[v])));
            foreach (var clip in hga.Clips.Values)
            {
                var pose = new BonePose[hga.BoneCount];
                for (int f = 0; f < clip.Frames; f++)
                {
                    hga.Sample(clip, f / clip.Fps, pose);
                    var (rot, pos) = World(hga, pose);
                    var inv = new Q(-rot[foot].X, -rot[foot].Y, -rot[foot].Z, rot[foot].W);
                    var box = Box(boot.Select(v =>
                    {
                        var w = Skin(mesh, remap, toBone, rot, pos, v);
                        return inv.Rotate(w - pos[foot]);
                    }));
                    for (int a = 0; a < 3; a++)
                        Assert.True(MathF.Abs(box[a] - rest[a]) <= 0.03f * rest[a],
                            $"{clip.Name} frame {f}: {side} boot box axis {a} is {box[a]:0.000} against {rest[a]:0.000} at rest");
                }
            }
        }
    }

    internal static V3 Apply(BonePose t, V3 v)
    {
        var r = t.Rot.Rotate(v);
        return new V3(r.X + t.Pos.X, r.Y + t.Pos.Y, r.Z + t.Pos.Z);
    }

    internal static (Q[] rot, V3[] pos) World(HgaFile hga, BonePose[] pose)
    {
        var rot = new Q[hga.BoneCount]; var pos = new V3[hga.BoneCount];
        for (int i = 0; i < hga.BoneCount; i++)
        {
            int p = hga.Bones[i].Parent;
            if (p < 0) { rot[i] = pose[i].Rot; pos[i] = pose[i].Pos; continue; }
            rot[i] = rot[p] * pose[i].Rot;
            var d = rot[p].Rotate(pose[i].Pos);
            pos[i] = new V3(pos[p].X + d.X, pos[p].Y + d.Y, pos[p].Z + d.Z);
        }

        return (rot, pos);
    }

    internal static V3 Skin(HgmMesh mesh, int[] remap, BonePose[] toBone, Q[] rot, V3[] pos, int v)
    {
        float x = 0, y = 0, z = 0;
        for (int k = 0; k < 4; k++)
        {
            float w = mesh.Weights[v * 4 + k];
            int b = remap[v * 4 + k];                   // RemapBones gives each weight slot its HGA bone
            if (w <= 0f || b < 0) continue;
            var local = Apply(toBone[b], mesh.Positions[v]);
            var r = rot[b].Rotate(local);
            x += w * (r.X + pos[b].X); y += w * (r.Y + pos[b].Y); z += w * (r.Z + pos[b].Z);
        }

        return new V3(x, y, z);
    }

    private static float[] Box(System.Collections.Generic.IEnumerable<V3> pts)
    {
        float[] lo = { float.MaxValue, float.MaxValue, float.MaxValue }, hi = { float.MinValue, float.MinValue, float.MinValue };
        foreach (var p in pts)
        {
            var a = new[] { p.X, p.Y, p.Z };
            for (int i = 0; i < 3; i++) { lo[i] = MathF.Min(lo[i], a[i]); hi[i] = MathF.Max(hi[i], a[i]); }
        }

        return new[] { hi[0] - lo[0], hi[1] - lo[1], hi[2] - lo[2] };
    }
}
