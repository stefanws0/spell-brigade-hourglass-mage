namespace SpellBrigadeHourglassMage.Game;

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// Gold rim light on the enemies a Last Grain bubble slows (0.9.3, Stefan's pick; replaces the sand). The game's own
/// enemy shaders (Shader Graphs/BakedVertexAnimation_Lit and kin) already have a fresnel rim: the Dark-corruption glow
/// (_DarkCorruption, _DarkGlow, _DarkFresnelStrenght). While an enemy is slowed its renderers draw with a copy of their
/// own material in which that rim is gold (HDR x1.5, strength 0.6, pulsing 0.65-1.0 at 0.8 Hz) and the corruption's
/// dark albedo and emission are the enemy's normal ones, so only the rim (and a faint gold sheen) shows. A copy of the
/// material, not a second renderer: the game's vertex-animation, slow-down and hit-flash property blocks stay on the
/// same renderer, so the rim follows every animation (skinned or baked) and the hit flash still shows; while the
/// renderer's block has a hit flash on, the rim steps back. Always gold, whatever the element. Fades in over 0.15 s,
/// out over 0.2 s, then the enemy's own materials go back. At most <see cref="MaxEnemies"/> enemies at once; enemies
/// already corrupted (Dark) or whose shader has no such rim are left alone (logged once per shader).
/// </summary>
internal static class GoldRim
{
    public const int MaxEnemies = 24;
    private static readonly HashSet<string> NoEmission = new();
    private const float FadeIn = 0.15f, FadeOut = 0.2f;
    // 0.9.5 (AAA: match vanilla; 0.9.4 at factor 0.6 was only a faint sheen): the corruption rim exactly as the game runs
    // it on a corrupted enemy, only gold. The fresnel width and glow range stay the material's own (the game's corruption
    // only drives the factor through the property block); the factor is the one read from the first corrupted enemy
    // seen (logged), 1 until then. Gold HDR (2.0, 1.4, 0.4), its intensity pulsing 0.75 -> 1.0 at 0.8 Hz.
    // 0.9.23 (Stefan: "almost blinding"): LDR gold (no bloom blow-out) and the factor capped at 0.7: a rim, not a glow
    private static readonly Color Gold = new(1.1f, 0.8f, 0.25f, 1f);
    private const float MaxFactor = 0.7f;
    private static float _vanillaFactor = 1f;
    private static bool _readVanilla;

    private sealed class Slot
    {
        public Renderer R = null!;
        public Il2CppReferenceArray<Material> Original = null!;
        public Material?[] Rim = Array.Empty<Material?>();
    }

    private sealed class Lit
    {
        public GameObject Go = null!;
        public readonly List<Slot> Slots = new();
        public float Fade;
        public bool Inside;
    }

    private static readonly Dictionary<IntPtr, Lit> Live = new();

    /// <summary>Enemies handed back because the game corrupted them (Dark): never lit again while corrupted.</summary>
    private static readonly HashSet<IntPtr> Corrupted = new();

    /// <summary>Self-test: what happened to corrupted enemies (skipped at the start, handed back while lit).</summary>
    public static int SkippedCorrupted, HandedBack;
    private static readonly HashSet<string> Skipped = new();
    private static MaterialPropertyBlock? _mpb;
    private static int _logged;

    public static int Count => Live.Count;

    /// <summary>0.9.23 self-test: a rimmed enemy (its name containing <paramref name="prefer"/> first) and its name.</summary>
    public static (Vector3 Pos, string Name)? Sample(string prefer)
    {
        (Vector3, string)? any = null;
        foreach (var l in Live.Values)
        {
            if (l.Go == null || !l.Go.activeInHierarchy || l.Fade < 0.5f) continue;
            var hit = (l.Go.transform.position + Vector3.up * 0.5f, l.Go.name);
            if (l.Go.name.Contains(prefer)) return hit;
            any ??= hit;
        }

        return any;
    }

