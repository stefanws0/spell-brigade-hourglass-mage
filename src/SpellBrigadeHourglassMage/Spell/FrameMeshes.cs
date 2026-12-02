namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using System.IO;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Core;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;

/// <summary>
/// The solid frames of Borrowed Time, the way vanilla spells build theirs: a painted lit mesh (here Stefan's Meshy
/// pocket-watch case and cog, decimated and baked by tools/blender/meshy_static_lowpoly.py into the mod's HGM1 format,
/// shipped next to the DLL as BorrowedTimeWatch.hgm/.png/_em.png and BorrowedTimeCog.*), in the Sawblade's own lit
/// "PlantSpell" shader with an emission map that makes the bright edges glow gold like the Sawblade's (_EmissionColor
/// (4, 2.84, 0)). When a file is missing the code-built <see cref="Solids"/> frame is used instead.
/// Each mesh is normalised: the watch case to radius 1 round the centre of its round part (the crown sticks out at +Y),
/// the cog to radius 1; both face -Z (the camera side of the mod's billboards).
/// </summary>
internal static class FrameMeshes
{
    public const string WatchName = "BorrowedTimeWatch", CogName = "BorrowedTimeCog";

    /// <summary>Inner radius of the Meshy watch's face (where the field goes) and of the cog's ring (radius 1 = the part).</summary>
    public const float WatchFace = 0.78f, CogHole = 0.72f;

    private static readonly Dictionary<string, Mesh?> Meshes = new();
    private static readonly Dictionary<string, Material?> Mats = new();
    private static readonly Dictionary<string, float> FaceZs = new();

    /// <summary>The z of the Meshy part's face (its front surface near the centre; -Z is the camera side), 0 for the code frames.</summary>
    public static float FaceZ(string name) => Get(name) != null && FaceZs.TryGetValue(name, out var z) ? z : 0f;
    private static Texture2D? _flatNormal;

    /// <summary>The Meshy mesh (normalised), or null to use the code frame.</summary>
    public static Mesh? Get(string name)
    {
        if (Meshes.TryGetValue(name, out var m)) return m;
        Mesh? mesh = null;
        var path = Path.Combine(TextureFiles.Folder, name + ".hgm");
        if (File.Exists(path))
        {
            try
            {
                mesh = Build(name, HgmMesh.Read(File.ReadAllBytes(path)), name == WatchName);
                ModLog.Info($"Borrowed Time: frame {name}.hgm loaded ({mesh.vertexCount} vertices).");
            }
            catch (Exception ex)
            {
                ModLog.Error($"Borrowed Time: {name}.hgm could not be loaded ({ex.Message}); using the code-built frame.");
            }
        }

        Meshes[name] = mesh;
        return mesh;
    }

