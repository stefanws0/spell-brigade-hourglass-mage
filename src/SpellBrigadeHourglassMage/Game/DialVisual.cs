namespace SpellBrigadeHourglassMage.Game;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Core;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>Both Last Grain renderers: <see cref="DialVisual"/> (game shaders) and <see cref="ClockVisual"/> (fallback).</summary>
internal interface IGrainVisual
{
    bool Alive { get; }
    void Show(Vector3 pos, float radius, float elapsed, float remaining, float now);
    void Hide();
    void Destroy();
}

/// <summary>
/// The Last Grain clock dial. Two ways to get its parts: from the mod's VFX bundle (0.6.0: prefab authored in Unity
/// with real particle systems; see <see cref="VfxBundle"/>), or built in code (0.5.0). Either way it is drawn the way
/// the game draws its magic circles: the game's MagicGlow shader with
/// white brush masks, tinted with HDR violet and gold and animated by the shader's own noise. Ground glow and rim use
/// the game's soft circle textures; ticks, numerals, hands and gear are the mod's masks (tools/make_dial_masks.py).
/// </summary>
internal sealed class DialVisual : IGrainVisual
{
    private static readonly Color VioletTint = new(0.62f, 0.35f, 1f, 1f);
    private static readonly Color VioletGlow = new(1.1f, 0.35f, 3.2f, 1f);
    private static readonly Color GoldTint = new(1f, 0.8f, 0.35f, 1f);
    private static readonly Color GoldGlow = new(2.6f, 1.5f, 0.35f, 1f);

    /// <summary>The look (Visual.DialPalette), read when the dial is made.</summary>
    private readonly DialPalette _p = DialPalette.Get(ModConfig.DialPalette.Value);
    private static Color Col(Rgba c) => new(c.R, c.G, c.B, c.A);

    private sealed class Part
    {
        public Transform T = null!;
        public Material? M;
    }

    private readonly GameObject _root;
    private readonly Part _ground, _rim, _ticks, _gear;
    private readonly Part[] _numerals = new Part[12];
    private readonly Transform _minute, _hour;
    private readonly Material? _minuteMat, _hourMat;
    private readonly List<(Transform pivot, Material? m, float lag, bool minute, int k)> _smears = new();
    private readonly ParticleSystem _sparkles;
    private bool _playing;

    // bundle-only particle systems (null on the code path): sand orbiting backwards, unfold burst, tick flash, outro
    private readonly ParticleSystem? _orbit, _burst, _tick, _suck;
    private readonly float _sparkleRate, _orbitRate, _suckRate;
    private readonly bool _fromBundle;
    private bool _burstDone, _tickDone, _suckOn;

    public bool Alive => _root != null;