    /// <summary>Every frame from LastGrainSystem with the enemies inside a bubble (empty when there's none).</summary>
    public static void Update(IList<Enemy> inside, float now, float dt)
    {
        foreach (var l in Live.Values) l.Inside = false;
        int n = 0;
        foreach (var e in inside)
        {
            if (e == null) continue;
            if (!Live.TryGetValue(e.Pointer, out var l))
            {
                if (n + Live.Count >= MaxEnemies) continue;
                // 0.9.4 (AAA): corruption wins. Corrupted (by the game, through the renderer's property block) at the
                // start of the slow: left alone; handed back earlier and still corrupted: left alone
                if (IsCorrupted(e))
                {
                    if (Corrupted.Add(e.Pointer))
                    {
                        SkippedCorrupted++;
                        ModLog.Info($"Gold rim: '{e.gameObject.name}' is corrupted; the game's corruption look stays.");
                    }

                    continue;
                }

                Corrupted.Remove(e.Pointer);
                l = Make(e);
                if (l == null) continue;
                Live[e.Pointer] = l;
            }

            n++;
            l.Inside = true;
        }

        if (Live.Count == 0) return;
        float pulse = 0.875f + 0.125f * Mathf.Sin(now * 0.8f * 2f * Mathf.PI); // 0.75 .. 1.0 at 0.8 Hz
        List<IntPtr>? done = null;
        foreach (var kv in Live)
        {
            var l = kv.Value;
            bool alive = l.Go != null && l.Go.activeInHierarchy;
            l.Fade = alive && l.Inside ? Mathf.Min(1f, l.Fade + dt / FadeIn) : Mathf.Max(0f, l.Fade - dt / FadeOut);
            if (!alive || l.Fade <= 0f && !l.Inside)
            {
                Restore(l); // gone (pooled or dead) or faded out: its own materials back at once
                (done ??= new List<IntPtr>()).Add(kv.Key);
                continue;
            }

            if (AnyCorrupted(l))
            {
                // corrupted while lit: our copies go at once and the game's look (its purple rim) takes over
                Restore(l);
                Corrupted.Add(kv.Key);
                HandedBack++;
                ModLog.Info($"Gold rim: '{(l.Go != null ? l.Go.name : "?")}' was corrupted while slowed; handed back to the game's corruption look.");
                (done ??= new List<IntPtr>()).Add(kv.Key);
                continue;
            }

            try
            {
                Apply(l, pulse);
            }
            catch (Exception ex)
            {
                ModLog.ErrorThrottled("goldrim", ex, Time.realtimeSinceStartup, 30f);
            }
        }

        if (done != null)
            foreach (var k in done)
                Live.Remove(k);
    }

    public static void Clear()
    {
        foreach (var l in Live.Values) Restore(l);
        Live.Clear();
        Corrupted.Clear();
    }

    /// <summary>The game's corruption factor on any of the enemy's renderers (it lives in their property blocks).</summary>
    private static bool IsCorrupted(Enemy e)
    {
        var root = e.visualsRoot != null ? e.visualsRoot : e.transform;
        foreach (var r in root.GetComponentsInChildren<Renderer>(false))
            if (r != null && BlockCorrupted(r))
                return true;
        return false;
    }

    private static bool AnyCorrupted(Lit l)
    {
        foreach (var s in l.Slots)
            if (s.R != null && BlockCorrupted(s.R))
                return true;
        return false;
    }

    private static bool BlockCorrupted(Renderer r)
    {
        _mpb ??= new MaterialPropertyBlock();
        r.GetPropertyBlock(_mpb);
        bool on = _mpb.HasFloat(Props.Id("_DarkCorruption")) && _mpb.GetFloat(Props.Id("_DarkCorruption")) > 0.01f;
        if (on) ReadVanilla(r);
        return on;
    }

    /// <summary>Once: what the game itself sets on a corrupted enemy (the property block, over the material), logged.</summary>
    private static void ReadVanilla(Renderer r)
    {
        if (_readVanilla) return;
        _readVanilla = true;
        try
        {
            float f = _mpb!.GetFloat(Props.Id("_DarkCorruption"));
            var m = r.sharedMaterial;
            string P(string n) => _mpb.HasFloat(n) ? FormattableString.Invariant($"{_mpb.GetFloat(n):0.###} (block)")
                : m != null && m.HasProperty(n) ? FormattableString.Invariant($"{m.GetFloat(n):0.###} (material)") : "none";
            // (the block's colours can't be read in this build: MaterialPropertyBlock.GetVector is stripped)
            string glow = m != null && m.HasProperty(Props.Id("_DarkGlow")) ? m.GetColor(Props.Id("_DarkGlow")).ToString() + " (material)" : "none";
            string step = m != null && m.HasProperty(Props.Id("_DarkSmoothstep")) ? m.GetVector(Props.Id("_DarkSmoothstep")) + " (material)" : "none";
            // the factor the game runs a corrupted enemy at (capped at 1.5)
            if (f > _vanillaFactor) _vanillaFactor = Mathf.Min(1.5f, f);
            ModLog.Info($"Gold rim: the game's corruption on '{r.gameObject.name}': _DarkCorruption {f:0.###} (block), _DarkGlow {glow}, " +
                        $"_DarkFresnelStrenght {P("_DarkFresnelStrenght")}, _DarkSmoothstep {step}, _FresnelStrength {P("_FresnelStrength")}; " +
                        $"the gold rim runs at factor {_vanillaFactor:0.###}.");
        }
        catch (Exception ex)
        {
            ModLog.Info($"Gold rim: couldn't read the game's corruption values ({ex.Message}).");
        }
    }

