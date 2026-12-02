namespace SpellBrigadeHourglassMage.Game;

using System;
using System.Collections.Generic;
using System.IO;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Core;
using UnityEngine;

/// <summary>One skin's own-rig files, read once: skeleton + clips (HGA), skinned mesh (HGM), optional clock hands.</summary>
internal sealed class SkinModel
{
    public SkinInfo Info = null!;
    public HgaFile Hga = null!;
    public HgmMesh Hgm = null!;
    public Mesh? Mesh;
    public HgmMesh? Hands;
    public ClockHandsLayout? Layout;
    public Mesh? HourMesh, MinuteMesh;
    public FlameLayout? Flame;
    public HgmMesh? Bird;
    public BirdLayout? BirdAt;
    public Mesh? BirdMesh;
}

/// <summary>
/// Horatio's own skeleton (rig v6): builds the bone hierarchy from a skin's .hga next to the game's model, skins the
/// skin's .hgm to it and hides Eugenie's body. Her Animator keeps running (hidden) as the source of the movement
/// parameters and the footstep events; <see cref="HourglassAnimator"/> plays our clips on our bones. Every skin has
/// the same bone names and clips (the Pocket Watch's are Horatio's, fitted to its proportions).
/// </summary>
internal static class OwnRig
{
    public const string ModelName = "HourglassModel";
    public const string BodyName = "HourglassBody";
    public const string HandsName = "ClockHands";
    public const string HourHandName = "HandHour";
    public const string MinuteHandName = "HandMinute";
    public const string PartsName = "HeadParts";
    public const string FlameName = "Flame";
    public const string FlameOuterName = "FlameOuter";
    public const string FlameInnerName = "FlameInner";
    public const string EmbersName = "Embers";
    public const string FlameGlowName = "FlameGlow";
    public const string FlameLightName = "FlameLight";
    public const string BirdName = "CuckooBird";

    private static readonly Dictionary<int, SkinModel?> Models = new();

    /// <summary>Sandglass (skin 0) animation, for code that doesn't know the skin.</summary>
    public static HgaFile? Anim => Load(Skins.Sandglass)?.Hga;

    public static SkinModel? Load(SkinInfo skin)
    {
        if (Models.TryGetValue(skin.SkinId, out var cached)) return cached;
        SkinModel? m = null;
        try
        {
            m = new SkinModel
            {
                Info = skin,
                Hga = HgaFile.Read(File.ReadAllBytes(Path.Combine(TextureFiles.Folder, skin.AnimFile))),
                Hgm = HgmMesh.Read(File.ReadAllBytes(Path.Combine(TextureFiles.Folder, skin.MeshFile))),
            };
            ModLog.Info($"Own rig {skin.Key}: {m.Hga.BoneCount} bones, clips {string.Join(", ", m.Hga.Clips.Keys)}; mesh {m.Hgm.VertexCount} vertices.");
            if (skin.HandsMesh != null && skin.HandsLayout != null)
            {
                try
                {
                    m.Hands = HgmMesh.Read(File.ReadAllBytes(Path.Combine(TextureFiles.Folder, skin.HandsMesh)));
                    m.Layout = ClockHandsLayout.Parse(File.ReadAllText(Path.Combine(TextureFiles.Folder, skin.HandsLayout)));
                    if (m.Layout == null) throw new InvalidDataException(skin.HandsLayout + " is not valid");
                }
                catch (Exception ex)
                {
                    m.Hands = null;
                    m.Layout = null;
                    ModLog.Warn($"{skin.Key}: clock hands not loaded ({ex.Message}); the face stays blank.");
                }
            }
            if (skin.FlameLayout != null)
            {
                try
                {
                    m.Flame = FlameLayout.Parse(File.ReadAllText(Path.Combine(TextureFiles.Folder, skin.FlameLayout)));
                }
                catch (Exception ex)
                {
                    ModLog.Warn($"{skin.Key}: flame layout not loaded ({ex.Message}); no flame.");
                }
            }

            if (skin.BirdMesh != null && skin.BirdLayout != null)
            {
                try
                {
                    m.Bird = HgmMesh.Read(File.ReadAllBytes(Path.Combine(TextureFiles.Folder, skin.BirdMesh)));
                    m.BirdAt = BirdLayout.Parse(File.ReadAllText(Path.Combine(TextureFiles.Folder, skin.BirdLayout)));
                    if (m.BirdAt == null) m.Bird = null;
                }
                catch (Exception ex)
                {
                    m.Bird = null;
                    ModLog.Warn($"{skin.Key}: bird not loaded ({ex.Message}).");
                }
            }
        }
        catch (Exception ex)
        {
            m = null;
            ModLog.Error($"Own rig files of {skin.Key} ({skin.AnimFile}, {skin.MeshFile}) could not be read: {ex.Message}.");
        }

        Models[skin.SkinId] = m;
        return m;
    }

