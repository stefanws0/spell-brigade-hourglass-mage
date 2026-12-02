using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using SpellBrigadeHourglassMage.Core;
using Xunit;

namespace SpellBrigadeHourglassMage.Tests;

/// <summary>
/// 0.8.18: in the Pocket Watch's Select clip the presenting right forearm rose through the gold chain hanging in front
/// of the shoulder (63 of 75 frames) and the bow put the hand on the chest under it. Skinned like the game, no chain
/// edge may pass through a forearm or glove triangle in any frame of any select-screen clip (the same check as
/// tools/clip_check.py --arms --chain --cross). Also: the skin is drawn at 0.9 so it covers about as much screen as
/// Horatio.
/// </summary>
public class PocketWatchSelectTests
{
    private static string Asset(string f) => Path.Combine(HgmMeshTests.RepoRoot(), "assets", f);

    [Theory]
    [InlineData("Select")]
    [InlineData("MenuIdle")]
    public void NoArmPassesThroughTheChain(string clipName)
    {
        var mesh = HgmMesh.Read(File.ReadAllBytes(Asset(Skins.PocketWatch.MeshFile)));
        var hga = HgaFile.Read(File.ReadAllBytes(Asset(Skins.PocketWatch.AnimFile)));
        var (tw, th, rgb) = ReadPng(Asset(Skins.PocketWatch.TextureFile));
        int[] remap = mesh.RemapBones(hga.Bones.Select(b => b.Name).ToList());
        var toBone = Enumerable.Range(0, hga.BoneCount).Select(hga.ModelToBone).ToArray();
        int n = mesh.VertexCount;

        // each vertex's main bone
        var dom = new string[n];
        for (int v = 0; v < n; v++)
        {
            int best = 0;
            for (int k = 1; k < 4; k++) if (mesh.Weights[v * 4 + k] > mesh.Weights[v * 4 + best]) best = k;
            int b = remap[v * 4 + best];
            dom[v] = b >= 0 ? hga.Bones[b].Name : "";
        }

        // the chain: gold texels in its region (his right of the middle, from the waist to the watch's lower rim, the front
        // half), not on an arm; Unity model space (+x his right, +y up, -z front)
        var chain = new bool[n];
        for (int v = 0; v < n; v++)
        {
            int px = Math.Clamp((int)(mesh.Uvs[v * 2] * tw), 0, tw - 1), py = Math.Clamp((int)((1 - mesh.Uvs[v * 2 + 1]) * th), 0, th - 1);
            int o = (py * tw + px) * 3;
            float r = rgb[o] / 255f, g = rgb[o + 1] / 255f, bl = rgb[o + 2] / 255f;
            bool gold = r > 0.5f && g > 0.35f && bl < 0.35f && r - bl > 0.35f;
            var p = mesh.Positions[v];
            bool arm = dom[v].StartsWith("UpperArm") || dom[v].StartsWith("LowerArm") || dom[v].StartsWith("Hand");
            chain[v] = gold && !arm && p.X > -0.1f && p.X < 0.5f && p.Y > 0.55f && p.Y < 1.3f && p.Z > -0.05f;
        }

        Assert.True(chain.Count(c => c) > 300, $"only {chain.Count(c => c)} chain vertices found");

        var t = mesh.Triangles;
        var edges = new HashSet<(int, int)>();
        var armTris = new List<int>();
        for (int i = 0; i < t.Length; i += 3)
        {
            int a = t[i], b = t[i + 1], c = t[i + 2];
            if (chain[a] && chain[b] && chain[c])
                foreach (var (x, y) in new[] { (a, b), (b, c), (c, a) }) edges.Add(x < y ? (x, y) : (y, x));
            if (IsArm(dom[a]) && IsArm(dom[b]) && IsArm(dom[c])) armTris.Add(i);
        }

        var clip = hga.Clips[clipName];
        var pose = new BonePose[hga.BoneCount];
        var bad = new List<string>();
        var P = new V3[n];
        for (int f = 0; f < clip.Frames; f++)
        {
            hga.Sample(clip, f / clip.Fps, pose);
            var (rot, pos) = BootShapeTests.World(hga, pose);
            for (int v = 0; v < n; v++) if (chain[v] || IsArm(dom[v])) P[v] = BootShapeTests.Skin(mesh, remap, toBone, rot, pos, v);
            int crossed = edges.Count(e => armTris.Any(i => Crosses(P[e.Item1], P[e.Item2], P[t[i]], P[t[i + 1]], P[t[i + 2]])));
            if (crossed > 0) bad.Add($"frame {f}: {crossed}");
        }

        Assert.True(bad.Count == 0, $"{clipName}: chain edges through an arm in " + string.Join(", ", bad));
    }

