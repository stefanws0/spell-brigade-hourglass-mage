namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// The clock above a clocked enemy (Stefan's pick, option 3 "ring = time, pie = damage"), drawn in code with the
/// game's own see-through yellow spell material (<see cref="SpellMaterials.Glow"/>: Knelly's Bell armour, MagicGlow)
/// and turned towards the camera. Back to front: a translucent pale-yellow face; the bank as a pie filling clockwise
/// from 12 (bank / the enemy's current health, full = the burst will kill), gold, orange above 60 %, red when full;
/// 12 bright ticks (bigger at 12, 3, 6 and 9); a glowing rim; outside it a bright cream time ring, full at the pin,
/// draining clockwise from 12 and empty at the burst; one bright hand making one turn from 12 back to 12, and a cap.
/// At the burst it swells and fades; when its enemy dies first it just fades.
/// </summary>
internal sealed class OverheadClock
{
    public static readonly Color Yellow = new(1f, 0.82f, 0.18f, 1f);

    // tint (alpha = opacity) and HDR emission per part, around the Bell armour's own (1, 0.93, 0, 0.36) / (2.67, 2.06, 0)
    private static readonly Color FaceTint = new(1f, 0.93f, 0.45f, 0.28f), FaceGlow = new(0.5f, 0.42f, 0.1f);
    private static readonly Color LineTint = new(1f, 0.96f, 0.7f, 0.95f), LineGlow = new(2.2f, 1.9f, 0.9f);
    private static readonly Color RimTint = new(1f, 0.9f, 0.3f, 0.85f), RimGlow = new(2.67f, 2.06f, 0.2f);
    private static readonly Color TimeTint = new(1f, 0.97f, 0.84f, 0.95f), TimeGlow = new(2.4f, 2.3f, 1.8f);
    private static readonly Color[] BankTint =
    {
        new(1f, 0.8f, 0.18f, 0.7f), // gold
        new(1f, 0.55f, 0.1f, 0.75f), // orange, above 60 %
        new(1f, 0.22f, 0.14f, 0.8f), // red, the burst will kill
    };
    private static readonly Color[] BankGlow = { new(1.6f, 1.1f, 0.1f), new(1.8f, 0.7f, 0.05f), new(2f, 0.3f, 0.15f) };

    private const int Segments = 48;
    private static readonly List<OverheadClock> Dying = new();
    private static readonly Dictionary<string, Mesh> Shared = new();

    private readonly GameObject _root;
    private readonly Transform _scaler, _hand, _timeRing;
    private readonly Material? _face, _bank, _lines, _rim, _time;
    private readonly Mesh _bankMesh, _timeMesh;
    private float _shownBank = -1f, _shownTime = -1f;
    private int _band = -1;
    private float _dieStart = -1f;
    private bool _pop;
    private float _alpha = 1f;

    private OverheadClock()
    {
        _root = new GameObject("HourglassMage_BorrowedTimeClock");
        _scaler = new GameObject("Scale").transform;
        _scaler.SetParent(_root.transform, false);

        _face = SpellMaterials.Glow("BT_Face", FaceTint, FaceGlow, 3100);
        Static("Face", Shapes.Arc(0f, 0.46f, 1f, Segments), _face, 0.05f);
        _bankMesh = NewMesh("BT_Bank");
        _bank = SpellMaterials.Glow("BT_Bank", BankTint[0], BankGlow[0], 3101);
        Part("Bank", _bankMesh, _bank, 0.04f);
        _lines = SpellMaterials.Glow("BT_Lines", LineTint, LineGlow, 3102);
        Static("Ticks", Shapes.Ticks(12, 0.43f, 0.07f, 0.04f, 0.13f, 0.075f, 3), _lines, 0.03f);
        _rim = SpellMaterials.Glow("BT_Rim", RimTint, RimGlow, 3103);
        Static("Rim", Shapes.Arc(0.455f, 0.5f, 1f, Segments), _rim, 0.02f);
        _timeMesh = NewMesh("BT_Time");
        _time = SpellMaterials.Glow("BT_Time", TimeTint, TimeGlow, 3104);
        _timeRing = Part("TimeRing", _timeMesh, _time, 0.01f);
        _hand = new GameObject("HandPivot").transform;
        _hand.SetParent(_scaler, false);
        var hand = Static("Hand", Shapes.Hand(0.075f, 0.36f, 0.06f), _lines, 0f);
        hand.SetParent(_hand, false);
        hand.localPosition = Vector3.zero;
        Static("Cap", Shapes.Arc(0f, 0.065f, 1f, 16), _lines, -0.01f);
    }

    public static OverheadClock? Create()
    {
        try
        {
            return new OverheadClock();
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-clock", ex, Time.unscaledTime, 30f);
            return null;
        }
    }

    private static Mesh NewMesh(string name)
    {
        var m = new Mesh { name = name };
        m.hideFlags = HideFlags.HideAndDontSave;
        return m;
    }

    private Transform Part(string name, Mesh mesh, Material? mat, float z)
    {
        var go = new GameObject(name);
        go.transform.SetParent(_scaler, false);
        go.transform.localPosition = new Vector3(0f, 0f, z);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        if (mat != null) mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go.transform;
    }

