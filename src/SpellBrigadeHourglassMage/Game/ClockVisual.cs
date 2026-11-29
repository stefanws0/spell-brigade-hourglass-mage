namespace SpellBrigadeHourglassMage.Game;

using System.Collections.Generic;
using SpellBrigadeHourglassMage.Core;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// The Last Grain area as a clock dial on the ground (design 1): a painted violet face with gold ticks, gold Roman
/// numerals that appear one by one clockwise, an hour and a minute hand sweeping BACKWARDS at different speeds with a
/// fading violet smear, a gold gear on the pivot, a softly pulsing violet rim with the odd gold sparkle.
/// Unfolds over 0.4 s with a tick pulse; in the last second the hands race and the face fades and shrinks.
/// All textures are the mod's own (tools/make_clock_textures.py).
/// </summary>
internal sealed class ClockVisual : IGrainVisual
{
    private const float Unfold = 0.4f;
    private const float Outro = 1.0f;
    private const int Smears = 4;
    private const float MinuteSpeed = 150f; // degrees per second, backwards
    private const float HourSpeed = 40f;

    private sealed class Part
    {
        public Transform T = null!;
        public Material? M;
    }

    private readonly GameObject _root;
    private readonly Part _face, _rim, _gear;
    private readonly Part[] _numerals = new Part[12];
    private readonly Transform _minutePivot, _hourPivot;
    private readonly List<(Transform pivot, Material? m, float lag, bool minute)> _smears = new();
    private readonly Material? _minuteMat, _hourMat;
    private readonly ParticleSystem _sparkles;
    private bool _playing;

    public ClockVisual()
    {
        _root = new GameObject("HourglassMage_LastGrainClock");
        _face = Quad("Face", "ClockFace.png", 3001);
        _rim = Quad("Rim", "ClockRim.png", 3004);
        for (int i = 0; i < 12; i++) _numerals[i] = Quad($"Numeral{i}", $"Numeral{(i == 0 ? 12 : i):00}.png", 3003);

        // smears first so the solid hands draw over them
        for (int k = 1; k <= Smears; k++)
        {
            var mp = Hand($"MinuteSmear{k}", "HandMinute.png", 3002, out var mm);
            _smears.Add((mp, mm, k * 7f, true));
            var hp = Hand($"HourSmear{k}", "HandHour.png", 3002, out var hm);
            _smears.Add((hp, hm, k * 5f, false));
        }

        _hourPivot = Hand("Hour", "HandHour.png", 3005, out _hourMat);
        _minutePivot = Hand("Minute", "HandMinute.png", 3006, out _minuteMat);
        _gear = Quad("Gear", "ClockGear.png", 3007);
        _sparkles = Fx.Sand(_root.transform, "RimSparkles", 1f, 8f, 0f, 0.25f, Fx.Gold, ParticleSystemShapeType.Circle, 0.35f, speed: 0f);
        _root.SetActive(false);
    }

    public bool Alive => _root != null;

    private Part Quad(string name, string file, int queue)
    {
        var m = Fx.TexturedMaterial("HourglassMage_Clock_" + name, TextureFiles.Texture(file), Color.white, queue);
        var go = Fx.Primitive(PrimitiveType.Quad, name, _root.transform, m);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // flat on the ground, texture top towards +Z
        return new Part { T = go.transform, M = m };
    }

