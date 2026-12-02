namespace SpellBrigadeHourglassMage.Game;

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// Time ghosts (0.9.0, replacing the sand on slowed enemies): every enemy inside a Last Grain bubble leaves two flat
/// gold afterimages of itself behind its movement, 0.2 s and 0.4 s old, at alpha 0.45 and 0.22.
/// SkinnedMeshRenderer.BakeMesh is stripped from this game build, so a skinned enemy's ghost is its own mesh on a
/// ghost SkinnedMeshRenderer with its own copy of the skeleton, posed from snapshots of the enemy's bones; a rigid
/// enemy's ghost is its mesh at a snapshot of its pose. Each enemy keeps a ring of 5 snapshots refreshed at 10 Hz
/// (bone positions and rotations only, nothing allocated after the first ones), and at most <see cref="MaxEnemies"/>
/// enemies (the nearest to the bubble's centre) have ghosts. Drawn with a copy of the game's MagicGlow (alpha-blended,
/// no stripped keywords) on a plain white mask.
/// </summary>
internal static class TimeGhosts
{
    public const int MaxEnemies = 16;
    private const int Slots = 5;
    private const float Every = 0.1f;
    private static readonly int[] Show = { 2, 4 };          // 0.2 s and 0.4 s behind
    private static readonly float[] Alpha = { 0.45f, 0.22f };
    private static readonly Color Gold = new(1f, 0.82f, 0.4f, 1f);
    private static readonly Color GoldGlow = new(1.2f, 0.85f, 0.3f, 1f);
    private const float MinGap = 0.12f;                     // a ghost closer than this to the enemy isn't drawn

    private sealed class Snap
    {
        public Vector3[] Pos = Array.Empty<Vector3>();
        public Quaternion[] Rot = Array.Empty<Quaternion>();
        public Vector3[] Scale = Array.Empty<Vector3>();
        public Vector3 Anchor;
        public bool Valid;
    }

    private sealed class Ghost
    {
        public GameObject Go = null!;
        public Transform[] Bones = Array.Empty<Transform>();  // skinned: the ghost's own skeleton (flat under Go)
    }

    private sealed class Ghosted
    {
        public SkinnedMeshRenderer? Skin;
        public MeshFilter? Rigid;
        public Transform?[] Src = Array.Empty<Transform?>();     // the enemy's bones (skinned) or its mesh transform (rigid)
        public Transform Anchor = null!;
        public readonly Snap[] Ring = new Snap[Slots];
        public int Head = -1;
        public float Next;
        public readonly Ghost?[] Ghosts = new Ghost?[2];
        public bool Seen;
    }

    private static readonly Dictionary<IntPtr, Ghosted> Live = new();
    private static readonly Material?[] Mats = new Material?[2];
    private static GameObject? _holder;
    private static Texture2D? _white;
    private static int _logged;

    public static int Count => Live.Count;

    /// <summary>Every frame from LastGrainSystem with the enemies inside a bubble (empty when there's none).</summary>
    public static void Update(IList<Enemy> inside, float now)
    {
        foreach (var g in Live.Values) g.Seen = false;
        int n = 0;
        foreach (var e in inside)
        {
            if (e == null || n >= MaxEnemies) continue;
            n++;
            if (!Live.TryGetValue(e.Pointer, out var g))
            {
                try
                {
                    g = Make(e);
                }
                catch (Exception ex)
                {
                    ModLog.ErrorThrottled("timeghosts-make", ex, Time.realtimeSinceStartup, 30f);
                    g = null;
                }

                if (g == null) continue;
                Live[e.Pointer] = g;
            }

            g.Seen = true;
            try
            {
                Step(g, now);
            }
            catch (Exception ex)
            {
                ModLog.ErrorThrottled("timeghosts", ex, Time.realtimeSinceStartup, 30f);
                g.Seen = false;
            }
        }

        if (Live.Count == 0) return;
        List<IntPtr>? gone = null;
        foreach (var kv in Live)
            if (!kv.Value.Seen)
                (gone ??= new List<IntPtr>()).Add(kv.Key);
        if (gone == null) return;
        foreach (var p in gone)
        {
            Release(Live[p]);
            Live.Remove(p);
        }
    }

    public static void Clear()
    {
        foreach (var g in Live.Values) Release(g);
        Live.Clear();
    }