    /// <summary>A part whose shape never changes; its mesh is shared by every clock.</summary>
    private Transform Static(string name, (float[] Xy, int[] Tris) shape, Material? mat, float z)
    {
        if (!Shared.TryGetValue(name, out var mesh) || mesh == null)
        {
            mesh = NewMesh("BT_" + name);
            Fill(mesh, shape);
            Shared[name] = mesh;
        }

        return Part(name, mesh, mat, z);
    }

    /// <summary>Sets a flat XY mesh from <see cref="Shapes"/> output (UVs span the clock: 0..1 across a 1 m face).</summary>
    public static void Fill(Mesh mesh, (float[] Xy, int[] Tris) shape)
    {
        mesh.Clear();
        int n = shape.Xy.Length / 2;
        if (n == 0) return;
        var v = new Il2CppStructArray<Vector3>(n);
        var uv = new Il2CppStructArray<Vector2>(n);
        for (int i = 0; i < n; i++)
        {
            float x = shape.Xy[i * 2], y = shape.Xy[i * 2 + 1];
            v[i] = new Vector3(x, y, 0f);
            uv[i] = new Vector2(0.5f + x, 0.5f + y);
        }

        mesh.vertices = v;
        mesh.uv = uv;
        mesh.triangles = (Il2CppStructArray<int>)shape.Tris;
    }

    /// <param name="progress">0 at the pin, 1 at 12 o'clock (the burst)</param>
    /// <param name="fill">0..1, the bank against the enemy's current health (1 = the burst will kill)</param>
    public void Show(Vector3 top, float progress, float fill, float now)
    {
        if (_root == null || _dieStart >= 0f) return;
        _root.transform.position = top;
        FaceCamera();
        float size = SpellConfig.ClockSize.Value;
        float appear = Fx.EaseOutBack(Mathf.Clamp01(progress * 12f));
        // a nervous pulse in the last 15 %
        float pulse = progress > 0.85f ? 1f + 0.06f * Mathf.Abs(Mathf.Sin(now * 18f)) : 1f;
        _scaler.localScale = Vector3.one * Mathf.Max(0.01f, size * appear * pulse);
        _hand.localRotation = Quaternion.Euler(0f, 0f, -360f * progress); // clockwise as the camera sees it

        // time ring: what's left runs from the hand's angle round to 12 (empty part grows clockwise from 12)
        float t = Quantize(progress);
        if (!Mathf.Approximately(t, _shownTime))
        {
            _shownTime = t;
            Fill(_timeMesh, Shapes.Arc(0.53f, 0.6f, 1f - t, Segments));
        }

        _timeRing.localRotation = Quaternion.Euler(0f, 0f, -360f * t);

        float b = Quantize(fill);
        if (!Mathf.Approximately(b, _shownBank))
        {
            _shownBank = b;
            Fill(_bankMesh, Shapes.Arc(0f, 0.46f, b, Segments));
        }

        _band = BorrowedTimeMath.BankBand(fill);
        _alpha = Mathf.Clamp01(SpellConfig.Intensity.Value);
        Apply(_alpha);
    }

    private static float Quantize(float f) => Mathf.Round(Mathf.Clamp01(f) * Segments) / Segments;

    private void Apply(float a)
    {
        SpellMaterials.SetGlow(_face, FaceTint, FaceGlow, a);
        int b = Math.Max(0, _band);
        SpellMaterials.SetGlow(_bank, BankTint[b], BankGlow[b], a);
        SpellMaterials.SetGlow(_lines, LineTint, LineGlow, a);
        SpellMaterials.SetGlow(_rim, RimTint, RimGlow, a);
        SpellMaterials.SetGlow(_time, TimeTint, TimeGlow, a);
    }

    /// <summary>The burst: swell and fade out over 0.25 s, then gone.</summary>
    public void Pop() => Die(true);

    /// <summary>The enemy died first: fade out over 0.2 s.</summary>
    public void Vanish() => Die(false);

    private void Die(bool pop)
    {
        if (_root == null || _dieStart >= 0f) return;
        _dieStart = Time.time;
        _pop = pop;
        if (pop)
        {
            _hand.localRotation = Quaternion.identity;
            _timeMesh.Clear();
        }

        Dying.Add(this);
    }

    /// <summary>Every frame: animates the popping and fading clocks and destroys them when done.</summary>
    public static void TickDying(float now)
    {
        for (int i = Dying.Count - 1; i >= 0; i--)
        {
            var c = Dying[i];
            float t = (now - c._dieStart) / (c._pop ? 0.25f : 0.2f);
            if (t >= 1f || c._root == null)
            {
                c.Destroy();
                Dying.RemoveAt(i);
                continue;
            }

            if (c._pop) c._scaler.localScale = Vector3.one * SpellConfig.ClockSize.Value * (1f + 0.5f * t);
            c.FaceCamera();
            c.Apply(c._alpha * (1f - t));
        }
    }

    private void FaceCamera()
    {
        var cam = Camera.main;
        if (cam != null) _root.transform.rotation = cam.transform.rotation;
    }

    private void Destroy()
    {
        if (_root != null) UObject.Destroy(_root);
        if (_bankMesh != null) UObject.Destroy(_bankMesh);
        if (_timeMesh != null) UObject.Destroy(_timeMesh);
        foreach (var m in new[] { _face, _bank, _lines, _rim, _time })
            if (m != null)
                UObject.Destroy(m);
    }
}