    private static Mesh BuildMesh(SkinModel sm)
    {
        if (sm.Mesh != null) return sm.Mesh;
        var h = sm.Hgm;
        var a = sm.Hga;
        ModLog.Step($"OwnRig: BuildMesh {sm.Info.Key}");
        var names = new string[a.BoneCount];
        for (int i = 0; i < names.Length; i++) names[i] = a.Bones[i].Name;
        var mesh = ModelAssets.MeshFrom(h, h.RemapBones(names), "HourglassMage_" + sm.Info.Key);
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
        return sm.Mesh = mesh;
    }

    /// <summary>The skin a built model belongs to, from its body's name ("HourglassBody" or "HourglassBody.&lt;Key&gt;").</summary>
    public static SkinInfo SkinOf(Transform model)
    {
        for (int i = 0; i < model.childCount; i++)
        {
            var n = model.GetChild(i).name;
            if (!n.StartsWith(BodyName + ".", StringComparison.Ordinal)) continue;
            var key = n.Substring(BodyName.Length + 1);
            foreach (var s in Skins.All)
                if (s.Key == key)
                    return s;
        }

        return Skins.Sandglass;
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
    /// Builds a skin's model next to Eugenie's body renderer (same parent, same local transform) and adds the animator.
    /// Returns false (and leaves everything as it was) if the files are missing.
    /// </summary>
    public static bool Attach(SkinnedMeshRenderer donor, string what, SkinInfo skin)
    {
        var sm = Load(skin);
        if (sm == null) return false;
        try
        {
            var a = sm.Hga;
            var parent = donor.transform.parent;
            var animator = FindAnimatorAbove(donor.transform);
            if (animator == null)
            {
                ModLog.Warn($"{what}: no Animator above the body; using Eugenie's skeleton instead.");
                return false;
            }

            ModLog.Step($"OwnRig: Attach {what} ({skin.Key})");
            var model = new GameObject(ModelName);
            model.layer = donor.gameObject.layer;
            model.transform.SetParent(parent, false);
            model.transform.localPosition = donor.transform.localPosition;
            model.transform.localRotation = donor.transform.localRotation;
            model.transform.localScale = donor.transform.localScale * skin.ModelScale;   // 0.8.18: the Pocket Watch 0.9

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

            var body = new GameObject(skin == Skins.Sandglass ? BodyName : BodyName + "." + skin.Key);
            body.layer = model.layer;
            body.transform.SetParent(model.transform, false);
            var smr = body.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = BuildMesh(sm);
            var mat = ModelAssets.MaterialFor(donor, skin.TextureFile);
            if (mat != null) smr.sharedMaterial = mat;
            smr.bones = bones;
            smr.rootBone = model.transform; // bounds below are in the model's space
            smr.shadowCastingMode = donor.shadowCastingMode;
            smr.receiveShadows = donor.receiveShadows;
            var bounds = smr.sharedMesh.bounds;
            bounds.Expand(0.8f); // room for the run and the flip
            smr.localBounds = bounds;
            smr.updateWhenOffscreen = false;

            if (sm.Hands != null && sm.Layout != null) AttachHands(sm, bones, donor, model.layer);
            if (sm.Flame != null) AttachFlame(sm, bones, model.layer);
            if (sm.Bird != null && sm.BirdAt != null) AttachBird(sm, bones, donor, model.layer);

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

    /// <summary>
    /// The clock hands: a "ClockHands" child of the Head bone placed so that mesh coordinates land where the skinned
    /// face has them, and under it one child per hand at the pivot, which <see cref="HourglassAnimator"/> turns.
    /// </summary>
    private static void AttachHands(SkinModel sm, Il2CppReferenceArray<Transform> bones, SkinnedMeshRenderer donor, int layer)
    {
        int head = sm.Hga.IndexOf("Head");
        if (head < 0) return;
        var mat = ModelAssets.MaterialFor(donor, sm.Info.HandsTexture!);
        var l = sm.Layout!;
        var pivot = new Vector3(l.Pivot[0], l.Pivot[1], l.Pivot[2]);
        sm.HourMesh ??= HandMesh(sm.Hands!, HourHandName, pivot);
        sm.MinuteMesh ??= HandMesh(sm.Hands!, MinuteHandName, pivot);

        var m2b = sm.Hga.ModelToBone(head);
        var root = new GameObject(HandsName);
        root.layer = layer;
        root.transform.SetParent(bones[head], false);
        root.transform.localPosition = new Vector3(m2b.Pos.X, m2b.Pos.Y, m2b.Pos.Z);
        root.transform.localRotation = new Quaternion(m2b.Rot.X, m2b.Rot.Y, m2b.Rot.Z, m2b.Rot.W);
        foreach (var (name, mesh) in new[] { (HourHandName, sm.HourMesh), (MinuteHandName, sm.MinuteMesh) })
        {
            if (mesh == null) continue;
            var go = new GameObject(name);
            go.layer = layer;
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = pivot;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mat != null) mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = donor.receiveShadows;
        }
    }

    /// <summary>A child of the Head bone in which mesh (model-space) coordinates land where the skinned head has them.</summary>
    private static Transform HeadSpace(SkinModel sm, Il2CppReferenceArray<Transform> bones, string name, int layer)
    {
        int head = sm.Hga.IndexOf("Head");
        var m2b = sm.Hga.ModelToBone(head);
        var root = new GameObject(name);
        root.layer = layer;
        root.transform.SetParent(bones[head], false);
        root.transform.localPosition = new Vector3(m2b.Pos.X, m2b.Pos.Y, m2b.Pos.Z);
        root.transform.localRotation = new Quaternion(m2b.Rot.X, m2b.Rot.Y, m2b.Rot.Z, m2b.Rot.W);
        return root.transform;
    }

    /// <summary>
    /// The Candle Clock's flame on the wick: three crossed outer cards and three smaller inner ones (their materials are
    /// made per player by HourglassAnimator: soft LDR cards since 0.8.12, frames of FlameSheet.png since 0.8.18), a few
    /// rising embers, and (0.8.18) a soft halo and a small warm light.
    /// </summary>
    private static void AttachFlame(SkinModel sm, Il2CppReferenceArray<Transform> bones, int layer)
    {
        if (sm.Hga.IndexOf("Head") < 0) return;
        var l = sm.Flame!;
        var parts = HeadSpace(sm, bones, PartsName, layer);
        var flame = new GameObject(FlameName);
        flame.layer = layer;
        flame.transform.SetParent(parts, false);
        flame.transform.localPosition = new Vector3(l.Pivot[0], l.Pivot[1], l.Pivot[2]);
        foreach (var (name, w, h) in new[] { (FlameOuterName, 0.6f, 1f), (FlameInnerName, 0.34f, 0.62f) })
            for (int i = 0; i < 3; i++)
            {
                var card = new GameObject(name);
                card.layer = layer;
                card.transform.SetParent(flame.transform, false);
                card.transform.localRotation = Quaternion.Euler(0f, 60f * i, 0f);
                card.transform.localScale = new Vector3(l.Height * w, l.Height * h, 1f);
                card.AddComponent<MeshFilter>().sharedMesh = FlameFrameMesh(0);
                var mr = card.AddComponent<MeshRenderer>();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }

        var embers = Fx.Sand(flame.transform, EmbersName, 0.015f, 4f, -0.12f, 0.022f, new Color(1f, 0.55f, 0.15f, 0.9f),
            ParticleSystemShapeType.Sphere, 1.1f, 0.06f);
        embers.gameObject.layer = layer;
        // 0.8.12: scale with the model (the lobby shows the characters bigger than gameplay does)
        var em = embers.main;
        em.scalingMode = ParticleSystemScalingMode.Hierarchy;
        embers.transform.localPosition = new Vector3(0f, l.Height * 0.5f, 0f);

        // 0.8.18: a soft warm halo round the flame: one camera-facing particle that lives for good (its material, made
        // per player by HourglassAnimator, is the LDR glow card material with FlameGlow.png), sized with the model
        var glow = new GameObject(FlameGlowName);
        glow.layer = layer;
        glow.transform.SetParent(flame.transform, false);
        glow.transform.localPosition = new Vector3(0f, l.Height * GlowCentre, 0f);
        var ps = glow.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var gm = ps.main;
        gm.loop = true;
        gm.playOnAwake = false;
        gm.duration = 1f;
        gm.startLifetime = new ParticleSystem.MinMaxCurve(100000f);
        gm.startSpeed = new ParticleSystem.MinMaxCurve(0f);
        gm.startSize = new ParticleSystem.MinMaxCurve(l.Height * GlowSize);
        gm.startColor = new ParticleSystem.MinMaxGradient(Color.white);
        gm.maxParticles = 1;
        gm.simulationSpace = ParticleSystemSimulationSpace.Local;
        gm.scalingMode = ParticleSystemScalingMode.Hierarchy;
        var ge = ps.emission;
        ge.enabled = true;
        ge.rateOverTime = 10f;
        var gs = ps.shape;
        gs.enabled = false;

        // 0.8.18: and a small warm light on the wax top and the shoulders (range set per frame from the model's size)
        var lgo = new GameObject(FlameLightName);
        lgo.layer = layer;
        lgo.transform.SetParent(flame.transform, false);
        lgo.transform.localPosition = new Vector3(0f, l.Height * 0.35f, 0f);
        var light = lgo.AddComponent<Light>();
        light.type = LightType.Point;
        light.shadows = LightShadows.None;
        light.color = new Color(1f, 0.62f, 0.3f, 1f);
        light.intensity = 0f;   // HourglassAnimator lights it
        light.range = 0.01f;
    }

    /// <summary>0.8.18: the halo's centre (share of the flame's height above the wick) and its size (in flame heights):
    /// it reaches down to the wick, not over the face.</summary>
    public const float GlowCentre = 0.45f, GlowSize = 0.9f;

    private static readonly Mesh?[] FrameMeshes = new Mesh?[FlameMotion.Columns * FlameMotion.Rows];

    /// <summary>
    /// The flame card for one frame of FlameSheet.png: a double-sided quad, 1 wide and 1 high, standing on its bottom
    /// edge's centre, whose UVs cover only that frame. 0.8.18: the frame is picked by swapping these meshes, not by the
    /// material's tiling and offset, which URP's Particles/Unlit shader ignores (in game every card drew the whole
    /// 4x2 sheet). Shared by every player.
    /// </summary>
    public static Mesh FlameFrameMesh(int frame)
    {
        if (FrameMeshes[frame] is { } cached && cached != null) return cached;
        var (u0, v0) = FlameMotion.FrameOffset(frame);
        float u1 = u0 + 1f / FlameMotion.Columns, v1 = v0 + 1f / FlameMotion.Rows;
        var mesh = new Mesh { name = "HourglassMage_FlameCard" + frame };
        mesh.hideFlags = HideFlags.HideAndDontSave;
        var v = new Il2CppStructArray<Vector3>(4);
        v[0] = new Vector3(-0.5f, 0f, 0f);
        v[1] = new Vector3(0.5f, 0f, 0f);
        v[2] = new Vector3(0.5f, 1f, 0f);
        v[3] = new Vector3(-0.5f, 1f, 0f);
        var uv = new Il2CppStructArray<Vector2>(4);
        uv[0] = new Vector2(u0, v0);
        uv[1] = new Vector2(u1, v0);
        uv[2] = new Vector2(u1, v1);
        uv[3] = new Vector2(u0, v1);
        mesh.vertices = v;
        mesh.uv = uv;
        mesh.triangles = (Il2CppStructArray<int>)new[] { 0, 2, 1, 0, 3, 2, 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        FrameMeshes[frame] = mesh;
        return mesh;
    }

    /// <summary>The Cuckoo's bird, parked inside the house behind the door (hidden until it pops out).</summary>
    private static void AttachBird(SkinModel sm, Il2CppReferenceArray<Transform> bones, SkinnedMeshRenderer donor, int layer)
    {
        if (sm.Hga.IndexOf("Head") < 0) return;
        sm.BirdMesh ??= HandMesh(sm.Bird!, "Bird", Vector3.zero);
        if (sm.BirdMesh == null) return;
        var at = sm.BirdAt!;
        var parts = HeadSpace(sm, bones, PartsName, layer);
        var bird = new GameObject(BirdName);
        bird.layer = layer;
        bird.transform.SetParent(parts, false);
        bird.transform.localPosition = new Vector3(at.Hidden[0], at.Hidden[1], at.Hidden[2]);
        bird.AddComponent<MeshFilter>().sharedMesh = sm.BirdMesh;
        var mr = bird.AddComponent<MeshRenderer>();
        var mat = ModelAssets.MaterialFor(donor, sm.Info.BirdTexture!);
        if (mat != null) mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.enabled = false;
    }

    /// <summary>One group's triangles (hands, bird) as a plain mesh, around the pivot.</summary>
    private static Mesh? HandMesh(HgmMesh h, string group, Vector3 pivot)
    {
        int g = Array.IndexOf(h.BoneNames, group);
        if (g < 0) return null;
        var map = new Dictionary<int, int>();
        var tris = new List<int>();
        for (int t = 0; t < h.Triangles.Length; t += 3)
        {
            if (h.BoneIndices[h.Triangles[t] * 4] != g) continue;
            for (int k = 0; k < 3; k++)
            {
                int v = h.Triangles[t + k];
                if (!map.TryGetValue(v, out int n)) map[v] = n = map.Count;
                tris.Add(n);
            }
        }

        var verts = new Il2CppStructArray<Vector3>(map.Count);
        var normals = new Il2CppStructArray<Vector3>(map.Count);
        var uvs = new Il2CppStructArray<Vector2>(map.Count);
        foreach (var kv in map)
        {
            var p = h.Positions[kv.Key];
            var q = h.Normals[kv.Key];
            verts[kv.Value] = new Vector3(p.X - pivot.x, p.Y - pivot.y, p.Z - pivot.z);
            normals[kv.Value] = new Vector3(q.X, q.Y, q.Z);
            uvs[kv.Value] = new Vector2(h.Uvs[kv.Key * 2], h.Uvs[kv.Key * 2 + 1]);
        }

        var mesh = new Mesh { name = "HourglassMage_" + group };
        mesh.hideFlags = HideFlags.HideAndDontSave;
        mesh.vertices = verts;
        mesh.normals = normals;
        mesh.uv = uvs;
        mesh.triangles = (Il2CppStructArray<int>)tris.ToArray();
        var mode = ModConfig.VertexColors.Value;
        if (mode != VertexColorMode.None)
        {
            var c = mode == VertexColorMode.White ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 255);
            var colors = new Il2CppStructArray<Color32>(map.Count);
            for (int i = 0; i < map.Count; i++) colors[i] = c;
            mesh.colors32 = colors;
        }

        mesh.RecalculateBounds();
        return mesh;
    }
}
