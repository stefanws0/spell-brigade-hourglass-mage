namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// The marker above a clocked enemy: a simple, chunky clock face in the game's flat yellow spell style, turned towards
/// the camera and drawn in code (no textures). Back to front: a dark outline rim, a cream face, a yellow pie that fills
/// with the bank (full = the burst will kill), 12 dark ticks (bigger at 12, 3, 6 and 9), one dark minute hand that
/// sweeps clockwise from 12 round to 12 as the clock runs out (12 = burst), and a yellow-centred cap.
/// At the burst it swells and fades; when its enemy dies first it just fades.
/// </summary>
internal sealed class OverheadClock
{
    public static readonly Color Yellow = new(1f, 0.82f, 0.18f, 1f);
    private static readonly Color BankYellow = new(1f, 0.76f, 0.16f, 1f);
    private static readonly Color Face = new(1f, 0.95f, 0.78f, 1f);
    private static readonly Color Dark = new(0.17f, 0.11f, 0.06f, 1f);
    private const int Segments = 48;
    private static readonly List<OverheadClock> Dying = new();

    private readonly GameObject _root;
    private readonly Transform _scaler, _hand;
    private readonly Material? _rim, _face, _bank, _dark, _capDot;
    private readonly Mesh _bankMesh;
    private float _shownBank = -1f;
    private float _dieStart = -1f;
    private bool _pop;
    private float _alpha = 1f;

    private OverheadClock()
    {
        _root = new GameObject("HourglassMage_BorrowedTimeClock");
        _scaler = new GameObject("Scale").transform;
        _scaler.SetParent(_root.transform, false);

        _rim = Fx.TexturedMaterial("HourglassMage_BT_Rim", null, Dark, 3100);
        Static("Rim", Shapes.Arc(0f, 0.5f, 1f, Segments), _rim, 0.05f);
        _face = Fx.TexturedMaterial("HourglassMage_BT_Face", null, Face, 3101);
        Static("Face", Shapes.Arc(0f, 0.43f, 1f, Segments), _face, 0.04f);
        _bankMesh = NewMesh("BT_Bank");
        _bank = Fx.TexturedMaterial("HourglassMage_BT_Bank", null, BankYellow, 3102);
        Part("Bank", _bankMesh, _bank, 0.03f);
        _dark = Fx.TexturedMaterial("HourglassMage_BT_Marks", null, Dark, 3103);
        Static("Ticks", Shapes.Ticks(12, 0.41f, 0.07f, 0.04f, 0.13f, 0.075f, 3), _dark, 0.02f);
        _hand = new GameObject("HandPivot").transform;
        _hand.SetParent(_scaler, false);
        var hand = Static("Hand", Shapes.Hand(0.075f, 0.34f, 0.06f), _dark, 0f);
        hand.SetParent(_hand, false);
        hand.localPosition = new Vector3(0f, 0f, 0.01f);
        Static("Cap", Shapes.Arc(0f, 0.065f, 1f, 16), _dark, 0f);
        _capDot = Fx.TexturedMaterial("HourglassMage_BT_CapDot", null, Yellow, 3104);
        Static("CapDot", Shapes.Arc(0f, 0.03f, 1f, 12), _capDot, -0.01f);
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
        FaceCamera();
        float size = SpellConfig.ClockSize.Value;
        float appear = Fx.EaseOutBack(Mathf.Clamp01(progress * 12f));
        // a nervous pulse in the last 15 %
        float pulse = progress > 0.85f ? 1f + 0.06f * Mathf.Abs(Mathf.Sin(now * 18f)) : 1f;
        _scaler.localScale = Vector3.one * Mathf.Max(0.01f, size * appear * pulse);
        _hand.localRotation = Quaternion.Euler(0f, 0f, -360f * progress); // clockwise as the camera sees it
        SetArc(_bankMesh, ref _shownBank, 0f, 0.43f, fill);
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
        Fx.SetColor(_rim, new Color(Dark.r, Dark.g, Dark.b, a));
        Fx.SetColor(_face, new Color(Face.r, Face.g, Face.b, a));
        Fx.SetColor(_bank, new Color(BankYellow.r, BankYellow.g, BankYellow.b, 0.9f * a));
        Fx.SetColor(_dark, new Color(Dark.r, Dark.g, Dark.b, a));
        Fx.SetColor(_capDot, new Color(Yellow.r, Yellow.g, Yellow.b, a));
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
        if (pop) _hand.localRotation = Quaternion.identity;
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
        foreach (var m in new[] { _rim, _face, _bank, _dark, _capDot })
            if (m != null)
                UObject.Destroy(m);
    }
}
