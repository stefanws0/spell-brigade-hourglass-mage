namespace SpellBrigadeHourglassMage.Game;

using System;
using System.IO;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Core;
using UnityEngine;

/// <summary>
/// The Hourglass Mage's own skeleton (rig v6): builds the bone hierarchy from HourglassMage.hga next to the game's model,
/// skins HourglassMage_own.hgm to it and hides Eugenie's body. Her Animator keeps running (hidden) as the source of
/// the movement parameters and the footstep events; <see cref="HourglassAnimator"/> plays our clips on our bones.
/// </summary>
internal static class OwnRig
{
    public const string AnimFile = "HourglassMage.hga";
    public const string MeshFile = "HourglassMage_own.hgm";
    public const string ModelName = "HourglassModel";

    private static HgaFile? _hga;
    private static HgmMesh? _hgm;
    private static Mesh? _mesh;
    private static bool _failed;

    public static HgaFile? Anim => Load() ? _hga : null;

    public static bool Load()
    {
        if (_hga != null && _hgm != null) return true;
        if (_failed) return false;
        try
        {
            _hga = HgaFile.Read(File.ReadAllBytes(Path.Combine(TextureFiles.Folder, AnimFile)));
            _hgm = HgmMesh.Read(File.ReadAllBytes(Path.Combine(TextureFiles.Folder, MeshFile)));
            ModLog.Info($"Own rig: {_hga.BoneCount} bones, clips {string.Join(", ", _hga.Clips.Keys)}; mesh {_hgm.VertexCount} vertices.");
            return true;
        }
        catch (Exception ex)
        {
            _failed = true;
            ModLog.Error($"Own rig files ({AnimFile}, {MeshFile}) could not be read: {ex.Message}. Falling back to Eugenie's skeleton.");
            return false;
        }
    }

    private static Mesh BuildMesh()
    {
        if (_mesh != null) return _mesh;
        var h = _hgm!;
        var a = _hga!;
        ModLog.Step("OwnRig: BuildMesh");
        var names = new string[a.BoneCount];
        for (int i = 0; i < names.Length; i++) names[i] = a.Bones[i].Name;
        var remap = h.RemapBones(names);
        var mesh = ModelAssets.MeshFrom(h, remap, "HourglassMage_own");
        var bp = new Il2CppStructArray<Matrix4x4>(a.BoneCount);
        for (int i = 0; i < a.BoneCount; i++)
        {
            var m = a.Bones[i].Bindpose;
            var mx = new Matrix4x4();
            for (int r = 0; r < 4; r++)
            for (int c = 0; c < 4; c++)
                mx[r, c] = m[r * 4 + c];
            bp[i] = mx;
        }

        mesh.bindposes = bp;
        mesh.RecalculateBounds();
        return _mesh = mesh;
    }

    /// <summary>
    /// The Animator on the body or one of its parents. Walked by hand (<see cref="TreeWalk"/>): the generic
    /// GetComponentInParent&lt;T&gt;(bool) of this game's interop throws a VerificationException (0.3.0-0.5.0 fell back to
    /// Eugenie's skeleton because of it).
    /// </summary>
    public static Animator? FindAnimatorAbove(Transform? t) =>
        TreeWalk.Above<Transform, Animator>(t, x => x.parent, x => x.GetComponent<Animator>());

    /// <summary>Our animator under a player or menu model (by hand, for the same reason as above).</summary>
    public static HourglassAnimator? FindAnimatorBelow(Transform root)
    {
        var type = Il2CppInterop.Runtime.Il2CppType.Of<HourglassAnimator>();
        return TreeWalk.Below<Transform, HourglassAnimator>(root, x => x.childCount, (x, i) => x.GetChild(i),
            x => x.GetComponent(type)?.TryCast<HourglassAnimator>());
    }

    /// <summary>
    /// Builds our model next to Eugenie's body renderer (same parent, same local transform) and adds the animator.
    /// Returns false (and leaves everything as it was) if the files are missing.
    /// </summary>
    public static bool Attach(SkinnedMeshRenderer donor, string what)
    {
        if (!Load()) return false;
        try
        {
            var a = _hga!;
            var parent = donor.transform.parent;
            var animator = FindAnimatorAbove(donor.transform);
            if (animator == null)
            {
                ModLog.Warn($"{what}: no Animator above the body; using Eugenie's skeleton instead.");
                return false;
            }

            ModLog.Step($"OwnRig: Attach {what}");
            var model = new GameObject(ModelName);
            model.layer = donor.gameObject.layer;
            model.transform.SetParent(parent, false);
            model.transform.localPosition = donor.transform.localPosition;
            model.transform.localRotation = donor.transform.localRotation;
            model.transform.localScale = donor.transform.localScale;

            var bones = new Il2CppReferenceArray<Transform>(a.BoneCount);
            for (int i = 0; i < a.BoneCount; i++)
            {
                var b = a.Bones[i];
                var go = new GameObject(b.Name);
                go.layer = model.layer;
                go.transform.SetParent(b.Parent < 0 ? model.transform : bones[b.Parent], false);
                go.transform.localPosition = new Vector3(b.Rest.Pos.X, b.Rest.Pos.Y, b.Rest.Pos.Z);
                go.transform.localRotation = new Quaternion(b.Rest.Rot.X, b.Rest.Rot.Y, b.Rest.Rot.Z, b.Rest.Rot.W);
                bones[i] = go.transform;
            }

            var body = new GameObject("HourglassBody");
            body.layer = model.layer;
            body.transform.SetParent(model.transform, false);
            var smr = body.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = BuildMesh();
            var mat = ModelAssets.MaterialFor(donor);
            if (mat != null) smr.sharedMaterial = mat;
            smr.bones = bones;
            smr.rootBone = model.transform; // bounds below are in the model's space
            smr.shadowCastingMode = donor.shadowCastingMode;
            smr.receiveShadows = donor.receiveShadows;
            var bounds = smr.sharedMesh.bounds;
            bounds.Expand(0.8f); // room for the run and the flip
            smr.localBounds = bounds;
            smr.updateWhenOffscreen = false;

            donor.enabled = false; // Eugenie's body stays (her Animator drives it, unseen)
            animator.gameObject.AddComponent<HourglassAnimator>();
            return true;
        }
        catch (Exception ex)
        {
            ModLog.Error($"{what}: own rig failed ({ex}); using Eugenie's skeleton instead.");
            return false;
        }
    }
}
