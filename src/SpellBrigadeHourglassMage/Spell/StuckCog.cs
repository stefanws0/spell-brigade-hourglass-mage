namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// The cog stuck in a wounded enemy (Temporal Wound): Stefan's Meshy cog, its hole filled with the cast element's
/// field, parented under the enemy's visualsRoot about 60 % up its body and a little towards the camera, facing the
/// camera with a slight tilt. While it records it spins BACKWARDS (-120°/s empty, -600°/s full), grows 1.0 -> 1.6x
/// and its field brightens; every recorded hit pulses it +6 % for 80 ms. At the pop it flies up 1.2 m in a 0.45 s arc,
/// spinning forwards, and shrinks away. Nothing else is drawn on the enemy.
/// </summary>
internal sealed class StuckCog
{
    private static readonly List<StuckCog> Popping = new();

    private readonly GameObject _root;
    private readonly Transform _face, _spin;
    private readonly Material? _field, _overlay, _hot, _halo;
    private readonly GameObject? _haloGo;
    private readonly ElementColors _look;
    private float _angle, _hitAt = -10f, _born;
    private float _popAt = -1f;
    private Vector3 _popFrom;
    private float _popScale;

    private StuckCog(Transform? parent, Vector3 worldPos, ElementColors look)
    {
        _look = look;
        _born = Time.time;
        _root = new GameObject("HourglassMage_StuckCog");
        if (parent != null) _root.transform.SetParent(parent, true);
        _root.transform.position = worldPos;
        _face = new GameObject("Face").transform;
        _face.SetParent(_root.transform, false);
        _spin = new GameObject("Spin").transform;
        _spin.SetParent(_face, false);
        var meshy = FrameMeshes.Get(FrameMeshes.CogName);
        float hole = meshy != null ? FrameMeshes.CogHole : 0.3f;
        if (meshy != null) MeshBuild.Part(_spin, "Body", meshy, FrameMeshes.Material(FrameMeshes.CogName), Vector3.zero);
        var field = MeshBuild.New("HourglassMage_StuckCogField");
        MeshBuild.Swirl(field, Solids.Swirl(0f, hole, 1f, 0f, 32, 3));
        _field = Field.Create("StuckCogField", 3001);
        MeshBuild.Part(_spin, "Field", field, _field, new Vector3(0f, 0f, -0.01f));
        _overlay = Field.Overlay("StuckCogSwirl", 3002);
        if (_overlay != null) MeshBuild.Part(_spin, "FieldSwirl", field, _overlay, new Vector3(0f, 0f, -0.02f));
        // the "about to pop" halo: a soft disc in the element's colour, 1.4x the cog, behind it (hidden until 70 %)
        _halo = SpellMaterials.Halo("StuckCogHalo", Color.black, 2995);
        _haloGo = Fx.Primitive(PrimitiveType.Quad, "Halo", _face, _halo);
        _haloGo.transform.localPosition = new Vector3(0f, 0f, 0.05f);
        _haloGo.transform.localScale = new Vector3(2.8f, 2.8f, 1f);
        _haloGo.SetActive(false);
        _hot = SpellMaterials.Halo("StuckCogHot", Color.white, 3004);
        var hot = Fx.Primitive(PrimitiveType.Quad, "Hot", _spin, _hot);
        hot.transform.localPosition = new Vector3(0f, 0f, -0.03f);
        hot.transform.localScale = new Vector3(hole * 1.4f, hole * 1.4f, 1f);
        Update(0f, Time.time, 0f);
    }

    public static StuckCog? Create(Transform? parent, Vector3 worldPos, ElementColors look)
    {
        try
        {
            return new StuckCog(parent, worldPos, look);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-stuckcog", ex, Time.unscaledTime, 30f);
            return null;
        }
    }

    public Vector3 Position => _root != null ? _root.transform.position : Vector3.zero;

    /// <summary>A recorded hit: +6 % for 80 ms.</summary>
    public void Hit() => _hitAt = Time.time;

    /// <summary>The cog's radius now (it grows with the fill), for keeping its bottom above the enemy.</summary>
    public float Radius => _face != null ? _face.localScale.x : SpellConfig.StuckSizeMin.Value / 2f;

