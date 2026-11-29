namespace SpellBrigadeHourglassMage.Game;

using System;
using System.Collections.Generic;
using System.IO;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Core;
using UnityEngine;

/// <summary>
/// Builds the Hourglass Mage's Mesh and Material at runtime from the files next to the DLL (HourglassMage.hgm and
/// HourglassMage.png) and puts them on a donor SkinnedMeshRenderer (Eugenie's), keeping her skeleton and animator.
/// </summary>
internal static class ModelAssets
{
    public const string MeshFile = "HourglassMage.hgm";
    public const string TextureFile = "HourglassMage.png";

    private static HgmMesh? _hgm;
    private static Texture2D? _texture;
    private static bool _failed;

    // one Mesh per distinct donor bone order, one Material per donor material
    private static readonly Dictionary<string, Mesh> Meshes = new();
    private static readonly Dictionary<string, Material> Materials = new();

    public static string Folder => Path.GetDirectoryName(typeof(ModelAssets).Assembly.Location) ?? ".";

    public static bool Load()
    {
        if (_hgm != null) return true;
        if (_failed) return false;
        try
        {
            var meshPath = Path.Combine(Folder, MeshFile);
            _hgm = HgmMesh.Read(File.ReadAllBytes(meshPath));
            var (min, max) = _hgm.Bounds();
            ModLog.Info($"Model: {_hgm.VertexCount} vertices, {_hgm.Triangles.Length / 3} triangles, {_hgm.BoneNames.Length} bones, " +
                        $"bounds {min}..{max}, front-facing {_hgm.FrontFacingShare():P0}.");
            return true;
        }
        catch (Exception ex)
        {
            _failed = true;
            ModLog.Error($"Could not read {MeshFile} next to the mod's DLL ({Folder}): {ex.Message}. The Hourglass Mage will look like Eugenie.");
            return false;
        }
    }

    private static Texture2D? Texture()
    {
        if (_texture != null) return _texture;
        var path = Path.Combine(Folder, TextureFile);
        if (!File.Exists(path))
        {
            ModLog.WarnOnce("tex", $"{TextureFile} not found next to the DLL; the model keeps Eugenie's colours.");
            return null;
        }

        ModLog.Step("ModelAssets: LoadImage");
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
        if (!ImageConversion.LoadImage(tex, (Il2CppStructArray<byte>)File.ReadAllBytes(path)))
        {
            ModLog.Error($"{TextureFile} could not be decoded.");
            return null;
        }

        tex.name = "HourglassMage_skin_0_b";
        tex.hideFlags = HideFlags.HideAndDontSave;
        _texture = tex;
        ModLog.Info($"Texture {tex.width}x{tex.height} loaded.");
        return tex;
    }

    /// <summary>Puts the Hourglass Mage's mesh and texture on a SkinnedMeshRenderer that uses Eugenie's skeleton.</summary>
    public static bool Apply(SkinnedMeshRenderer smr, string what)
    {
        if (!Load()) return false;
        try
        {
            var bones = smr.bones;
            if (bones == null || bones.Length == 0)
            {
                ModLog.Warn($"{what}: the renderer has no bones; left unchanged.");
                return false;
            }

            var names = new string[bones.Length];
            for (int i = 0; i < bones.Length; i++) names[i] = bones[i] != null ? bones[i].name : "";
            var key = string.Join("|", names);
            if (!Meshes.TryGetValue(key, out var mesh))
            {
                mesh = BuildMesh(smr, names, bones);
                Meshes[key] = mesh;
            }

            var srcMat = smr.sharedMaterial;
            var matKey = srcMat != null ? srcMat.name : "";
            if (!Materials.TryGetValue(matKey, out var mat))
            {
                mat = srcMat != null ? new Material(srcMat) : null;
                if (mat != null)
                {
                    mat.name = "HourglassMage_skin_0";
                    mat.hideFlags = HideFlags.HideAndDontSave;
                    var tex = Texture();
                    if (tex != null)
                    {
                        // the wizard shader (Shader Graphs/Base) reads its colour map from _Color and _DarkColor
                        if (mat.HasProperty("_Color")) mat.SetTexture("_Color", tex);
                        if (mat.HasProperty("_DarkColor")) mat.SetTexture("_DarkColor", tex);
                    }

                    Materials[matKey] = mat;
                }
            }

            var bounds = smr.localBounds;
            smr.sharedMesh = mesh;
            if (mat != null) smr.sharedMaterial = mat;
            // the hourglass is a bit wider than Eugenie: grow the culling box a little
            bounds.Expand(0.5f);
            smr.localBounds = bounds;
            return true;
        }
        catch (Exception ex)
        {
            ModLog.Error($"{what}: could not apply the Hourglass Mage model: {ex}");
            return false;
        }
    }