    /// <summary>The dial from the bundle prefab.</summary>
    public DialVisual(GameObject prefab)
    {
        _fromBundle = true;
        _root = VfxBundle.Spawn(prefab, null, n => n switch
        {
            "Ground" => GameVfx.Texture("ps_circle_innerfade_light"), // the game's own soft circles when it has them
            "Rim" => GameVfx.Texture("MagicCircleEdge"),
            _ => null,
        });
        _root.name = "HourglassMage_LastGrainDial";
        Part Find(string n) => new() { T = Child(_root.transform, n), M = Child(_root.transform, n).GetComponent<MeshRenderer>().sharedMaterial };
        _ground = Find("Ground");
        _rim = Find("Rim");
        _ticks = Find("Ticks");
        for (int i = 0; i < 12; i++) _numerals[i] = Find($"Num{i}");
        Transform Pivot(string n, out Material? m)
        {
            var pv = Child(_root.transform, n + "Pivot");
            m = pv.GetChild(0).GetComponent<MeshRenderer>().sharedMaterial;
            return pv;
        }

        for (int k = 1; k <= 3; k++)
        {
            var mp = Pivot($"MinuteSmear{k}", out var mm);
            _smears.Add((mp, mm, k * 8f, true, k));
            var hp = Pivot($"HourSmear{k}", out var hm);
            _smears.Add((hp, hm, k * 6f, false, k));
        }

        _hour = Pivot("Hour", out _hourMat);
        _minute = Pivot("Minute", out _minuteMat);
        _gear = Find("Gear");
        var fx = Child(_root.transform, "FX");
        _sparkles = Child(fx, "RimSparkles").GetComponent<ParticleSystem>();
        _orbit = Child(fx, "SandOrbit").GetComponent<ParticleSystem>();
        _burst = Child(fx, "UnfoldBurst").GetComponent<ParticleSystem>();
        _tick = Child(fx, "TickFlash").GetComponent<ParticleSystem>();
        _suck = Child(fx, "OutroSuck").GetComponent<ParticleSystem>();
        // for a constant rate the multiplier IS the rate, so keep the authored rates to scale from
        _sparkleRate = _sparkles.emission.rateOverTimeMultiplier;
        // the palette tints every particle (as in the rendered options)
        foreach (var ps in new[] { _sparkles, _orbit, _burst, _tick, _suck })
        {
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            if (pr == null || pr.sharedMaterial == null) continue;
            var pm = new Material(pr.sharedMaterial) { name = "HourglassMage_" + ps.gameObject.name };
            pm.hideFlags = HideFlags.HideAndDontSave;
            // the burst and the outro use alpha-blended sand, which needs a brighter tint than the additive glints
            bool sand = ps == _burst || ps == _suck;
            var tint = sand ? new Color(Mathf.Min(1f, _p.Particles.R * 1.6f), Mathf.Min(1f, _p.Particles.G * 1.6f), Mathf.Min(1f, _p.Particles.B * 1.6f), 1f) : Col(_p.Particles);
            if (pm.HasProperty(Props.Id("_BaseColor"))) pm.SetColor(Props.Id("_BaseColor"), tint);
            pr.sharedMaterial = pm;
        }
        if (_p.Orbit > 1f) { var om = _orbit.main; om.maxParticles = 1200; }
        _orbitRate = _orbit.emission.rateOverTimeMultiplier;
        _suckRate = _suck.emission.rateOverTimeMultiplier;
        StopAll();
        _root.SetActive(false);
    }

    private static Transform Child(Transform root, string name)
    {
        var t = root.Find(name);
        if (t == null) throw new InvalidOperationException($"bundle dial has no part '{name}'");
        return t;
    }

    private void StopAll()
    {
        foreach (var ps in new[] { _sparkles, _orbit, _burst, _tick, _suck })
            if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        _burstDone = _tickDone = _suckOn = false;
    }

    private static void Radius(ParticleSystem? ps, float r)
    {
        if (ps == null) return;
        var sh = ps.shape;
        sh.radius = Mathf.Max(0.01f, r);
    }

    private static void Rate(ParticleSystem? ps, float rate)
    {
        if (ps == null) return;
        var em = ps.emission;
        em.rateOverTimeMultiplier = rate;
    }

