namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Core;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// The burst at 12: a gold ring that races out over the ground to the splash radius and fades (the game's MagicGlow
/// shader on its own soft circle edge when it's in memory, like the Last Grain dial), a bright flash disc at the
/// centre, and a puff of gold sand thrown up and falling back. Pooled; placeholder quality for step 1.
/// </summary>
internal static class BurstFx
{
    private const float Life = WoundMath.RingTime; // one ring, 0.3 -> 1.4 m in 0.35 s

    // 0.8.6 (AAA notes): the flash is white-hot for 0.1 s, then fades over 0.35 s
    private const float FlashHot = 0.1f, FlashFade = 0.35f, End = FlashHot + FlashFade;

    // the ring's glow x3 (brightness scaled as a whole, never per channel, so Dark doesn't clip to magenta)
    private const float RingBoost = 3f;

    private sealed class Burst
    {
        public GameObject Root = null!;
        public Transform Ring = null!, Ring2 = null!, Flash = null!;
        public Material? RingMat, FlashMat;
        public ParticleSystem Sand = null!;
        public Vector3 Pos;
        public float Radius, Start;
        public bool Strong;
        public bool RingIsQuad;
        public Color RingTint, RingGlow, FlashTint, FlashGlow;
        public bool Busy;
    }

    private static readonly List<Burst> Pool = new();
    private static GameObject? _holder;

