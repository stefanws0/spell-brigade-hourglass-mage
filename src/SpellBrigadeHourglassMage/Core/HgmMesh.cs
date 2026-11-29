namespace SpellBrigadeHourglassMage.Core;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

/// <summary>A 3-component vector without Unity, so the mesh code can be unit-tested.</summary>
public readonly struct V3
{
    public readonly float X, Y, Z;

    public V3(float x, float y, float z)
    {
        X = x;
        Y = y;
        Z = z;
    }

    public static V3 operator -(V3 a, V3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

    public static V3 Cross(V3 a, V3 b) => new(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

    public static float Dot(V3 a, V3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    public override string ToString() => $"({X:0.###}, {Y:0.###}, {Z:0.###})";
}

/// <summary>
/// The Hourglass Mage's skinned mesh, read from the mod's HGM1 file (written by tools/blender/export_hgm.py) and
/// converted to Unity's space.
///
/// The file stores Blender coordinates (Z up, right-handed). The donor model reached Blender through glTF: AssetRipper
/// mirrored Unity's X to get glTF (right-handed, Y up), and Blender's glTF importer maps glTF (x, y, z) to Blender
/// (x, -z, y). Undoing both: Unity = (-bx, bz, -by). That mirror flips handedness, so the triangle winding is reversed
/// as well. UVs need no change: Blender and Unity both have V pointing up.
/// </summary>
public sealed class HgmMesh
{
    public const int MaxBonesPerVertex = 4;

    public string[] BoneNames = Array.Empty<string>();
    public V3[] Positions = Array.Empty<V3>();
    public V3[] Normals = Array.Empty<V3>();
    public float[] Uvs = Array.Empty<float>(); // u0, v0, u1, v1, …

    /// <summary>4 per vertex; index into <see cref="BoneNames"/>, -1 = unused slot.</summary>
    public int[] BoneIndices = Array.Empty<int>();

    /// <summary>4 per vertex, summing to 1.</summary>
    public float[] Weights = Array.Empty<float>();

    /// <summary>Triangles in Unity winding.</summary>
    public int[] Triangles = Array.Empty<int>();

    public int VertexCount => Positions.Length;

    public static V3 BlenderToUnity(float x, float y, float z) => new(-x, z, -y);

    public static HgmMesh Read(byte[] data)
    {
        using var r = new BinaryReader(new MemoryStream(data));
        var magic = Encoding.ASCII.GetString(r.ReadBytes(4));
        if (magic != "HGM1") throw new InvalidDataException($"Not an HGM1 file (magic '{magic}').");
        int version = r.ReadInt32(), nv = r.ReadInt32(), ni = r.ReadInt32(), nb = r.ReadInt32();
        if (version != 1) throw new InvalidDataException($"Unsupported HGM version {version}.");
        if (nv <= 0 || ni <= 0 || ni % 3 != 0 || nb <= 0 || nb > 512)
            throw new InvalidDataException($"Bad HGM header: {nv} vertices, {ni} indices, {nb} bones.");

        var m = new HgmMesh { BoneNames = new string[nb] };
        for (int i = 0; i < nb; i++) m.BoneNames[i] = Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));

        m.Positions = new V3[nv];
        m.Normals = new V3[nv];
        m.Uvs = new float[nv * 2];
        m.BoneIndices = new int[nv * 4];
        m.Weights = new float[nv * 4];
        for (int v = 0; v < nv; v++)
        {
            m.Positions[v] = BlenderToUnity(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            m.Normals[v] = BlenderToUnity(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            m.Uvs[v * 2] = r.ReadSingle();
            m.Uvs[v * 2 + 1] = r.ReadSingle();
            for (int k = 0; k < 4; k++)
            {
                int b = r.ReadInt32();
                if (b < -1 || b >= nb) throw new InvalidDataException($"Vertex {v} uses bone {b} of {nb}.");
                m.BoneIndices[v * 4 + k] = b;
            }

            for (int k = 0; k < 4; k++) m.Weights[v * 4 + k] = r.ReadSingle();
        }

        m.Triangles = new int[ni];
        for (int t = 0; t < ni; t += 3)
        {
            int a = r.ReadInt32(), b = r.ReadInt32(), c = r.ReadInt32();
            if ((uint)a >= nv || (uint)b >= nv || (uint)c >= nv) throw new InvalidDataException($"Triangle {t / 3} is out of range.");
            // mirror => reverse winding
            m.Triangles[t] = a;
            m.Triangles[t + 1] = c;
            m.Triangles[t + 2] = b;
        }

        return m;
    }

    /// <summary>
    /// Maps this file's bone list onto a target skeleton's bone order (the donor SkinnedMeshRenderer's bones[]).
    /// Returns, per vertex slot, the index into the target list. Throws if a bone that carries weight is missing.
    /// </summary>
    public int[] RemapBones(IReadOnlyList<string> targetBoneNames)
    {
        var lookup = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < targetBoneNames.Count; i++) lookup.TryAdd(targetBoneNames[i], i);
        var map = new int[BoneNames.Length];
        var missing = new List<string>();
        for (int i = 0; i < BoneNames.Length; i++)
        {
            if (lookup.TryGetValue(BoneNames[i], out var t)) map[i] = t;
            else
            {
                map[i] = -1;
                missing.Add(BoneNames[i]);
            }
        }

        var result = new int[BoneIndices.Length];
        for (int s = 0; s < BoneIndices.Length; s++)
        {
            int b = BoneIndices[s];
            if (b < 0 || Weights[s] <= 0f)
            {
                result[s] = 0;
                continue;
            }

            if (map[b] < 0) throw new InvalidDataException($"Bone '{BoneNames[b]}' is not in the target skeleton.");
            result[s] = map[b];
        }

        return result;
    }

    /// <summary>Axis-aligned bounds of the positions (Unity space).</summary>
    public (V3 Min, V3 Max) Bounds()
    {
        float x0 = float.MaxValue, y0 = float.MaxValue, z0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue, z1 = float.MinValue;
        foreach (var p in Positions)
        {
            x0 = Math.Min(x0, p.X); y0 = Math.Min(y0, p.Y); z0 = Math.Min(z0, p.Z);
            x1 = Math.Max(x1, p.X); y1 = Math.Max(y1, p.Y); z1 = Math.Max(z1, p.Z);
        }

        return (new V3(x0, y0, z0), new V3(x1, y1, z1));
    }

    /// <summary>
    /// Share of triangles whose Unity face normal, cross(b - a, c - a), points the same way as the vertex normals.
    /// Close to 1 means the winding matches Unity's front faces; close to 0 means it is inside out.
    /// </summary>
    public float FrontFacingShare()
    {
        int ok = 0, n = Triangles.Length / 3;
        for (int t = 0; t < Triangles.Length; t += 3)
        {
            V3 a = Positions[Triangles[t]], b = Positions[Triangles[t + 1]], c = Positions[Triangles[t + 2]];
            var face = V3.Cross(b - a, c - a);
            var nn = Normals[Triangles[t]];
            if (V3.Dot(face, nn) > 0) ok++;
        }

        return n == 0 ? 0 : ok / (float)n;
    }
}
