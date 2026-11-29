namespace SpellBrigadeHourglassMage.Game;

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
/// The Last Grain clock dial (0.5.0) drawn the way the game draws its magic circles: the game's MagicGlow shader with
/// white brush masks, tinted with HDR violet and gold and animated by the shader's own noise. Ground glow and rim use
/// the game's soft circle textures; ticks, numerals, hands and gear are the mod's masks (tools/make_dial_masks.py).
/// </summary>
internal sealed class DialVisual : IGrainVisual
{
    private static readonly Color VioletTint = new(0.62f, 0.35f, 1f, 1f);
    private static readonly Color VioletGlow = new(1.1f, 0.35f, 3.2f, 1f);
    private static readonly Color GoldTint = new(1f, 0.8f, 0.35f, 1f);
    private static readonly Color GoldGlow = new(2.6f, 1.5f, 0.35f, 1f);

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

    public bool Alive => _root != null;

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
        GameVfx.SetGlow(_ground.M, VioletTint, VioletGlow * 0.6f, ModConfig.FaceOpacity.Value * 0.7f * fade);
        float pulse = 0.7f + 0.2f * Mathf.Sin(now * 4f) + 0.6f * tick;
        Place(_rim, 0.06f, r * 2.12f * (1f + 0.03f * tick), 0f);
        GameVfx.SetGlow(_rim.M, VioletTint, VioletGlow * pulse, Mathf.Clamp01(pulse) * fade);
        Place(_ticks, 0.07f, r * 2f, 0f);
        GameVfx.SetGlow(_ticks.M, GoldTint, GoldGlow, Mathf.Clamp01(u * 1.5f) * fade);

        float nh = r * 0.17f;
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f * Mathf.Deg2Rad;
            var n = _numerals[i];
            n.T.localPosition = new Vector3(Mathf.Sin(a) * r * 0.66f, 0.08f, Mathf.Cos(a) * r * 0.66f);
            n.T.localScale = new Vector3(nh, nh, 1f);
            GameVfx.SetGlow(n.M, GoldTint, GoldGlow, DialTiming.NumeralAlpha(i, elapsed) * fade);
        }

        float minute = DialTiming.MinuteAngle(elapsed, remaining), hour = DialTiming.HourAngle(elapsed, remaining);
        SizeHand(_minute, r * 0.84f, 96f / 640f, 48f / 640f, 0.11f);
        SizeHand(_hour, r * 0.56f, 128f / 512f, 64f / 512f, 0.12f);
        _minute.localRotation = Quaternion.Euler(0f, minute, 0f);
        _hour.localRotation = Quaternion.Euler(0f, hour, 0f);
        GameVfx.SetGlow(_minuteMat, GoldTint, GoldGlow, hands);
        GameVfx.SetGlow(_hourMat, GoldTint, GoldGlow, hands);
        foreach (var (pivot, m, lag, isMinute, k) in _smears)
        {
            if (isMinute) SizeHand(pivot, r * 0.84f, 96f / 640f, 48f / 640f, 0.10f);
            else SizeHand(pivot, r * 0.56f, 128f / 512f, 64f / 512f, 0.10f);
            pivot.localRotation = Quaternion.Euler(0f, (isMinute ? minute : hour) + lag * (1f + 2f * outro), 0f);
            GameVfx.SetGlow(m, VioletTint, VioletGlow, (0.45f - 0.12f * k) * hands);
        }

        Place(_gear, 0.13f, r * 0.15f, -now * 90f);
        GameVfx.SetGlow(_gear.M, GoldTint, GoldGlow, hands);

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
            _sparkles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _playing = false;
        }

        if (_root.activeSelf) _root.SetActive(false);
    }

    public void Destroy()
    {
        if (_root != null) UObject.Destroy(_root);
    }
}
