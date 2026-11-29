namespace SpellBrigadeHourglassMage.Tests;

using System.IO;
using System.Text;
using SpellBrigadeHourglassMage.Core;
using Xunit;

public class HgmMeshTests
{
    /// <summary>Writes an HGM1 file the way tools/blender/export_hgm.py does.</summary>
    internal static byte[] Write(string[] bones, (float[] p, float[] n, float[] uv, int[] b, float[] w)[] verts, int[] idx)
    {
        var ms = new MemoryStream();
        var bw = new BinaryWriter(ms);
        bw.Write(Encoding.ASCII.GetBytes("HGM1"));
        bw.Write(1);
        bw.Write(verts.Length);
        bw.Write(idx.Length);
        bw.Write(bones.Length);
        foreach (var s in bones)
        {
            var b = Encoding.UTF8.GetBytes(s);
            bw.Write(b.Length);
            bw.Write(b);
        }

        foreach (var v in verts)
        {
            foreach (var f in v.p) bw.Write(f);
            foreach (var f in v.n) bw.Write(f);
            foreach (var f in v.uv) bw.Write(f);
            foreach (var i in v.b) bw.Write(i);
            foreach (var f in v.w) bw.Write(f);
        }

        foreach (var i in idx) bw.Write(i);
        return ms.ToArray();
    }

    // A triangle in Blender's XY plane (Z up), counter-clockwise seen from above (+Z), normal +Z.
    private static byte[] Triangle() => Write(new[] { "ROOT", "Head" }, new[]
    {
        (new[] { 0f, 0f, 0f }, new[] { 0f, 0f, 1f }, new[] { 0f, 0f }, new[] { 0, -1, -1, -1 }, new[] { 1f, 0, 0, 0 }),
        (new[] { 1f, 0f, 0f }, new[] { 0f, 0f, 1f }, new[] { 1f, 0f }, new[] { 0, 1, -1, -1 }, new[] { .5f, .5f, 0, 0 }),
        (new[] { 0f, 1f, 0f }, new[] { 0f, 0f, 1f }, new[] { 0f, 1f }, new[] { 1, -1, -1, -1 }, new[] { 1f, 0, 0, 0 }),
    }, new[] { 0, 1, 2 });

    [Fact]
    public void ConvertsBlenderAxesToUnity()
    {
        var m = HgmMesh.Read(Triangle());
        // Blender up (+Z) becomes Unity up (+Y); Blender +X becomes Unity -X; Blender +Y becomes Unity -Z
        Assert.Equal(1f, m.Normals[0].Y);
        Assert.Equal(-1f, m.Positions[1].X);
        Assert.Equal(-1f, m.Positions[2].Z);
        Assert.Equal(0f, m.Positions[2].Y);
    }

    [Fact]
    public void ReversesWindingSoFacesPointAlongTheirNormals()
    {
        var m = HgmMesh.Read(Triangle());
        Assert.Equal(new[] { 0, 2, 1 }, m.Triangles);
        Assert.Equal(1f, m.FrontFacingShare());
    }

    [Fact]
    public void KeepsUvsAndWeights()
    {
        var m = HgmMesh.Read(Triangle());
        Assert.Equal(1f, m.Uvs[5]);
        Assert.Equal(0.5f, m.Weights[4]);
        Assert.Equal(new[] { "ROOT", "Head" }, m.BoneNames);
    }

    [Fact]
    public void RemapsBonesByName()
    {
        var m = HgmMesh.Read(Triangle());
        var map = m.RemapBones(new[] { "Head", "Back", "ROOT" });
        Assert.Equal(2, map[0]); // vertex 0 slot 0 = ROOT
        Assert.Equal(0, map[5]); // vertex 1 slot 1 = Head
        Assert.Equal(0, map[1]); // unused slot -> 0 (weight 0)
    }

    [Fact]
    public void MissingWeightedBoneThrows()
    {
        var m = HgmMesh.Read(Triangle());
        Assert.Throws<InvalidDataException>(() => m.RemapBones(new[] { "ROOT" }));
    }

    [Fact]
    public void RejectsOtherFiles() =>
        Assert.Throws<InvalidDataException>(() => HgmMesh.Read(Encoding.ASCII.GetBytes("glTF0000000000000000")));

    /// <summary>The shipped model: right winding, the donor's height, feet on the ground, all 58 bones.</summary>
    [Fact]
    public void ShippedModelIsAlignedWithTheDonor()
    {
        var path = Path.Combine(RepoRoot(), "assets", "HourglassMage.hgm");
        Assert.True(File.Exists(path), path);
        var m = HgmMesh.Read(File.ReadAllBytes(path));
        Assert.Equal(58, m.BoneNames.Length);
        Assert.True(m.FrontFacingShare() > 0.95f, $"front-facing share {m.FrontFacingShare()}");
        var (min, max) = m.Bounds();
        // IllusionMage's mesh in its SkinnedMeshRenderer's space: y from -0.002 to 2.062, centred on x = 0
        Assert.InRange(min.Y, -0.05f, 0.05f);
        Assert.InRange(max.Y, 1.9f, 2.2f);
        Assert.InRange((min.X + max.X) / 2f, -0.15f, 0.15f);
        for (int v = 0; v < m.VertexCount; v++)
        {
            float w = m.Weights[v * 4] + m.Weights[v * 4 + 1] + m.Weights[v * 4 + 2] + m.Weights[v * 4 + 3];
            Assert.InRange(w, 0.99f, 1.01f);
        }
    }

    internal static string RepoRoot()
    {
        var d = new DirectoryInfo(System.AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "SpellBrigadeHourglassMage.slnx"))) d = d.Parent;
        return d?.FullName ?? ".";
    }
}
