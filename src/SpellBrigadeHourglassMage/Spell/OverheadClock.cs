namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// The clock above a clocked enemy, in the game's solid, painted look (no glow), turned towards the camera.
/// The time is the game's own radial progress ring (Bell's ProgressCircle texture, in cream): full at the pin and
/// draining clockwise from 12, empty at the burst. Inside it a small solid face: a cream disc with a thin dark edge,
/// the bank as a solid pie from 12 (bank / the enemy's current health; gold, orange above 60 %, red when the burst
/// will kill), 12 dark ticks (bigger at 12, 3, 6 and 9) and one dark hand turning to 12 with a gold cap.
/// At the burst it swells and fades; when its enemy dies first it just fades.
/// </summary>
internal sealed class OverheadClock
{
    public static readonly Color Yellow = new(1f, 0.82f, 0.18f, 1f);
    private static readonly Color Edge = new(0.17f, 0.11f, 0.06f, 1f);
    private static readonly Color FaceCol = new(1f, 0.95f, 0.8f, 1f);
    private static readonly Color Dark = new(0.17f, 0.11f, 0.06f, 1f);
    private static readonly Color RingCol = new(1f, 0.96f, 0.82f, 1f);
    private static readonly Color[] Bank =
    {
        new(0.98f, 0.74f, 0.15f, 1f), // gold
        new(1f, 0.52f, 0.1f, 1f), // orange, above 60 %
        new(0.9f, 0.18f, 0.12f, 1f), // red, the burst will kill
    };

    // radii (1 = the clock's size): face and edge inside the time ring
    private const float FaceR = 0.36f, EdgeR = 0.4f, RingIn = 0.42f, RingOut = 0.62f;

    // the ring texture's ring sits at uv radius 0.30..0.46 (of 0.5): map RingOut onto 0.46
    private const float RingUvScale = 0.46f / RingOut;

    private const int Segments = 48;
    private static readonly List<OverheadClock> Dying = new();
    private static readonly Dictionary<string, Mesh> Shared = new();

    private readonly GameObject _root;
    private readonly Transform _scaler, _hand, _timeRing;
    private readonly Material? _edge, _face, _bank, _dark, _ring, _cap;
    private readonly Mesh _bankMesh, _ringMesh;
    private float _shownBank = -1f, _shownRing = -1f;
    private int _band = -1;
    private float _dieStart = -1f;
    private bool _pop;
    private float _alpha = 1f;

    private OverheadClock()
    {
        _root = new GameObject("HourglassMage_BorrowedTimeClock");
        _scaler = new GameObject("Scale").transform;
        _scaler.SetParent(_root.transform, false);

        _ringMesh = NewMesh("BT_Ring");
        var ringTex = SpellMaterials.GameTexture(SpellMaterials.ProgressRingTexture);
        _ring = Fx.TexturedMaterial("HourglassMage_BT_TimeRing", ringTex, RingCol, 3100);
        _timeRing = Part("TimeRing", _ringMesh, _ring, 0.05f);
        _edge = Fx.TexturedMaterial("HourglassMage_BT_Edge", null, Edge, 3101);
        Static("Edge", Shapes.Arc(0f, EdgeR, 1f, Segments), _edge, 0.04f);
        _face = Fx.TexturedMaterial("HourglassMage_BT_Face", null, FaceCol, 3102);
        Static("Face", Shapes.Arc(0f, FaceR, 1f, Segments), _face, 0.03f);
        _bankMesh = NewMesh("BT_Bank");
        _bank = Fx.TexturedMaterial("HourglassMage_BT_Bank", null, Bank[0], 3103);
        Part("Bank", _bankMesh, _bank, 0.02f);
        _dark = Fx.TexturedMaterial("HourglassMage_BT_Marks", null, Dark, 3104);
        Static("Ticks", Shapes.Ticks(12, 0.34f, 0.06f, 0.035f, 0.11f, 0.065f, 3), _dark, 0.01f);
        _hand = new GameObject("HandPivot").transform;
        _hand.SetParent(_scaler, false);
        var hand = Static("Hand", Shapes.Hand(0.065f, 0.29f, 0.05f), _dark, 0f);
        hand.SetParent(_hand, false);
        hand.localPosition = Vector3.zero;
        Static("Cap", Shapes.Arc(0f, 0.055f, 1f, 16), _dark, -0.01f);
        _cap = Fx.TexturedMaterial("HourglassMage_BT_CapDot", null, Yellow, 3105);
        Static("CapDot", Shapes.Arc(0f, 0.025f, 1f, 12), _cap, -0.02f);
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

    /// <summary>Sets a flat XY mesh from <see cref="Shapes"/> output; UV = 0.5 + position x <paramref name="uvScale"/>.</summary>
    public static void Fill(Mesh mesh, (float[] Xy, int[] Tris) shape, float uvScale = 1f)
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
            uv[i] = new Vector2(0.5f + x * uvScale, 0.5f + y * uvScale);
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

        // time ring: what's left runs from the hand's angle round to 12 (the empty part grows clockwise from 12).
        // The arc is drawn from 12 and turned, so its UVs turn with it; the ring texture is round, so that's invisible.
        float t = Quantize(progress);
        if (!Mathf.Approximately(t, _shownRing))
        {
            _shownRing = t;
            Fill(_ringMesh, Shapes.Arc(RingIn, RingOut, 1f - t, Segments), RingUvScale);
        }

        _timeRing.localRotation = Quaternion.Euler(0f, 0f, -360f * t);

        float b = Quantize(fill);
        if (!Mathf.Approximately(b, _shownBank))
        {
            _shownBank = b;
            Fill(_bankMesh, Shapes.Arc(0f, FaceR, b, Segments));
        }

        _band = BorrowedTimeMath.BankBand(fill);
        _alpha = Mathf.Clamp01(SpellConfig.Intensity.Value);
        Apply(_alpha);
    }

    private static float Quantize(float f) => Mathf.Round(Mathf.Clamp01(f) * Segments) / Segments;

    private static Color A(Color c, float a) => new(c.r, c.g, c.b, c.a * a);

    private void Apply(float a)
    {
        Fx.SetColor(_ring, A(RingCol, a));
        Fx.SetColor(_edge, A(Edge, a));
        Fx.SetColor(_face, A(FaceCol, a));
        Fx.SetColor(_bank, A(Bank[Math.Max(0, _band)], a));
        Fx.SetColor(_dark, A(Dark, a));
        Fx.SetColor(_cap, A(Yellow, a));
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
            _ringMesh.Clear();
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
        if (_ringMesh != null) UObject.Destroy(_ringMesh);
        foreach (var m in new[] { _edge, _face, _bank, _dark, _ring, _cap })
            if (m != null)
                UObject.Destroy(m);
    }
}