    private static Ghosted? Make(Enemy e)
    {
        var root = e.visualsRoot != null ? e.visualsRoot : e.transform;
        SkinnedMeshRenderer? skin = null;
        int best = 0;
        foreach (var s in root.GetComponentsInChildren<SkinnedMeshRenderer>(false))
        {
            var m = s != null ? s.sharedMesh : null;
            if (m == null || !s.enabled) continue;
            if (m.vertexCount > best)
            {
                best = m.vertexCount;
                skin = s;
            }
        }

        MeshFilter? rigid = null;
        if (skin == null)
            foreach (var f in root.GetComponentsInChildren<MeshFilter>(false))
            {
                var m = f != null ? f.sharedMesh : null;
                if (m == null) continue;
                var mr = f.GetComponent<MeshRenderer>();
                if (mr == null || !mr.enabled) continue;
                if (m.vertexCount > best)
                {
                    best = m.vertexCount;
                    rigid = f;
                }
            }

        if (skin == null && rigid == null) return null;
        var g = new Ghosted { Skin = skin, Rigid = rigid, Anchor = e.transform };
        if (skin != null)
        {
            var bones = skin.bones;
            g.Src = new Transform?[bones != null ? bones.Length : 0];
            for (int i = 0; i < g.Src.Length; i++) g.Src[i] = bones![i];
        }
        else g.Src = new Transform?[] { rigid!.transform };

        int nb = g.Src.Length;
        for (int i = 0; i < Slots; i++)
            g.Ring[i] = new Snap { Pos = new Vector3[nb], Rot = new Quaternion[nb], Scale = new Vector3[nb] };
        var mesh = skin != null ? skin.sharedMesh : rigid!.sharedMesh;
        int subs = Math.Max(1, mesh.subMeshCount);
        for (int k = 0; k < 2; k++) g.Ghosts[k] = NewGhost(k, mesh, subs, skin, nb);
        if (_logged++ < 6)
            ModLog.Info($"Time ghosts: '{e.gameObject.name}' via {(skin != null ? "a posed copy of '" + skin.name + "' (" + nb + " bones)" : "the mesh of '" + rigid!.name + "'")}, {best} vertices.");
        return g;
    }

    private static void Step(Ghosted g, float now)
    {
        if (now < g.Next) return;
        g.Next = now + Every;
        g.Head = (g.Head + 1) % Slots;
        var s = g.Ring[g.Head];
        for (int i = 0; i < g.Src.Length; i++)
        {
            var t = g.Src[i];
            if (t == null) continue;
            s.Pos[i] = t.position;
            s.Rot[i] = t.rotation;
            s.Scale[i] = t.lossyScale;
        }

        s.Anchor = g.Anchor != null ? g.Anchor.position : Vector3.zero;
        s.Valid = true;
        for (int k = 0; k < 2; k++)
        {
            var gh = g.Ghosts[k];
            if (gh == null) continue;
            var old = g.Ring[(g.Head - Show[k] + Slots * 2) % Slots];
            bool on = old.Valid && (old.Anchor - s.Anchor).sqrMagnitude > MinGap * MinGap;
            if (on)
            {
                if (g.Skin != null)
                    for (int i = 0; i < gh.Bones.Length; i++)
                    {
                        gh.Bones[i].SetPositionAndRotation(old.Pos[i], old.Rot[i]);
                        gh.Bones[i].localScale = old.Scale[i];
                    }
                else
                {
                    gh.Go.transform.SetPositionAndRotation(old.Pos[0], old.Rot[0]);
                    gh.Go.transform.localScale = old.Scale[0];
                }
            }

            if (gh.Go.activeSelf != on) gh.Go.SetActive(on);
        }
    }

    private static Ghost NewGhost(int k, Mesh mesh, int subMeshes, SkinnedMeshRenderer? skin, int bones)
    {
        if (_holder == null)
        {
            _holder = new GameObject("HourglassMage_TimeGhosts");
            UObject.DontDestroyOnLoad(_holder);
        }

        if (Mats[k] == null)
        {
            _white ??= White();
            Mats[k] = GameVfx.Glow("TimeGhost" + k, _white, Gold, GoldGlow, 3005 - k);
            GameVfx.SetGlow(Mats[k], Gold, GoldGlow, Alpha[k]);
        }

        var go = new GameObject("Ghost" + k);
        go.transform.SetParent(_holder.transform, false);
        var gh = new Ghost { Go = go };
        Renderer r;
        if (skin != null)
        {
            gh.Bones = new Transform[bones];
            var arr = new Il2CppReferenceArray<Transform>(bones);
            for (int i = 0; i < bones; i++)
            {
                var b = new GameObject("b" + i).transform;
                b.SetParent(go.transform, false);
                gh.Bones[i] = b;
                arr[i] = b;
            }

            var smr = go.AddComponent<SkinnedMeshRenderer>();
            smr.sharedMesh = mesh;
            smr.bones = arr;
            int rootIdx = 0;
            var src = skin.bones;
            if (skin.rootBone != null && src != null)
                for (int i = 0; i < src.Length; i++)
                    if (src[i] != null && src[i].Pointer == skin.rootBone.Pointer)
                        rootIdx = i;
            if (bones > 0) smr.rootBone = gh.Bones[rootIdx];
            smr.updateWhenOffscreen = true;
            r = smr;
        }
        else
        {
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            r = go.AddComponent<MeshRenderer>();
        }

        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        if (Mats[k] != null)
        {
            var mats = new Il2CppReferenceArray<Material>(subMeshes);
            for (int i = 0; i < subMeshes; i++) mats[i] = Mats[k];
            r.sharedMaterials = mats;
        }

        go.SetActive(false);
        return gh;
    }

    private static void Release(Ghosted g)
    {
        foreach (var gh in g.Ghosts)
            if (gh?.Go != null)
                UObject.Destroy(gh.Go);
    }

    private static Texture2D White()
    {
        var t = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "HourglassMage_White" };
        var px = new Il2CppStructArray<Color32>(16);
        for (int i = 0; i < 16; i++) px[i] = new Color32(255, 255, 255, 255);
        t.SetPixels32(px);
        t.Apply();
        t.hideFlags = HideFlags.HideAndDontSave;
        return t;
    }
}