    private static Mesh BuildMesh(SkinnedMeshRenderer smr, string[] boneNames, Il2CppReferenceArray<Transform> bones)
    {
        var h = _hgm!;
        ModLog.Step("ModelAssets: BuildMesh");
        var remap = h.RemapBones(boneNames);
        int n = h.VertexCount;

        var mesh = new Mesh { name = "HourglassMage" };
        mesh.hideFlags = HideFlags.HideAndDontSave;
        if (n > 65535) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

        var verts = new Il2CppStructArray<Vector3>(n);
        var normals = new Il2CppStructArray<Vector3>(n);
        var uvs = new Il2CppStructArray<Vector2>(n);
        var weights = new Il2CppStructArray<BoneWeight>(n);
        for (int i = 0; i < n; i++)
        {
            var p = h.Positions[i];
            var q = h.Normals[i];
            verts[i] = new Vector3(p.X, p.Y, p.Z);
            normals[i] = new Vector3(q.X, q.Y, q.Z);
            uvs[i] = new Vector2(h.Uvs[i * 2], h.Uvs[i * 2 + 1]);
            int s = i * 4;
            weights[i] = new BoneWeight
            {
                boneIndex0 = remap[s], weight0 = h.Weights[s],
                boneIndex1 = remap[s + 1], weight1 = h.Weights[s + 1],
                boneIndex2 = remap[s + 2], weight2 = h.Weights[s + 2],
                boneIndex3 = remap[s + 3], weight3 = h.Weights[s + 3],
            };
        }

        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = (Il2CppStructArray<int>)h.Triangles;
        mesh.boneWeights = weights;

        var mode = ModConfig.VertexColors.Value;
        if (mode != VertexColorMode.None)
        {
            var c = mode == VertexColorMode.White ? Color.white : new Color(0, 0, 0, 1);
            var colors = new Il2CppStructArray<Color>(n);
            for (int i = 0; i < n; i++) colors[i] = c;
            mesh.colors = colors;
        }

        mesh.bindposes = BindPoses(smr, bones);
        mesh.RecalculateBounds();
        ModLog.Info($"Built the Hourglass Mage mesh for a {bones.Length}-bone skeleton (mesh bounds {mesh.bounds}).");
        return mesh;
    }

    /// <summary>
    /// The model was weighted to Eugenie's skeleton in her bind pose, so her mesh's bind poses are the right ones (they
    /// keep the animation pivots exactly where the game's clips expect them). Fallback if they can't be read: derive
    /// them from the skeleton as it is now (correct only if it is in the bind pose).
    /// </summary>
    private static Il2CppStructArray<Matrix4x4> BindPoses(SkinnedMeshRenderer smr, Il2CppReferenceArray<Transform> bones)
    {
        try
        {
            var donor = smr.sharedMesh;
            var bp = donor != null ? donor.bindposes : null;
            if (bp != null && bp.Length == bones.Length) return bp;
            ModLog.Warn($"Donor bind poses unusable ({(bp == null ? "null" : bp.Length.ToString())} for {bones.Length} bones); deriving them from the skeleton.");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Donor bind poses unreadable ({ex.Message}); deriving them from the skeleton.");
        }

        var root = smr.transform.localToWorldMatrix;
        var result = new Il2CppStructArray<Matrix4x4>(bones.Length);
        for (int i = 0; i < bones.Length; i++)
            result[i] = bones[i] != null ? bones[i].worldToLocalMatrix * root : Matrix4x4.identity;
        return result;
    }

    /// <summary>The SkinnedMeshRenderer showing Eugenie's body under a model root (gameplay prefab or menu visual).</summary>
    public static SkinnedMeshRenderer? FindBody(GameObject root)
    {
        SkinnedMeshRenderer? best = null;
        foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (smr == null) continue;
            var bones = smr.bones;
            if (bones == null || bones.Length < 30) continue; // skips the effect meshes (0 bones)
            if (best == null || bones.Length > best.bones.Length) best = smr;
        }

        return best;
    }
}