    private static Mesh Build(string name, HgmMesh h, bool watch)
    {
        var (min, max) = h.Bounds();
        float r = (max.X - min.X) / 2f;
        if (!watch) r = Math.Max(r, (max.Y - min.Y) / 2f);
        float cx = (min.X + max.X) / 2f;
        float cy = watch ? min.Y + r : (min.Y + max.Y) / 2f;   // the watch: the round case's centre, measured from the bottom
        float cz = (min.Z + max.Z) / 2f;
        float k = r > 0f ? 1f / r : 1f;
        int n = h.VertexCount;
        var v = new Il2CppStructArray<Vector3>(n);
        var nn = new Il2CppStructArray<Vector3>(n);
        var uv = new Il2CppStructArray<Vector2>(n);
        var pos = new float[n * 3];
        float faceZ = 0f;
        for (int i = 0; i < n; i++)
        {
            var p = h.Positions[i];
            float x = (p.X - cx) * k, y = (p.Y - cy) * k, z = (p.Z - cz) * k;
            v[i] = new Vector3(x, y, z);
            pos[i * 3] = x;
            pos[i * 3 + 1] = y;
            pos[i * 3 + 2] = z;
            if (x * x + y * y < 0.36f) faceZ = Math.Min(faceZ, z); // the front of the face, near the centre
            nn[i] = new Vector3(h.Normals[i].X, h.Normals[i].Y, h.Normals[i].Z);
            uv[i] = new Vector2(h.Uvs[i * 2], h.Uvs[i * 2 + 1]);
        }

        FaceZs[name] = faceZ;
        var mesh = MeshBuild.New("HourglassMage_" + name);
        if (n > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = v;
        mesh.normals = nn;
        // Sawblade paint: lay the Sawblade texture's gold bar over the part by radius (its own UVs are for the Meshy texture)
        if (SpellConfig.FrameMaterial.Value == FrameMaterialMode.Sawblade)
        {
            var g = Shapes.GearUv(pos, watch ? WatchFace : CogHole, 1f, 0.05f);
            for (int i = 0; i < n; i++) uv[i] = new Vector2(g[i * 2], g[i * 2 + 1]);
        }

        mesh.uv = uv;
        mesh.triangles = (Il2CppStructArray<int>)h.Triangles;
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>
    /// The painted lit material for a frame: the Sawblade's material (PlantSpell) with the Meshy texture and its glow map
    /// (FrameMaterial = Meshy), or as it is (Sawblade). Null pieces fall back to the Sawblade material / a plain gold.
    /// </summary>
    public static Material? Material(string name)
    {
        if (Mats.TryGetValue(name, out var cached) && cached != null) return cached;
        var m = SpellMaterials.Sawblade("Frame_" + name, 2000);
        bool game = m != null && m.shader != null && m.shader.name.Contains("PlantSpell");
        if (m != null && game && SpellConfig.FrameMaterial.Value == FrameMaterialMode.Meshy && Get(name) != null)
        {
            var col = TextureFiles.Texture(name + ".png");
            var em = TextureFiles.Texture(name + "_em.png");
            if (col != null && m.HasProperty(Props.Id("_Texture2D"))) m.SetTexture(Props.Id("_Texture2D"), col);
            if (em != null && m.HasProperty(Props.Id("_EmmisionTexture"))) m.SetTexture(Props.Id("_EmmisionTexture"), em);
            // the vanilla trick: the emission map (the bright painted highlights) times an HDR gold, like the Sawblade's (4, 2.84, 0)
            // the cog is painted only (0.7.19 review: its glowing body read as a white-gold blob with no teeth or spokes)
            var gold = name == CogName ? Color.black : new Color(3.5f, 2.5f, 0f, 1f);
            if (m.HasProperty(Props.Id("_EmmisionColor"))) m.SetColor(Props.Id("_EmmisionColor"), gold);
            if (m.HasProperty(Props.Id("_EmissionColor"))) m.SetColor(Props.Id("_EmissionColor"), gold);
            if (m.HasProperty(Props.Id("_Normal"))) m.SetTexture(Props.Id("_Normal"), FlatNormal());
            // 0.9.17 round 1 review: the Sawblade material's yellow fresnel edge (_EdgeColor HDR 2, 1.39, 0) outlined every
            // silhouette of the cog, its gaps included, in every element: off on the cog (its element edge is on the tips only)
            if (name == CogName && m.HasProperty(Props.Id("_EdgeColor"))) m.SetColor(Props.Id("_EdgeColor"), Color.black);
        }

        if (game) Mats[name] = m; // until the game's material is in memory, try again next time
        return m;
    }

    private static Texture2D FlatNormal()
    {
        if (_flatNormal != null) return _flatNormal;
        var t = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "HourglassMage_FlatNormal" };
        t.hideFlags = HideFlags.HideAndDontSave;
        var px = new Il2CppStructArray<Color32>(16);
        for (int i = 0; i < 16; i++) px[i] = new Color32(128, 128, 255, 255);
        t.SetPixels32(px);
        t.Apply(false);
        return _flatNormal = t;
    }

    /// <summary>The code-built watch case (radius 1): a rim tube 12 % thick, a crown (box + ring) at 12, studs at 12/3/6/9.</summary>
    public static List<(Solids.Mesh Part, float Inner, float Outer)> CodeWatch()
    {
        const float th = 0.12f;
        var parts = new List<(Solids.Mesh, float, float)> { (Solids.Tube(1f, 0.88f, th, 64), 0.88f, 1f) };
        var crown = Solids.Bar(0.16f, 1.0f, 1.14f, th * 0.9f);
        parts.Add((crown, 1f, 1.14f));
        var ring = Solids.Tube(0.08f, 0.045f, th * 0.6f, 20);
        Offset(ring, 0f, 1.21f);
        parts.Add((ring, 1.13f, 1.29f));
        for (int k = 0; k < 4; k++)
        {
            var stud = Solids.Disc(0.045f, th * 1.25f, 10);
            float a = k * Mathf.PI / 2f;
            Offset(stud, Mathf.Sin(a) * 0.94f, Mathf.Cos(a) * 0.94f);
            parts.Add((stud, 0.88f, 1f));
        }

        return parts;
    }

    public static void Offset(Solids.Mesh m, float dx, float dy)
    {
        for (int i = 0; i < m.Pos.Count; i += 3)
        {
            m.Pos[i] += dx;
            m.Pos[i + 1] += dy;
        }
    }
}
