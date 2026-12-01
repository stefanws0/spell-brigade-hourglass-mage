using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpellBrigadeHourglassMage.Core;
using Xunit;

namespace SpellBrigadeHourglassMage.Tests;

/// <summary>
/// 0.8.16: the Pocket Watch's chain follows the head through the Flip. The strand from the crown to the right shoulder
/// is freed from the watch's side and blends from the Head to the Chest along its length
/// (tools/blender/skins/chain_follow.py), so the Flip's 180-degree turn of the head no longer pulls the 25 cm between
/// the watch and the shoulder into a gold shard (26.8x before). Every frame of every clip, skinned like the game, no
/// edge touching the strand grows past 2x its rest length.
/// </summary>
public class ChainStretchTests
{
    private static string Asset(string f) => Path.Combine(HgmMeshTests.RepoRoot(), "assets", f);

    [Fact]
    public void PocketWatchChainStaysWithinTwiceItsLengthInEveryClip()
    {
        var mesh = HgmMesh.Read(File.ReadAllBytes(Asset(Skins.PocketWatch.MeshFile)));
        var hga = HgaFile.Read(File.ReadAllBytes(Asset(Skins.PocketWatch.AnimFile)));
        int[] remap = mesh.RemapBones(hga.Bones.Select(b => b.Name).ToList());
        var toBone = Enumerable.Range(0, hga.BoneCount).Select(hga.ModelToBone).ToArray();
        int head = hga.IndexOf("Head"), chest = hga.IndexOf("Chest");

        // the strand: blended between the Head and the Chest only, on his right (Unity +x) above the collar
        bool[] strand = new bool[mesh.VertexCount];
        for (int v = 0; v < mesh.VertexCount; v++)
        {
            float h = 0, c = 0;
            for (int k = 0; k < 4; k++)
            {
                if (remap[v * 4 + k] == head) h += mesh.Weights[v * 4 + k];
                if (remap[v * 4 + k] == chest) c += mesh.Weights[v * 4 + k];
            }
            var p = mesh.Positions[v];
            strand[v] = p.X > 0.1f && p.Y > 0.9f && h > 0.01f && h < 0.99f && c > 0.01f && h + c > 0.98f;
        }
        Assert.True(strand.Count(s => s) > 150, $"only {strand.Count(s => s)} chain vertices blend from the Head to the Chest");

        var edges = new HashSet<(int, int)>();
        var t = mesh.Triangles;
        for (int i = 0; i < t.Length; i += 3)
            for (int k = 0; k < 3; k++)
            {
                int a = t[i + k], b = t[i + (k + 1) % 3];
                if ((strand[a] || strand[b]) && Dist(mesh.Positions[a], mesh.Positions[b]) > 0.004f)
                    edges.Add(a < b ? (a, b) : (b, a));
            }

        foreach (var clip in hga.Clips.Values)
        {
            var pose = new BonePose[hga.BoneCount];
            float worst = 0; int worstFrame = 0;
            for (int f = 0; f < clip.Frames; f++)
            {
                hga.Sample(clip, f / clip.Fps, pose);
                var (rot, pos) = BootShapeTests.World(hga, pose);
                var cache = new Dictionary<int, V3>();
                V3 At(int v) => cache.TryGetValue(v, out var w) ? w : cache[v] = BootShapeTests.Skin(mesh, remap, toBone, rot, pos, v);
                foreach (var (a, b) in edges)
                {
                    float r = Dist(At(a), At(b)) / Dist(mesh.Positions[a], mesh.Positions[b]);
                    if (r > worst) { worst = r; worstFrame = f; }
                }
            }
            Assert.True(worst <= 2f, $"{clip.Name}: a chain edge stretches {worst:0.00}x at frame {worstFrame}");
        }
    }

    private static float Dist(V3 a, V3 b) =>
        MathF.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y) + (a.Z - b.Z) * (a.Z - b.Z));
}