    /// <summary>A pivot at the dial's centre with the hand quad hanging off it (the texture's pivot is near its bottom).</summary>
    private Transform Hand(string name, string file, int queue, out Material? mat)
    {
        var pivot = new GameObject(name + "Pivot").transform;
        pivot.SetParent(_root.transform, false);
        mat = Fx.TexturedMaterial("HourglassMage_Clock_" + name, TextureFiles.Texture(file), Color.white, queue);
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

    /// <param name="elapsed">seconds since the area opened</param>
    /// <param name="remaining">seconds until it closes</param>
    public void Show(Vector3 pos, float radius, float elapsed, float remaining, float now)
    {
        if (!_root.activeSelf) _root.SetActive(true);
        if (!_playing)
        {
            _sparkles.Play();
            _playing = true;
        }

        float intensity = ModConfig.BubbleIntensity.Value;
        float faceAlpha = ModConfig.FaceOpacity.Value;
        float u = Mathf.Clamp01(elapsed / Unfold);
        float outro = Mathf.Clamp01(1f - remaining / Outro);                  // 0 → 1 over the last second
        float fade = (1f - outro) * Mathf.Clamp01(elapsed / 0.08f) * intensity;
        float r = radius * Mathf.Max(0.01f, Fx.EaseOutBack(u)) * (1f - 0.15f * outro);

        _root.transform.position = pos;

        _face.T.localPosition = new Vector3(0, 0.05f, 0);
        _face.T.localScale = new Vector3(r * 2f, r * 2f, 1f);
        Fx.SetColor(_face.M, new Color(1, 1, 1, faceAlpha * fade));

        // the rim breathes; a "tick" flash when the dial has unfolded
        float tick = elapsed > Unfold ? Mathf.Exp(-(elapsed - Unfold) * 7f) : 0f;
        float pulse = 0.55f + 0.2f * Mathf.Sin(now * 4f) + 0.6f * tick;
        _rim.T.localPosition = new Vector3(0, 0.07f, 0);
        _rim.T.localScale = new Vector3(r * 2.1f * (1f + 0.04f * tick), r * 2.1f * (1f + 0.04f * tick), 1f);
        Fx.SetColor(_rim.M, new Color(1, 1, 1, Mathf.Clamp01(pulse) * fade));

        // numerals appear clockwise during the unfold, upright towards the camera
        float nh = r * 0.13f;
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f * Mathf.Deg2Rad;
            var n = _numerals[i];
            n.T.localPosition = new Vector3(Mathf.Sin(a) * r * 0.70f, 0.08f, Mathf.Cos(a) * r * 0.70f);
            n.T.localScale = new Vector3(nh * 220f / 160f, nh, 1f);
            float appear = Mathf.Clamp01(u * 13f - i);
            Fx.SetColor(n.M, new Color(1, 1, 1, appear * fade));
        }

        // hands run backwards (counter-clockwise from above) and race in the last second
        float t = elapsed + 1.5f * outro * outro * Outro;                     // ∫(1 + 3·outro) dt
        float minute = -MinuteSpeed * t, hour = 180f - HourSpeed * t;
        SizeHand(_minutePivot, r * 0.86f, 96f / 640f, 48f / 640f, 0.10f);
        SizeHand(_hourPivot, r * 0.58f, 128f / 512f, 64f / 512f, 0.11f);
        _minutePivot.localRotation = Quaternion.Euler(0f, minute, 0f);
        _hourPivot.localRotation = Quaternion.Euler(0f, hour, 0f);
        Fx.SetColor(_minuteMat, new Color(1, 1, 1, Mathf.Clamp01(u * 2f) * fade));
        Fx.SetColor(_hourMat, new Color(1, 1, 1, Mathf.Clamp01(u * 2f) * fade));
        foreach (var (pivot, m, lag, isMinute) in _smears)
        {
            if (pivot == null) continue;
            if (isMinute) SizeHand(pivot, r * 0.86f, 96f / 640f, 48f / 640f, 0.09f);
            else SizeHand(pivot, r * 0.58f, 128f / 512f, 64f / 512f, 0.09f);
            float speedUp = 1f + 2f * outro;
            pivot.localRotation = Quaternion.Euler(0f, (isMinute ? minute : hour) + lag * speedUp, 0f);
            int k = Mathf.RoundToInt(lag / (isMinute ? 7f : 5f));
            Fx.SetColor(m, new Color(0.75f, 0.5f, 1f, (0.32f - 0.07f * k) * Mathf.Clamp01(u * 2f) * fade));
        }

        _gear.T.localPosition = new Vector3(0, 0.13f, 0);
        _gear.T.localScale = new Vector3(r * 0.17f, r * 0.17f, 1f);
        _gear.T.localRotation = Quaternion.Euler(90f, -now * 90f, 0f);
        Fx.SetColor(_gear.M, new Color(1, 1, 1, Mathf.Clamp01(u * 2f) * fade));

        var sh = _sparkles.shape;
        sh.radius = r * 0.92f;
        _sparkles.transform.localPosition = new Vector3(0, 0.15f, 0);
        var em = _sparkles.emission;
        em.rateOverTime = 6f * radius / 6f * fade + 30f * tick;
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