    [Fact]
    public void PocketWatchIsDrawnSmallerTheOthersAtFullSize()
    {
        Assert.InRange(Skins.PocketWatch.ModelScale, 0.88f, 0.92f);
        foreach (var s in Skins.All.Where(s => s != Skins.PocketWatch)) Assert.Equal(1f, s.ModelScale);
    }

    private static bool IsArm(string bone) => bone == "LowerArm.L" || bone == "LowerArm.R" || bone == "Hand.L" || bone == "Hand.R";

    /// <summary>Segment o..e through triangle abc (Moller-Trumbore), strictly inside both.</summary>
    private static bool Crosses(V3 o, V3 e, V3 a, V3 b, V3 c)
    {
        var d = Sub(e, o); var e1 = Sub(b, a); var e2 = Sub(c, a);
        var pv = Cross(d, e2); float det = Dot(e1, pv);
        if (MathF.Abs(det) < 1e-12f) return false;
        float inv = 1 / det; var tv = Sub(o, a);
        float u = Dot(tv, pv) * inv; if (u <= 0 || u >= 1) return false;
        var q = Cross(tv, e1); float w = Dot(d, q) * inv; if (w <= 0 || u + w >= 1) return false;
        float s = Dot(e2, q) * inv;
        return s > 0 && s < 1;
    }

    private static V3 Sub(V3 a, V3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    private static float Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    private static V3 Cross(V3 a, V3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

    /// <summary>An 8-bit RGB, non-interlaced PNG (what the skin textures are) as width, height and RGB bytes.</summary>
    internal static (int w, int h, byte[] rgb) ReadPng(string path)
    {
        var d = File.ReadAllBytes(path);
        int w = 0, h = 0, o = 8;
        var idat = new MemoryStream();
        while (o < d.Length)
        {
            int len = (d[o] << 24) | (d[o + 1] << 16) | (d[o + 2] << 8) | d[o + 3];
            string type = System.Text.Encoding.ASCII.GetString(d, o + 4, 4);
            if (type == "IHDR")
            {
                w = (d[o + 8] << 24) | (d[o + 9] << 16) | (d[o + 10] << 8) | d[o + 11];
                h = (d[o + 12] << 24) | (d[o + 13] << 16) | (d[o + 14] << 8) | d[o + 15];
                Assert.True(d[o + 16] == 8 && d[o + 17] == 2 && d[o + 20] == 0, "expected an 8-bit RGB non-interlaced PNG");
            }
            else if (type == "IDAT") idat.Write(d, o + 8, len);
            o += 12 + len;
        }

        idat.Position = 0;
        using var z = new ZLibStream(idat, CompressionMode.Decompress);
        var raw = new MemoryStream(); z.CopyTo(raw);
        var src = raw.ToArray();
        int stride = w * 3;
        var px = new byte[h * stride];
        for (int y = 0; y < h; y++)
        {
            int filter = src[y * (stride + 1)], s0 = y * (stride + 1) + 1, r0 = y * stride;
            for (int x = 0; x < stride; x++)
            {
                int a = x >= 3 ? px[r0 + x - 3] : 0, b = y > 0 ? px[r0 - stride + x] : 0, c = x >= 3 && y > 0 ? px[r0 - stride + x - 3] : 0;
                int pred = filter switch
                {
                    1 => a, 2 => b, 3 => (a + b) / 2,
                    4 => Paeth(a, b, c),
                    _ => 0,
                };
                px[r0 + x] = (byte)(src[s0 + x] + pred);
            }
        }

        return (w, h, px);
    }

    private static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }
}