    public static void Play(Vector3 pos, float radius, bool strong, ElementColors? look = null, bool sparks = true)
    {
        if (SpellConfig.Intensity.Value <= 0f) return;
        try
        {
            Burst? b = null;
            foreach (var x in Pool)
                if (!x.Busy && x.Root != null)
                {
                    b = x;
                    break;
                }

            b ??= New();
            if (b == null) return;
            b.Busy = true;
            b.Pos = pos;
            b.Radius = Mathf.Max(0.8f, radius);
            b.Start = Time.time;
            b.Strong = strong;
            look ??= ElementLook.Gold;
            if (look.IsGold)
                (b.RingTint, b.RingGlow, b.FlashTint, b.FlashGlow) = (RingTint, RingGlow * RingBoost, FlashTint, FlashGlow);
            else
            {
                var n = look.Base;
                b.RingTint = ElementColorsGame.ToColor(n);
                b.RingGlow = ElementColorsGame.ToColor(look.Core1.Normalized(3.5f * RingBoost));
                b.FlashTint = ElementColorsGame.ToColor(n.Lerp(new Rgb(1f, 1f, 1f), 0.4f));
                b.FlashGlow = ElementColorsGame.ToColor(look.Core1.Normalized(3f));
            }

            var spark = look.IsGold ? new Color(1.5f, 1.15f, 0.4f, 1f) : ElementColorsGame.ToColor(look.Spark.Normalized(1.5f));
            b.Root.transform.position = pos + Vector3.up * 0.12f;
            b.Root.SetActive(true);
            var main = b.Sand.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(strong ? 3.2f : 1.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(spark);
            b.Sand.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            if (!b.Sand.isPlaying) b.Sand.Play();
            if (sparks) b.Sand.Emit(14);
            Update(b, Time.time);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-burstfx", ex, Time.unscaledTime, 30f);
        }
    }

    public static void Tick(float now)
    {
        foreach (var b in Pool)
            if (b.Busy && b.Root != null)
                Update(b, now);
    }

    private static void Update(Burst b, float now)
    {
        float age = now - b.Start;
        float t = age / Life;
        if (age >= End)
        {
            if (b.Sand.particleCount == 0 || t > 3f)
            {
                b.Busy = false;
                b.Root.SetActive(false);
            }

            b.Ring.localScale = Vector3.zero;
            b.Ring2.localScale = Vector3.zero;
            b.Flash.localScale = Vector3.zero;
            return;
        }

        float k = SpellConfig.Intensity.Value * (b.Strong ? 1f : 0.5f);
        var (rr, ra) = t < 1f ? WoundMath.Ring(age) : (0f, 0f);
        float d = b.RingIsQuad ? rr * 2f : rr; // metres: the quad is 1 m across, the ring mesh has radius 1
        b.Ring.localScale = new Vector3(d, d, 1f);
        // 1.5x thicker: a second copy of the soft ring just inside the first
        float d2 = d * 0.93f;
        b.Ring2.localScale = new Vector3(d2, d2, 1f);
        float ringA = ra * k;
        // white-hot for the first 0.1 s, then the element colour fading over 0.35 s
        float hot = age < FlashHot ? 1f : 0f;
        float flashT = Mathf.Clamp01((age - FlashHot) / FlashFade);
        float fd = b.Radius * (0.6f + 0.6f * Mathf.Clamp01(age / End));
        b.Flash.localScale = new Vector3(fd, fd, 1f);
        float flashA = (1f - flashT) * k;
        var flashTint = Color.Lerp(b.FlashTint, Color.white, hot);
        var flashGlow = hot > 0f ? WhiteHot(b.FlashGlow) : b.FlashGlow;
        if (GameVfx.Available)
        {
            GameVfx.SetGlow(b.RingMat, b.RingTint, b.RingGlow, ringA);
            GameVfx.SetGlow(b.FlashMat, flashTint, flashGlow, flashA * 0.8f);
        }
        else
        {
            Fx.SetColor(b.RingMat, new Color(b.RingTint.r, b.RingTint.g, b.RingTint.b, ringA));
            Fx.SetColor(b.FlashMat, new Color(flashTint.r, flashTint.g, flashTint.b, flashA * 0.6f));
        }
    }

    /// <summary>White at the glow's own brightness (its brightest channel on every channel).</summary>
    private static Color WhiteHot(Color glow)
    {
        float m = Mathf.Max(glow.r, Mathf.Max(glow.g, glow.b));
        return new Color(m, m, m, 1f);
    }

    // vanilla gold: the Sawblade's HDR (4, 2.84, 0) on a saturated gold tint
    private static readonly Color RingTint = new(1f, 0.78f, 0.25f, 1f), RingGlow = new(3.5f, 2.5f, 0.2f, 1f);
    private static readonly Color FlashTint = new(1f, 0.86f, 0.45f, 1f), FlashGlow = new(3f, 2.3f, 0.5f, 1f);

    private static Burst? New()
    {
        if (Pool.Count >= 24) return null;
        if (_holder == null)
        {
            _holder = new GameObject("HourglassMage_BorrowedTimeBursts");
            UObject.DontDestroyOnLoad(_holder);
        }

        var b = new Burst { Root = new GameObject("Burst") };
        b.Root.transform.SetParent(_holder.transform, false);
        bool glow = GameVfx.Available;
        var flashTex = (Texture?)GameVfx.Texture("ps_circle_soft") ?? TextureFiles.Texture("Grain.png");
        // a soft ring (the game's ps_circle_soft_outline: a bright inner edge fading out) in the element's colour
        var ringTex = (Texture?)GameVfx.Texture("ps_circle_soft_outline") ?? GameVfx.Texture("ps_circle_soft");
        b.RingMat = glow && ringTex != null ? GameVfx.Glow("BT_BurstRing", ringTex, RingTint, RingGlow, 3105) : null;
        b.RingMat ??= Fx.TexturedMaterial("HourglassMage_BT_BurstRing", ringTex as Texture2D, Color.white, 3105);
        b.FlashMat = glow ? GameVfx.Glow("BT_BurstFlash", flashTex, FlashTint, FlashGlow, 3104) : null;
        b.FlashMat ??= Fx.TexturedMaterial("HourglassMage_BT_BurstFlash", flashTex as Texture2D, Color.white, 3104);
        if (ringTex != null)
        {
            b.Ring = Flat("Ring", b.Root.transform, b.RingMat); // a quad: the texture is the soft ring
            b.Ring2 = Flat("Ring2", b.Root.transform, b.RingMat);
        }
        else
        {
            _ringMesh ??= RingMesh();
            b.Ring = MeshBuild.Part(b.Root.transform, "Ring", _ringMesh, b.RingMat, Vector3.zero);
            b.Ring.localRotation = Quaternion.Euler(90f, 0f, 0f);
            b.Ring2 = MeshBuild.Part(b.Root.transform, "Ring2", _ringMesh, b.RingMat, Vector3.zero);
            b.Ring2.localRotation = Quaternion.Euler(90f, 0f, 0f);
        }

        b.RingIsQuad = ringTex != null;
        b.Flash = Flat("Flash", b.Root.transform, b.FlashMat);
        b.Sand = Fx.Sand(b.Root.transform, "Sand", 0.3f, 0f, 0.9f, 0.16f, new Color(1.5f, 1.15f, 0.4f, 1f),
            ParticleSystemShapeType.Sphere, lifetime: 0.8f, speed: 3f);
        var em = b.Sand.emission;
        em.rateOverTime = 0f;
        b.Sand.Play();
        Pool.Add(b);
        return b;
    }

    private static Mesh? _ringMesh;

    private static Mesh RingMesh()
    {
        var m = MeshBuild.New("HourglassMage_BT_BurstRing");
        MeshBuild.Swirl(m, Solids.Swirl(0.94f, 1f, 1f, 0f, 64, 1));
        return m;
    }

    private static Transform Flat(string name, Transform parent, Material? m)
    {
        var go = Fx.Primitive(PrimitiveType.Quad, name, parent, m);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        return go.transform;
    }

    public static void Clear()
    {
        foreach (var b in Pool)
        {
            if (b.Root == null) continue;
            b.Busy = false;
            b.Root.SetActive(false);
        }
    }
}