    /// <summary>The dial built in code (0.5.0).</summary>
    public DialVisual()
    {
        _root = new GameObject("HourglassMage_LastGrainDial");
        _ground = Quad("Ground", GameVfx.Texture("ps_circle_innerfade_light") ?? GameVfx.Texture("ps_circle_soft"), VioletTint, VioletGlow, 3001, false);
        _rim = Quad("Rim", GameVfx.Texture("MagicCircleEdge") ?? GameVfx.Texture("ps_circle_soft_outline"), VioletTint, VioletGlow, 3002, true);
        _ticks = Quad("Ticks", TextureFiles.Texture("DialTicks.png"), GoldTint, GoldGlow, 3003, false);
        for (int i = 0; i < 12; i++)
            _numerals[i] = Quad($"Num{i}", TextureFiles.Texture($"DialNum{(i == 0 ? 12 : i):00}.png"), GoldTint, GoldGlow, 3004, false);
        for (int k = 1; k <= 3; k++)
        {
            var mp = Hand($"MinuteSmear{k}", "DialHandMinute.png", VioletTint, VioletGlow, 3005, out var mm);
            _smears.Add((mp, mm, k * 8f, true, k));
            var hp = Hand($"HourSmear{k}", "DialHandHour.png", VioletTint, VioletGlow, 3005, out var hm);
            _smears.Add((hp, hm, k * 6f, false, k));
        }

        _hour = Hand("Hour", "DialHandHour.png", GoldTint, GoldGlow, 3006, out _hourMat);
        _minute = Hand("Minute", "DialHandMinute.png", GoldTint, GoldGlow, 3007, out _minuteMat);
        _gear = Quad("Gear", TextureFiles.Texture("DialGear.png"), GoldTint, GoldGlow, 3008, false);
        _sparkles = Fx.Sand(_root.transform, "RimSparkles", 1f, 8f, 0f, 0.22f, Fx.Gold, ParticleSystemShapeType.Circle, 0.35f, speed: 0f);
        _root.SetActive(false);
    }

    private Part Quad(string name, Texture? tex, Color tint, Color glow, int queue, bool edge)
    {
        var m = GameVfx.Glow("Dial" + name, tex, tint, glow, queue, edge);
        var go = Fx.Primitive(PrimitiveType.Quad, name, _root.transform, m);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        return new Part { T = go.transform, M = m };
    }

    private Transform Hand(string name, string file, Color tint, Color glow, int queue, out Material? mat)
    {
        var pivot = new GameObject(name + "Pivot").transform;
        pivot.SetParent(_root.transform, false);
        mat = GameVfx.Glow("Dial" + name, TextureFiles.Texture(file), tint, glow, queue);
        var go = Fx.Primitive(PrimitiveType.Quad, name, pivot, mat);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        return pivot;
    }

    private static void SizeHand(Transform pivot, float length, float aspect, float pivotFromBottom, float y)
    {
        var q = pivot.GetChild(0);
        q.localScale = new Vector3(length * aspect, length, 1f);
        q.localPosition = new Vector3(0f, y, (0.5f - pivotFromBottom) * length);
    }

    public void Show(Vector3 pos, float radius, float elapsed, float remaining, float now)
    {
        if (!_root.activeSelf) _root.SetActive(true);
        if (!_playing)
        {
            _sparkles.Play();
            _orbit?.Play();
            _playing = true;
        }

        float intensity = ModConfig.BubbleIntensity.Value;
        float fade = DialTiming.Fade(elapsed, remaining) * intensity;
        float u = DialTiming.UnfoldProgress(elapsed);
        float outro = DialTiming.OutroProgress(remaining);
        float r = DialTiming.Radius(radius, elapsed, remaining);
        float tick = DialTiming.TickPulse(elapsed);
        float hands = Mathf.Clamp01(u * 2f) * fade;

        _root.transform.position = pos;
        Place(_ground, 0.05f, r * 2.05f, 0f);
        // FaceOpacity (default 0.7) scales the palette's face opacity
        GameVfx.SetGlow(_ground.M, Col(_p.FaceTint), Col(_p.FaceGlow), _p.Face * ModConfig.FaceOpacity.Value / 0.7f * fade);
        float pulse = 0.7f + 0.2f * Mathf.Sin(now * 4f) + 0.6f * tick;
        Place(_rim, 0.06f, r * 2.12f * (1f + 0.03f * tick), 0f);
        GameVfx.SetGlow(_rim.M, Col(_p.RimTint), Col(_p.RimGlow) * pulse, Mathf.Clamp01(pulse) * fade * _p.Rim);
        Place(_ticks, 0.07f, r * 2f, 0f);
        GameVfx.SetGlow(_ticks.M, Col(_p.MarkTint), Col(_p.MarkGlow), Mathf.Clamp01(u * 1.5f) * fade * _p.Ticks);

        float nh = r * 0.17f;
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f * Mathf.Deg2Rad;
            var n = _numerals[i];
            n.T.localPosition = new Vector3(Mathf.Sin(a) * r * 0.66f, 0.08f, Mathf.Cos(a) * r * 0.66f);
            n.T.localScale = new Vector3(nh, nh, 1f);
            GameVfx.SetGlow(n.M, Col(_p.NumTint), Col(_p.NumGlow), DialTiming.NumeralAlpha(i, elapsed) * fade * _p.Nums);
        }