    /// <summary>Every frame while it records: <paramref name="fill"/> 0..1 of the way to fully grown; <paramref name="at"/> where it floats.</summary>
    public void Update(float fill, float now, float dt, Vector3? at = null)
    {
        if (_root == null || _popAt >= 0f) return;
        if (at is { } p) _root.transform.position = p;
        Face();
        _angle = (_angle + WoundMath.SpinFor(fill) * dt) % 360f;
        _spin.localRotation = Quaternion.Euler(0f, 0f, -_angle); // backwards as the camera sees it
        // 0.5 m fresh -> 1.0 m at the most ticks (Visual.StuckSizeMin/Max), pulsing on each tick
        float s = WoundMath.Size(fill, SpellConfig.StuckSizeMin.Value, SpellConfig.StuckSizeMax.Value) / 2f * WoundMath.Pulse(now - _hitAt) * WoundMath.Squash(now - _born);
        _face.localScale = new Vector3(s, s, s);
        float k = SpellConfig.Intensity.Value, glow = WoundMath.Emission(fill);
        var b = _look.Base;
        Field.Set(_field, (b.R, b.G, b.B), glow, k);
        Field.SetSwirl(_overlay, _look.Swirl1.Normalized(), _look.Swirl2.Normalized(0.7f), 1f, k * 0.5f);
        var h = _look.Hot; // 30 % towards white: the field keeps its saturation
        float ha = k * (0.08f + 0.22f * Mathf.Clamp01(fill));
        SpellMaterials.SetColor(_hot, new Color(h.R * ha, h.G * ha, h.B * ha, ha));
        float halo = WoundMath.Halo(fill, now) * k;
        if (_haloGo != null)
        {
            _haloGo.SetActive(halo > 0.01f);
            var c = _look.Base;
            if (halo > 0.01f) SpellMaterials.SetColor(_halo, new Color(c.R * halo, c.G * halo, c.B * halo, halo));
        }
    }

    /// <summary>Moves the cog to a new enemy (Overkill: the wound jumps).</summary>
    public void Reparent(Transform? parent, Vector3 worldPos)
    {
        if (_root == null) return;
        _root.transform.SetParent(parent, true);
        _root.transform.position = worldPos;
        _born = Time.time; // a little squash on arrival
    }

    /// <summary>The pop: detach, fly up 1.2 m in a 0.45 s arc spinning forwards, shrink away, then gone.</summary>
    public void Pop()
    {
        if (_root == null || _popAt >= 0f) return;
        _popAt = Time.time;
        _root.transform.SetParent(null, true);
        _popFrom = _root.transform.position;
        _popScale = _face.localScale.x;
        Popping.Add(this);
    }

    /// <summary>The enemy and its cog are just gone (no pop).</summary>
    public void Vanish()
    {
        if (_root != null) UObject.Destroy(_root);
    }

    public static void TickPopping(float now)
    {
        for (int i = Popping.Count - 1; i >= 0; i--)
        {
            var c = Popping[i];
            float age = now - c._popAt;
            if (c._root == null || age >= WoundMath.PopTime)
            {
                if (c._root != null) UObject.Destroy(c._root);
                Popping.RemoveAt(i);
                continue;
            }

            var (up, side, alpha) = WoundMath.Pop(age);
            c.Face();
            c._root.transform.position = c._popFrom + Vector3.up * up + c._face.right * side;
            c._angle = (c._angle + 900f * Time.deltaTime) % 360f; // forwards now
            c._spin.localRotation = Quaternion.Euler(0f, 0f, -c._angle);
            float s = c._popScale * Mathf.Max(0.05f, alpha);
            c._face.localScale = new Vector3(s, s, s);
        }
    }

    public static void DestroyAll()
    {
        foreach (var c in Popping)
            if (c._root != null)
                UObject.Destroy(c._root);
        Popping.Clear();
    }

    /// <summary>Faces the camera (yaw), tilted about 25° towards it.</summary>
    private void Face()
    {
        var cam = Camera.main;
        if (cam == null) return;
        var e = cam.transform.eulerAngles;
        float pitch = e.x > 180f ? e.x - 360f : e.x;
        _face.rotation = Quaternion.Euler(Mathf.Clamp(pitch, 0f, 89f) - 25f, e.y, 0f);
    }
}
