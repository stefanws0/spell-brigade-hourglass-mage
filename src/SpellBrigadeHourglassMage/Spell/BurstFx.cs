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
    private const float Life = WatchMath.RingTime; // one ring, 20 % -> 110 % of the splash radius in 0.35 s

    private sealed class Burst
    {
        public GameObject Root = null!;
        public Transform Ring = null!, Flash = null!;
        public Material? RingMat, FlashMat;
        public ParticleSystem Sand = null!;
        public Vector3 Pos;
        public float Radius, Start;
        public bool Strong;
        public bool Busy;
    }

    private static readonly List<Burst> Pool = new();
    private static GameObject? _holder;
    private static readonly DialPalette P = DialPalette.Get(DialPaletteName.SunlitGold);

    public static void Play(Vector3 pos, float radius, bool strong)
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
            b.Root.transform.position = pos + Vector3.up * 0.12f;
            b.Root.SetActive(true);
            var main = b.Sand.main;
            main.startSpeed = new ParticleSystem.MinMaxCurve(strong ? 3.2f : 1.6f);
            b.Sand.transform.localPosition = new Vector3(0f, 0.6f, 0f);
            if (!b.Sand.isPlaying) b.Sand.Play();
            b.Sand.Emit(strong ? 18 : 8);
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
        float t = (now - b.Start) / Life;
        if (t >= 1f)
        {
            if (b.Sand.particleCount == 0 || t > 3f)
            {
                b.Busy = false;
                b.Root.SetActive(false);
            }

            b.Ring.localScale = Vector3.zero;
            b.Flash.localScale = Vector3.zero;
            return;
        }

        float k = SpellConfig.Intensity.Value * (b.Strong ? 1f : 0.5f);
        var (rr, ra) = WatchMath.Ring(t * Life);
        float d = 2f * b.Radius * rr;
        b.Ring.localScale = new Vector3(d, d, 1f);
        float ringA = ra * k;
        float flashT = Mathf.Clamp01(t / 0.35f);
        float fd = b.Radius * (0.6f + 0.6f * flashT);
        b.Flash.localScale = new Vector3(fd, fd, 1f);
        float flashA = (1f - flashT) * k;
        if (GameVfx.Available)
        {
            GameVfx.SetGlow(b.RingMat, Col(P.RimTint), Col(P.RimGlow).Scale(2f), ringA);
            GameVfx.SetGlow(b.FlashMat, Col(P.FaceTint), Col(P.FaceGlow).Scale(2f), flashA * 0.8f);
        }
        else
        {
            Fx.SetColor(b.RingMat, new Color(1f, 0.86f, 0.42f, ringA));
            Fx.SetColor(b.FlashMat, new Color(1f, 0.9f, 0.6f, flashA * 0.6f));
        }
    }

    private static Color Col(Rgba c) => new(c.R, c.G, c.B, c.A);

    private static Color Scale(this Color c, float k) => new(c.r * k, c.g * k, c.b * k, c.a);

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
        var ringTex = (Texture?)GameVfx.Texture("ps_circle_soft_outline") ?? GameVfx.Texture("ps_circle_soft") ?? TextureFiles.Texture("DialTicks.png");
        var flashTex = (Texture?)GameVfx.Texture("ps_circle_soft") ?? TextureFiles.Texture("Grain.png");
        b.RingMat = glow ? GameVfx.Glow("BT_BurstRing", ringTex, Col(P.RimTint), Col(P.RimGlow), 3105, edge: true) : null;
        b.RingMat ??= Fx.TexturedMaterial("HourglassMage_BT_BurstRing", ringTex as Texture2D, Color.white, 3105);
        b.FlashMat = glow ? GameVfx.Glow("BT_BurstFlash", flashTex, Col(P.FaceTint), Col(P.FaceGlow), 3104) : null;
        b.FlashMat ??= Fx.TexturedMaterial("HourglassMage_BT_BurstFlash", flashTex as Texture2D, Color.white, 3104);
        b.Ring = Flat("Ring", b.Root.transform, b.RingMat);
        b.Flash = Flat("Flash", b.Root.transform, b.FlashMat);
        b.Sand = Fx.Sand(b.Root.transform, "Sand", 0.3f, 0f, 0.9f, 0.16f, new Color(P.Particles.R * 1.5f, P.Particles.G * 1.5f, P.Particles.B * 1.5f, 1f),
            ParticleSystemShapeType.Sphere, lifetime: 0.8f, speed: 3f);
        var em = b.Sand.emission;
        em.rateOverTime = 0f;
        b.Sand.Play();
        Pool.Add(b);
        return b;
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
