namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// The marker above a clocked enemy: a plain, flat yellow clock timer in the style of the game's own UI fills,
/// turned towards the camera and drawn in code. Back to front: a 45 % dark disc (readable on any ground), a yellow ring that sweeps clockwise from 12 back round to 12 as the clock runs down (full ring = burst),
/// a paler yellow pie inside it that fills with the bank (full = the burst will kill), and a small white notch at 12.
/// At the burst it swells and fades; when its enemy dies first it just fades.
/// </summary>
internal sealed class OverheadClock
{
    public static readonly Color Yellow = new(1f, 0.82f, 0.18f, 1f);
    private static readonly Color BankYellow = new(1f, 0.9f, 0.47f, 1f);
    private static readonly Color Dark = new(0.08f, 0.06f, 0.1f, 1f);
    private const int Segments = 48;
    private static readonly List<OverheadClock> Dying = new();

    private readonly GameObject _root;
    private readonly Transform _scaler;
    private readonly Material? _back, _ring, _bank, _notch;
    private readonly Mesh _ringMesh, _bankMesh;
    private float _shownRing = -1f, _shownBank = -1f;
    private float _dieStart = -1f;
    private bool _pop;
    private float _alpha = 1f;

    private OverheadClock()
    {
        _root = new GameObject("HourglassMage_BorrowedTimeClock");
        _scaler = new GameObject("Scale").transform;
        _scaler.SetParent(_root.transform, false);

        _back = Fx.TexturedMaterial("HourglassMage_BT_Back", null, Dark, 3100);
        Static("Back", Shapes.Arc(0f, 0.5f, 1f, Segments), _back, 0.03f);
        _ringMesh = NewMesh("BT_Ring");
        _ring = Fx.TexturedMaterial("HourglassMage_BT_Ring", null, Yellow, 3102);
        Part("Ring", _ringMesh, _ring, 0.01f);
        _bankMesh = NewMesh("BT_Bank");
        _bank = Fx.TexturedMaterial("HourglassMage_BT_Bank", null, Yellow, 3101);
        Part("Bank", _bankMesh, _bank, 0.02f);
        _notch = Fx.TexturedMaterial("HourglassMage_BT_Notch", null, Color.white, 3103);
        var notch = Static("Notch", Shapes.Arc(0f, 0.5f, 1f, 12), _notch, 0f);
        notch.localScale = new Vector3(0.09f, 0.09f, 1f);
        notch.localPosition = new Vector3(0f, 0.44f, 0f);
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

    private static readonly Dictionary<string, Mesh> Shared = new();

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

    /// <summary>Sets a flat XY mesh from <see cref="Shapes"/> output.</summary>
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
    /// <param name="fill">0..1, the bank against the enemy's remaining health</param>
    public void Show(Vector3 top, float progress, float fill, float now)
    {
        if (_root == null || _dieStart >= 0f) return;
        _root.transform.position = top;
        Face();
        float size = SpellConfig.ClockSize.Value;
        float appear = Fx.EaseOutBack(Mathf.Clamp01(progress * 12f));
        // a nervous pulse in the last 15 %
        float pulse = progress > 0.85f ? 1f + 0.06f * Mathf.Abs(Mathf.Sin(now * 18f)) : 1f;
        _scaler.localScale = Vector3.one * Mathf.Max(0.01f, size * appear * pulse);
        SetArc(_ringMesh, ref _shownRing, 0.36f, 0.48f, progress);
        SetArc(_bankMesh, ref _shownBank, 0f, 0.3f, fill);
        _alpha = Mathf.Clamp01(SpellConfig.Intensity.Value);
        Apply(_alpha);
    }

    private static void SetArc(Mesh mesh, ref float shown, float inner, float outer, float fraction)
    {
        float q = Mathf.Round(Mathf.Clamp01(fraction) * Segments) / Segments;
        if (Mathf.Approximately(q, shown)) return;
        shown = q;
        Fill(mesh, Shapes.Arc(inner, outer, q, Segments));
    }

    private void Apply(float a)
    {
        Fx.SetColor(_back, new Color(Dark.r, Dark.g, Dark.b, 0.45f * a));
        Fx.SetColor(_ring, new Color(Yellow.r, Yellow.g, Yellow.b, a));
        Fx.SetColor(_bank, new Color(BankYellow.r, BankYellow.g, BankYellow.b, 0.65f * a));
        Fx.SetColor(_notch, new Color(1f, 1f, 1f, 0.9f * a));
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
            SetArc(_ringMesh, ref _shownRing, 0.36f, 0.48f, 1f);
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
            c.Face();
            c.Apply(c._alpha * (1f - t));
        }
    }

    private void Face()
    {
        var cam = Camera.main;
        if (cam != null) _root.transform.rotation = cam.transform.rotation;
    }

    private void Destroy()
    {
        if (_root != null) UObject.Destroy(_root);
        if (_ringMesh != null) UObject.Destroy(_ringMesh);
        if (_bankMesh != null) UObject.Destroy(_bankMesh);
        foreach (var m in new[] { _back, _ring, _bank, _notch })
            if (m != null)
                UObject.Destroy(m);
    }
}