    private static Lit? Make(Enemy e)
    {
        var root = e.visualsRoot != null ? e.visualsRoot : e.transform;
        var l = new Lit { Go = e.gameObject };
        foreach (var r in root.GetComponentsInChildren<Renderer>(false))
        {
            if (r == null || !r.enabled) continue;
            if (r.TryCast<SkinnedMeshRenderer>() == null && r.TryCast<MeshRenderer>() == null) continue;
            var mats = r.sharedMaterials;
            if (mats == null || mats.Length == 0) continue;
            var rim = new Material?[mats.Length];
            bool any = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null) continue;
                if (!m.HasProperty(Props.Id("_DarkCorruption")) || !m.HasProperty(Props.Id("_DarkGlow")))
                {
                    if (m.shader != null && Skipped.Add(m.shader.name)) ModLog.Info($"Gold rim: shader '{m.shader.name}' (on '{e.gameObject.name}') has no rim; left as it is.");
                    continue;
                }

                if (m.GetFloat(Props.Id("_DarkCorruption")) > 0.01f) continue; // already corrupted: the game's own look wins
                var c = new Material(m) { name = m.name + "_HourglassGoldRim" };
                c.hideFlags = HideFlags.HideAndDontSave;
                // the corruption's dark albedo and emission are the enemy's normal ones: only the rim changes
                // 0.9.23 (Stefan: a TeethyWorm "almost blinding"): an enemy without an emission map got an unset
                // _DarkEmmision, which the shader samples as white, so its whole body lit up gold. A missing map is now
                // black (no emission), a missing base map the material's own dark colour stays
                if (c.HasProperty(Props.Id("_BaseMap")) && c.HasProperty(Props.Id("_DarkColor")))
                {
                    var baseMap = c.GetTexture(Props.Id("_BaseMap"));
                    if (baseMap != null) c.SetTexture(Props.Id("_DarkColor"), baseMap);
                }

                if (c.HasProperty(Props.Id("_DarkEmmision")))
                {
                    var em = c.HasProperty(Props.Id("_EmissionMap")) ? c.GetTexture(Props.Id("_EmissionMap")) : null;
                    c.SetTexture(Props.Id("_DarkEmmision"), em != null ? em : Texture2D.blackTexture);
                    if (em == null && NoEmission.Add(e.gameObject.name)) ModLog.Info($"Gold rim: '{e.gameObject.name}' has no emission map; its rim adds no emission.");
                }
                c.SetFloat(Props.Id("_DarkCorruption"), 0f);
                rim[i] = c;
                any = true;
            }

            if (!any) continue;
            l.Slots.Add(new Slot { R = r, Original = mats, Rim = rim });
        }

        if (l.Slots.Count == 0) return null;
        foreach (var s in l.Slots)
        {
            var arr = new Il2CppReferenceArray<Material>(s.Original.Length);
            for (int i = 0; i < arr.Length; i++) arr[i] = s.Rim[i] ?? s.Original[i];
            s.R.sharedMaterials = arr;
        }

        if (_logged++ < 6) ModLog.Info($"Gold rim on '{e.gameObject.name}': {l.Slots.Count} renderer(s), shader '{l.Slots[0].Original[0]?.shader?.name}'.");
        return l;
    }

    private static void Apply(Lit l, float pulse)
    {
        _mpb ??= new MaterialPropertyBlock();
        float k = l.Fade * Mathf.Min(_vanillaFactor, MaxFactor);
        foreach (var s in l.Slots)
        {
            if (s.R == null) continue;
            // the game's hit flash wins: while the renderer's block has it on, the rim steps back
            s.R.GetPropertyBlock(_mpb);
            bool flashing = _mpb.HasFloat(Props.Id("_HitFlash")) && _mpb.GetFloat(Props.Id("_HitFlash")) > 0.01f;
            float kk = flashing ? 0f : k;
            foreach (var m in s.Rim)
            {
                if (m == null) continue;
                m.SetFloat(Props.Id("_DarkCorruption"), kk);
                m.SetColor(Props.Id("_DarkGlow"), Gold * pulse);
            }
        }
    }

    /// <summary>
    /// Gives the renderers back: only the slots that still hold OUR copy get the enemy's own material back; anything
    /// another system put there since stays (the game's corruption lives in the property blocks, which we never touch).
    /// </summary>
    private static void Restore(Lit l)
    {
        foreach (var s in l.Slots)
        {
            if (s.R != null)
            {
                var now = s.R.sharedMaterials;
                if (now != null)
                {
                    var arr = new Il2CppReferenceArray<Material>(now.Length);
                    for (int i = 0; i < now.Length; i++)
                    {
                        var ours = i < s.Rim.Length ? s.Rim[i] : null;
                        arr[i] = ours != null && now[i] != null && now[i].Pointer == ours.Pointer && i < s.Original.Length ? s.Original[i] : now[i];
                    }

                    s.R.sharedMaterials = arr;
                }
            }

            foreach (var m in s.Rim)
                if (m != null)
                    UObject.Destroy(m);
        }

        l.Slots.Clear();
    }
}
