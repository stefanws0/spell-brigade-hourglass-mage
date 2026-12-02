namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// The cog stuck in a wounded enemy (Temporal Wound): 0.9.17 the same cog as the thrown one (<see cref="CogVisual"/>:
/// the painted body, the vanilla Sawblade core and rim swirl, the tooth-tip edge, the Sawblade's sparks), floating
/// CogGap above the enemy's model and lying flat like a halo (0.8.5). While it records it spins BACKWARDS (-120°/s
/// empty, -600°/s full) and grows 0.5 -> 1.0 m; every recorded hit pulses it +6 % for 80 ms; from 70 % a soft halo in
/// the element's colour lies under it. At the pop it flies up 1.2 m in a 0.45 s arc, spinning forwards, and shrinks away.
/// </summary>
internal sealed class StuckCog
{
    private static readonly List<StuckCog> Popping = new();

    private readonly GameObject _root;
    private readonly Transform _face;
    private readonly CogVisual _cog;
    private readonly Material? _halo;
    private readonly GameObject? _haloGo, _sparks;
    private readonly ElementColors _look;
    private float _angle, _hitAt = -10f, _born, _sparkRadius;
    private float _popAt = -1f;
    private Vector3 _popFrom;
    private float _popScale;

    /// <summary>Half the cog's thickness at radius 1 (its mesh's depth), for keeping its underside above the enemy.</summary>
    private readonly float _halfDepth;

    private StuckCog(Transform? parent, Vector3 worldPos, ElementType element, ElementColors look)
    {
        _look = look;
        _born = Time.time;
        _root = new GameObject("HourglassMage_StuckCog");
        if (parent != null) _root.transform.SetParent(parent, true);
        _root.transform.position = worldPos;
        _face = new GameObject("Face").transform;
        _face.SetParent(_root.transform, false);
        _cog = new CogVisual(_face, "Cog");
        _cog.SetElement(element, look);
        _halfDepth = _cog.HalfDepth;
        // the "about to pop" halo: a soft disc in the element's colour, 1.4x the cog, lying flat just under it (hidden until 70 %)
        _halo = SpellMaterials.Halo("StuckCogHalo", Color.black, 2995);
        _haloGo = Fx.Primitive(PrimitiveType.Quad, "Halo", _face, _halo);
        _haloGo.transform.localPosition = new Vector3(0f, 0f, 0.05f);
        _haloGo.transform.localScale = new Vector3(2.8f, 2.8f, 1f);
        _haloGo.SetActive(false);
        // the thrown cog's sparks off the teeth (on the unscaled root: they are sized in world units)
        _sparkRadius = SpellConfig.StuckSizeMin.Value / 2f;
        _sparks = BoltTrail.CogSparks(_root.transform, element, look, _sparkRadius, mirrored: false);
        Update(0f, Time.time, 0f);
    }

    public static StuckCog? Create(Transform? parent, Vector3 worldPos, ElementType element, ElementColors look)
    {
        try
        {
            return new StuckCog(parent, worldPos, element, look);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-stuckcog", ex, Time.unscaledTime, 30f);
            return null;
        }
    }

    public Vector3 Position => _root != null ? _root.transform.position : Vector3.zero;

    /// <summary>0.9.17: the cog's centre in the world (the self-test's close-up aims at it).</summary>
    public Vector3 Centre => _cog.Root != null ? _cog.Root.position : Position;

    /// <summary>0.9.18 spin check: the shared visual, its sparks.</summary>
    public CogVisual Visual => _cog;

    public GameObject? SparksObject => _sparks;

    /// <summary>A recorded hit: +6 % for 80 ms.</summary>
    public void Hit() => _hitAt = Time.time;

    /// <summary>The cog's radius now (it grows with the fill), for keeping its bottom above the enemy.</summary>
    public float Radius => _face != null ? _face.localScale.x : SpellConfig.StuckSizeMin.Value / 2f;

    /// <summary>Half its thickness now (0.8.5: it lies flat, so this is what sits between its centre and the gap).</summary>
    public float HalfThickness => Radius * _halfDepth;

    /// <summary>Half the thickness of a fresh cog (for where it first appears).</summary>
    public static float FreshHalfThickness => SpellConfig.StuckSizeMin.Value / 2f * 0.06f;

    /// <summary>Every frame while it records: <paramref name="fill"/> 0..1 of the way to fully grown; <paramref name="at"/> where it floats.</summary>
    public void Update(float fill, float now, float dt, Vector3? at = null)
    {
        if (_root == null || _popAt >= 0f) return;
        if (at is { } p) _root.transform.position = p;
        Face();
        _angle = (_angle + WoundMath.SpinFor(fill) * VisualSelfTest.SpinScale * dt) % 360f;
        // 0.5 m fresh -> 1.0 m at the most ticks (Visual.StuckSizeMin/Max), pulsing on each tick
        float s = WoundMath.Size(fill, SpellConfig.StuckSizeMin.Value, SpellConfig.StuckSizeMax.Value) / 2f * WoundMath.Pulse(now - _hitAt) * WoundMath.Squash(now - _born);
        _face.localScale = new Vector3(s, s, s);
        float k = SpellConfig.Intensity.Value;
        _cog.Tick(fill, now, _angle, k);
        BoltTrail.FollowSpin(_sparks, _cog.Spin); // the sparks turn with the cog
        if (_sparks != null && Mathf.Abs(s - _sparkRadius) > 0.03f)
        {
            _sparkRadius = s;
            BoltTrail.FitSparks(_sparks, s);
        }

        float halo = WoundMath.Halo(fill, now) * k;
        if (_haloGo != null)
        {
            _haloGo.SetActive(halo > 0.01f && !VisualSelfTest.HideHalos);
            var c = _look.Halo; // 0.9.3: the element's halo colour (DarkDouble: its deep purple rim, not the near-black core)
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
        if (_sparks != null) _sparks.SetActive(false);
        Popping.Add(this);
    }

    /// <summary>The enemy and its cog are just gone (no pop).</summary>
    public void Vanish()
    {
        _cog.Destroy();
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
                c.Vanish();
                Popping.RemoveAt(i);
                continue;
            }

            var (up, side, alpha) = WoundMath.Pop(age);
            c.Face();
            c._root.transform.position = c._popFrom + Vector3.up * up + c._face.right * side;
            c._angle = (c._angle + 900f * Time.deltaTime) % 360f; // forwards now
            c._cog.Tick(1f, now, c._angle);
            float s = c._popScale * Mathf.Max(0.05f, alpha);
            c._face.localScale = new Vector3(s, s, s);
        }
    }

    public static void DestroyAll()
    {
        foreach (var c in Popping) c.Vanish();
        Popping.Clear();
    }

    /// <summary>
    /// 0.8.5 (Stefan): lies FLAT like a halo, its face up (the quad's front, local -Z, points to the sky) and spinning
    /// about the vertical; only its yaw follows the camera, so the pop's sideways arc stays screen-right.
    /// </summary>
    private void Face() => _face.rotation = Quaternion.Euler(90f, CameraYaw(), 0f);

    private static int _yawFrame = -1;
    private static float _yaw;

    /// <summary>0.9.32 (perf): the camera's yaw, read once a frame (not once per cog).</summary>
    public static float CameraYaw()
    {
        int f = Time.frameCount;
        if (f == _yawFrame) return _yaw;
        _yawFrame = f;
        var cam = Camera.main;
        _yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
        return _yaw;
    }
}