        float minute = DialTiming.MinuteAngle(elapsed, remaining), hour = DialTiming.HourAngle(elapsed, remaining);
        SizeHand(_minute, r * 0.84f, 96f / 640f, 48f / 640f, 0.11f);
        SizeHand(_hour, r * 0.56f, 128f / 512f, 64f / 512f, 0.12f);
        _minute.localRotation = Quaternion.Euler(0f, minute, 0f);
        _hour.localRotation = Quaternion.Euler(0f, hour, 0f);
        GameVfx.SetGlow(_minuteMat, Col(_p.HandTint), Col(_p.HandGlow), hands * _p.Hands);
        GameVfx.SetGlow(_hourMat, Col(_p.HandTint), Col(_p.HandGlow), hands * _p.Hands);
        foreach (var (pivot, m, lag, isMinute, k) in _smears)
        {
            if (isMinute) SizeHand(pivot, r * 0.84f, 96f / 640f, 48f / 640f, 0.10f);
            else SizeHand(pivot, r * 0.56f, 128f / 512f, 64f / 512f, 0.10f);
            pivot.localRotation = Quaternion.Euler(0f, (isMinute ? minute : hour) + lag * (1f + 2f * outro), 0f);
            GameVfx.SetGlow(m, Col(_p.SmearTint), Col(_p.SmearGlow), (0.45f - 0.12f * k) * hands * _p.Smears);
        }

        Place(_gear, 0.13f, r * 0.15f, -now * 90f);
        GameVfx.SetGlow(_gear.M, Col(_p.HandTint), Col(_p.HandGlow), hands * _p.Gear);

        if (_fromBundle)
        {
            // the bundle's particles are authored in metres for a 6 m dial: follow the live radius, scale the rates
            Radius(_sparkles, 0.97f * r);
            Radius(_orbit, 0.85f * r);
            Radius(_burst, 0.15f * r);
            Radius(_tick, r);
            Radius(_suck, r);
            Rate(_sparkles, _sparkleRate * fade * radius / 6f * _p.Sparkle);
            Rate(_orbit, _orbitRate * fade * Mathf.Pow(1f - outro, 3f) * radius / 6f * _p.Orbit);
            Rate(_suck, outro < 0.95f ? _suckRate * radius / 6f : 0f);
            if (!_burstDone) { _burst?.Play(); _burstDone = true; }
            if (!_tickDone && elapsed > DialTiming.Unfold) { _tick?.Play(); _tickDone = true; }
            if (!_suckOn && outro > 0f) { _suck?.Play(); _suckOn = true; }
            return;
        }

        var sh = _sparkles.shape;
        sh.radius = r * 0.95f;
        _sparkles.transform.localPosition = new Vector3(0, 0.15f, 0);
        var em = _sparkles.emission;
        em.rateOverTime = 8f * radius / 6f * fade + 30f * tick;
    }

    private static void Place(Part p, float y, float size, float yaw)
    {
        p.T.localPosition = new Vector3(0, y, 0);
        p.T.localScale = new Vector3(size, size, 1f);
        p.T.localRotation = Quaternion.Euler(90f, yaw, 0f);
    }

    public void Hide()
    {
        if (_root == null) return;
        if (_playing)
        {
            if (_fromBundle) StopAll();
            else _sparkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _playing = false;
        }

        if (_root.activeSelf) _root.SetActive(false);
    }

    public void Destroy()
    {
        if (_root != null) UObject.Destroy(_root);
    }
}
