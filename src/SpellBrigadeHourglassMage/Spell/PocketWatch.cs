namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// The marker above a clocked enemy (Stefan's pick): a small pocket watch built the vanilla way, a SOLID painted frame
/// with a swirling magic FIELD inside and small extras.
///  * Frame: Stefan's Meshy watch case (<see cref="FrameMeshes"/>; code-built rim, crown and studs as the fallback) in
///    the Sawblade's lit painted shader, its bright edges glowing gold through an emission map like the Sawblade's.
///  * Face: a dark backing disc at 35 % so the ground shows a little, and on it the field (<see cref="Field"/>): a pie
///    of the TIME LEFT draining clockwise behind the hand, its swirl turning 220°/s, coloured by the bank against the
///    enemy's current health (gold → orange at 50 % → red when the burst will kill).
///    The pie is the Dice's glowing face with the Sawblade's swirl scrolling over it, and its last 10° before the hand
///    fade out in three steps so the edge is soft.
///  * A thick solid painted hand from the centre to 0.75 of the face and a hub, and a faint Orb-style additive halo
///    (about 30-40 %, 1.9x the case) behind it all so it stands off the grass.
///  * Pops in (0 → 1.1 → 1 in 0.2 s) with a puff of gold sparks and a tick; jumps 8 % for 80 ms and flashes the field on
///    each banked hit; once lethal it wobbles ±2° at 12 Hz and ticks faster. At the burst a glowing crack runs down the
///    case, then it splits in two with a few shards, the gear springs up and out spinning, and the field flashes and is gone.
/// Faces the camera on yaw only, with a slight tilt.
/// </summary>
internal sealed class PocketWatch
{
    private static readonly List<PocketWatch> Dying = new();
    private static Mesh? _backMesh, _handMesh, _hubMesh;
    private static List<Mesh>? _codeFrame;
    private static Mesh? _halfL, _halfR, _gearMesh, _shardMesh;

    // the crack down the case at the burst, as segments in case radii (12 o'clock to 6, zigzag)
    private static readonly (float X0, float Y0, float X1, float Y1)[] CrackPath =
        { (0.02f, 0.95f, 0.14f, 0.40f), (0.14f, 0.40f, -0.10f, -0.15f), (-0.10f, -0.15f, 0.06f, -0.95f) };

    private readonly GameObject _root;
    private readonly Transform _billboard, _scaler, _wobble, _hand, _frame;
    private readonly Mesh _fieldMesh;
    private readonly Mesh[] _edgeMesh = new Mesh[3];
    private readonly Material?[] _edge = new Material?[3];
    private readonly Material? _field, _overlay, _back, _halo, _hot;
    private readonly Transform _hotT;
    private readonly ParticleSystem? _sparks;
    private readonly float _faceR;
    private readonly float _born;
    private float _hitAt = -10f, _nextTick;
    private (float R, float G, float B) _color = (1f, 0.82f, 0.3f);
    private readonly ElementColors _look;
    private bool _lethal;

    // burst state
    private float _burstAt = -1f;
    private Transform? _left, _right, _gear, _crack;
    private readonly List<(Transform T, Vector3 From, Vector3 V, float Spin)> _shards = new();
    private Material? _crackMat;
    private bool _split;
    private bool _gone;

    private PocketWatch(ElementColors look)
    {
        _look = look;
        _born = Time.time;
        _root = new GameObject("HourglassMage_PocketWatch");
        _billboard = Child(_root.transform, "Billboard");
        _scaler = Child(_billboard, "Scale");
        _wobble = Child(_scaler, "Wobble");

        // frame: the Meshy case, else the code-built one
        _frame = Child(_wobble, "Frame");
        var meshy = FrameMeshes.Get(FrameMeshes.WatchName);
        var paint = FrameMeshes.Material(FrameMeshes.WatchName);
        if (meshy != null)
        {
            MeshBuild.Part(_frame, "Case", meshy, paint, Vector3.zero);
            _faceR = FrameMeshes.WatchFace;
        }
        else
        {
            _codeFrame ??= BuildCodeFrame();
            foreach (var m in _codeFrame) MeshBuild.Part(_frame, "Case", m, paint, Vector3.zero);
            _faceR = 0.88f;
        }

        // backing disc + field + hand + hub (in front of the face: -Z is the camera side)
        // everything on the face sits just in front of the Meshy case's own face (its z), or mid-depth in the code ring
        float fz = FrameMeshes.FaceZ(FrameMeshes.WatchName);
        _back = Fx.TexturedMaterial("HourglassMage_WatchBack", null, new Color(0.20f, 0.14f, 0.10f, 0.85f), 3000); // the drained part reads dark (0.7.20 review)
        _backMesh ??= Disc(_faceR);
        MeshBuild.Part(_wobble, "Back", _backMesh, _back, new Vector3(0f, 0f, fz - 0.005f));
        _fieldMesh = MeshBuild.New("HourglassMage_WatchField");
        _field = Field.Create("WatchField", 3001);
        MeshBuild.Part(_wobble, "Field", _fieldMesh, _field, new Vector3(0f, 0f, fz - 0.012f));
        _overlay = Field.Overlay("WatchFieldSwirl", 3002);
        if (_overlay != null) MeshBuild.Part(_wobble, "FieldSwirl", _fieldMesh, _overlay, new Vector3(0f, 0f, fz - 0.016f));
        // the soft edge along the hand: three thin see-through wedges, fading towards the hand
        for (int i = 0; i < 3; i++)
        {
            _edgeMesh[i] = MeshBuild.New("HourglassMage_WatchEdge" + i);
            _edge[i] = Fx.TexturedMaterial("HourglassMage_WatchEdge" + i, null, Color.white, 3003);
            MeshBuild.Part(_wobble, "Edge" + i, _edgeMesh[i], _edge[i], new Vector3(0f, 0f, fz - 0.014f));
        }

        // the field's hot centre: a soft additive glow (the Orb's own halo texture) in the middle of the face, so the
        // field runs from near-white in the middle to the saturated colour at the edge like a vanilla core, not a flat fill
        _hot = SpellMaterials.Halo("WatchHot", Color.white, 3004);
        var hot = Fx.Primitive(PrimitiveType.Quad, "Hot", _wobble, _hot);
        hot.transform.localPosition = new Vector3(0f, 0f, fz - 0.02f);
        hot.transform.localScale = new Vector3(_faceR * 1.1f, _faceR * 1.1f, 1f); // the glow's visible core: the inner ~55 %
        _hotT = hot.transform;

        // a faint Orb-style halo behind the watch (the Orb's own additive orb_default_glow, about 40 % at 1.9x)
        _halo = SpellMaterials.Halo("WatchHalo", new Color(0.3f, 0.25f, 0.09f, 1f), 2990);
        var halo = Fx.Primitive(PrimitiveType.Quad, "Halo", _wobble, _halo);
        halo.transform.localPosition = new Vector3(0f, 0f, 0.15f);
        halo.transform.localScale = new Vector3(3.8f, 3.8f, 1f);
        _hand = Child(_wobble, "HandPivot");
        _hand.localPosition = new Vector3(0f, 0f, fz - 0.04f);
        var gold = SpellMaterials.Sawblade("WatchHand", 2000);
        Brass(gold);
        _handMesh ??= MeshBuild.Painted("HourglassMage_WatchHand", Solids.Bar(0.13f, -0.14f, 0.75f, 0.07f, pointed: true), 0f, 0.75f, 0.035f);
        _hubMesh ??= MeshBuild.Painted("HourglassMage_WatchHub", Solids.Disc(0.13f, 0.09f, 16), 0f, 0.13f, 0.045f);
        MeshBuild.Part(_hand, "Hand", _handMesh, gold, Vector3.zero);
        MeshBuild.Part(_wobble, "Hub", _hubMesh, gold, new Vector3(0f, 0f, fz - 0.05f));

        // gold spark puff when it appears (and at the burst)
        try
        {
            var sc = look.IsGold ? new Color(1f, 0.86f, 0.4f, 1f) : ElementColorsGame.ToColor(look.Spark.Normalized(1.3f));
            _sparks = Fx.Sand(_root.transform, "Sparks", 0.2f, 0f, 0.6f, 0.06f, sc, ParticleSystemShapeType.Sphere, 0.4f, speed: 1.6f);
            _sparks.Play();
            _sparks.Emit(10);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-watch-sparks", ex, Time.unscaledTime, 30f);
        }

        SpellSound.Pin(_root.transform.position);
    }

    /// <param name="look">the cast's element colours (<see cref="ElementColorsGame"/>); the case stays gold whatever it is</param>
    public static PocketWatch? Create(ElementColors look)
    {
        try
        {
            return new PocketWatch(look);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-watch", ex, Time.unscaledTime, 30f);
            return null;
        }
    }

    /// <param name="top">where it floats</param>
    /// <param name="progress">0 at the pin, 1 at the burst</param>
    /// <param name="fill">bank / the enemy's current health (1 = the burst will kill)</param>
    public void Show(Vector3 top, float progress, float fill, float now)
    {
        if (_root == null || _burstAt >= 0f || _gone) return;
        _root.transform.position = top;
        Face();
        float age = now - _born;
        float scale = SpellConfig.WatchSize.Value / 2f * WatchMath.Pop(age) * WatchMath.Jump(now - _hitAt);
        _scaler.localScale = new Vector3(scale, scale, scale);
        _lethal = fill >= 1f;
        _wobble.localRotation = Quaternion.Euler(0f, 0f, WatchMath.Wobble(_lethal, now));
        _hand.localRotation = Quaternion.Euler(0f, 0f, -360f * progress); // clockwise as the camera sees it

        // the time left as a pie behind the hand, its swirl turning; the last 10° before the hand fade out
        float left = 1f - progress, edge = Mathf.Min(WatchMath.SoftEdge / 360f, left), step = edge / 3f;
        MeshBuild.Swirl(_fieldMesh, Solids.Swirl(0f, _faceR, left - edge, progress + edge, 48, 4, now * WatchMath.FieldSpin / 360f));
        float bright, k = SpellConfig.Intensity.Value;
        {
            // every element (Default too, which stays gold): the warning is brightness (1.0, 1.4 at 50 %), then a fast
            // pulse and a white-hot core at lethal. The face: the saturated colour at the edge (the Dice-style fill), the
            // element's swirl scrolling over it strongly, and a hot near-white centre.
            var (b, white) = WatchMath.ElementBank(fill, now);
            var c = _look.Base.Lerp(new Rgb(1f, 1f, 1f), 0.15f * white); // the hue stays; the white-hot is the centre glow
            _color = (c.R, c.G, c.B);
            bright = b + WatchMath.HitFlash(now - _hitAt);
            Field.Set(_field, _color, bright, k);
            Field.SetSwirl(_overlay, _look.Swirl1.Normalized(), _look.Swirl2.Normalized(0.7f), 1f, k * 0.5f); // no additive blow-out
            var hc = _look.Hot.Lerp(new Rgb(1f, 1f, 1f), white);
            float ha = k * (0.2f + 0.15f * Mathf.Clamp01(fill) + 0.8f * white) * (0.35f + 0.65f * left);
            SpellMaterials.SetColor(_hot, new Color(hc.R * ha, hc.G * ha, hc.B * ha, ha));
            _hotT.gameObject.SetActive(ha > 0.01f);
        }
        for (int i = 0; i < 3; i++)
        {
            if (step <= 0.0005f)
            {
                _edgeMesh[i].Clear();
                continue;
            }

            MeshBuild.Swirl(_edgeMesh[i], Solids.Swirl(0f, _faceR, step, progress + step * i, 48, 4));
            Fx.SetColor(_edge[i], new Color(_color.R, _color.G, _color.B, 0.25f * (i + 1) * k));
        }

        var h = _look.IsGold ? _look.Base : _look.Halo.Normalized();
        SpellMaterials.SetColor(_halo, new Color(h.R * 0.4f * k, h.G * 0.4f * k, h.B * 0.4f * k, 0.4f * k));

        if (now >= _nextTick && age > WatchMath.PopTime)
        {
            _nextTick = now + WatchMath.TickInterval(_lethal);
            SpellSound.Tick(top);
        }
    }

    /// <summary>The watch's height in the world (self-test).</summary>
    public float Y => _root != null ? _root.transform.position.y : 0f;

    /// <summary>A banked hit: the watch jumps and the field flashes once.</summary>
    public void Hit() => _hitAt = Time.time;

    /// <summary>The clock came due: crack, spring the gear, flash, then gone (animated by <see cref="TickDying"/>).</summary>
    public void Burst()
    {
        if (_root == null || _burstAt >= 0f) return;
        _burstAt = Time.time;
        // first a glowing crack down the intact case (WatchMath.CrackTime), then it splits (TickDying)
        _crackMat = SpellMaterials.Glow("WatchCrack", new Color(1f, 0.92f, 0.6f, 1f), new Color(4f, 3.2f, 1.2f, 1f), 3010);
        _crack = Child(_wobble, "Crack");
        _crack.localPosition = new Vector3(0f, 0f, FrameMeshes.FaceZ(FrameMeshes.WatchName) - 0.08f);
        int n = 0;
        foreach (var (x0, y0, x1, y1) in CrackPath)
        {
            float len = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
            var seg = MeshBuild.Part(_crack, "Seg" + n++, CrackMesh(len), _crackMat, new Vector3(x0, y0, 0f));
            seg.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(-(x1 - x0), y1 - y0) * Mathf.Rad2Deg);
        }

        var gold = SpellMaterials.Sawblade("WatchShard", 2000);
        _halfL ??= MeshBuild.Painted("HourglassMage_WatchHalfL", Solids.TubeArc(1f, 0.8f, 0.16f, 0.5f, 0.5f, 48), 0.8f, 1f, 0.08f);
        _halfR ??= MeshBuild.Painted("HourglassMage_WatchHalfR", Solids.TubeArc(1f, 0.8f, 0.16f, 0f, 0.5f, 48), 0.8f, 1f, 0.08f);
        _left = MeshBuild.Part(_wobble, "HalfL", _halfL, gold, Vector3.zero);
        _right = MeshBuild.Part(_wobble, "HalfR", _halfR, gold, Vector3.zero);
        _left.gameObject.SetActive(false);
        _right.gameObject.SetActive(false);
        _shardMesh ??= MeshBuild.Painted("HourglassMage_WatchShardBit",
            Solids.Prism(new List<(float x, float y)> { (0f, 0.12f), (0.07f, -0.06f), (-0.08f, -0.05f) }, 0.05f), 0f, 0.12f, 0.025f);
        for (int i = 0; i < 6; i++)
        {
            float a = (i * 60f + 25f) * Mathf.Deg2Rad;
            var from = new Vector3(Mathf.Sin(a) * 0.9f, Mathf.Cos(a) * 0.9f, 0f);
            var t = MeshBuild.Part(_wobble, "Shard" + i, _shardMesh, gold, from);
            t.gameObject.SetActive(false);
            _shards.Add((t, from, new Vector3(Mathf.Sin(a) * 2.4f, Mathf.Cos(a) * 2.4f + 1f, 0f), (i % 2 == 0 ? 1f : -1f) * (500f + 90f * i)));
        }

        var cog = FrameMeshes.Get(FrameMeshes.CogName);
        _gearMesh ??= cog ?? MeshBuild.Painted("HourglassMage_WatchGear", GearSolid(), 0.3f, 1f, 0.15f);
        _gear = MeshBuild.Part(_billboard, "Gear", _gearMesh, cog != null ? FrameMeshes.Material(FrameMeshes.CogName) : gold, Vector3.zero);
        _sparks?.Emit(18);
        Dying.Add(this);
    }

    /// <summary>The enemy died first: just gone.</summary>
    public void Vanish()
    {
        _gone = true;
        if (_root != null) UObject.Destroy(_root);
    }

    /// <summary>Every frame: the cracking watches (0.7 s), then destroyed.</summary>
    public static void TickDying(float now)
    {
        for (int i = Dying.Count - 1; i >= 0; i--)
        {
            var w = Dying[i];
            float age = now - w._burstAt;
            if (w._root == null || w._gone || age >= WatchMath.GearFlight)
            {
                if (w._root != null) UObject.Destroy(w._root);
                Dying.RemoveAt(i);
                continue;
            }

            w.Face();
            // the crack glows on the intact case, then the case splits and throws its shards
            if (w._crack != null)
            {
                float c = WatchMath.Crack(age);
                w._crack.gameObject.SetActive(c > 0f);
                SpellMaterials.SetGlow(w._crackMat, new Color(1f, 0.92f, 0.6f, 1f), new Color(4f, 3.2f, 1.2f, 1f), c);
            }

            if (!w._split && age >= WatchMath.CrackTime)
            {
                w._split = true;
                w._frame.gameObject.SetActive(false);
                w._left?.gameObject.SetActive(true);
                w._right?.gameObject.SetActive(true);
                foreach (var sh in w._shards) sh.T.gameObject.SetActive(true);
            }

            float ts = Mathf.Max(0f, age - WatchMath.CrackTime);
            foreach (var (t, from, v, sp) in w._shards)
            {
                t.localPosition = from + v * ts + new Vector3(0f, -4f * ts * ts, 0f);
                t.localRotation = Quaternion.Euler(0f, 0f, sp * ts);
                t.localScale = Vector3.one * Mathf.Clamp01(1f - ts / 0.5f);
            }

            float u = ts / (WatchMath.GearFlight - WatchMath.CrackTime);
            // the field flashes for a moment, then is gone
            Field.Set(w._field, w._color, 2.5f * Mathf.Clamp01(1f - age / 0.1f), SpellConfig.Intensity.Value);
            if (age > 0.1f) w._fieldMesh.Clear();
            // the case halves fly apart, tumbling, and shrink away
            float apart = 0.9f * (1f - (1f - u) * (1f - u));
            float shrink = Mathf.Clamp01(1f - u * u);
            if (w._left != null)
            {
                w._left.localPosition = new Vector3(-apart, -0.4f * u * u, 0f);
                w._left.localRotation = Quaternion.Euler(0f, 0f, 40f * u);
                w._left.localScale = Vector3.one * shrink;
            }

            if (w._right != null)
            {
                w._right.localPosition = new Vector3(apart, -0.4f * u * u, 0f);
                w._right.localRotation = Quaternion.Euler(0f, 0f, -40f * u);
                w._right.localScale = Vector3.one * shrink;
            }

            // the gear springs up and out, spinning, fading (shrinking)
            if (w._gear != null)
            {
                var (side, up, spin, alpha) = WatchMath.Gear(age);
                float s = SpellConfig.WatchSize.Value / 2f;
                w._gear.localPosition = new Vector3(side * s, up * s, -0.05f);
                w._gear.localRotation = Quaternion.Euler(0f, 0f, spin);
                w._gear.localScale = Vector3.one * (0.35f * s * Mathf.Clamp01(alpha + 0.2f));
            }
        }
    }

    public static void DestroyAll()
    {
        foreach (var w in Dying)
            if (w._root != null) UObject.Destroy(w._root);
        Dying.Clear();
    }

    private void Face()
    {
        var cam = Camera.main;
        if (cam == null) return;
        var e = cam.transform.eulerAngles;
        float pitch = e.x > 180f ? e.x - 360f : e.x;
        // yaw-only billboard, keeping a slight tilt towards the camera
        _billboard.rotation = Quaternion.Euler(Mathf.Clamp(pitch, 0f, 89f) * 0.45f, e.y, 0f);
    }

    private static Texture2D? _brassTex, _brassEm;

    /// <summary>
    /// Paints a Sawblade clone in the Meshy case's brass: a flat texture of the case texture's average colour (184, 131,
    /// 61) and a flat 30 % emission map, so the hand and hub glow like the case under the same HDR gold.
    /// </summary>
    private static void Brass(Material? m)
    {
        if (m == null) return;
        _brassTex ??= Flat("HourglassMage_Brass", new Color(184f / 255f, 131f / 255f, 61f / 255f, 1f));
        _brassEm ??= Flat("HourglassMage_BrassEm", new Color(0.3f, 0.3f, 0.3f, 1f));
        if (m.HasProperty("_Texture2D")) m.SetTexture("_Texture2D", _brassTex);
        if (m.HasProperty("_EmmisionTexture")) m.SetTexture("_EmmisionTexture", _brassEm);
        var gold = new Color(3.5f, 2.5f, 0f, 1f);
        if (m.HasProperty("_EmmisionColor")) m.SetColor("_EmmisionColor", gold);
        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", gold);
    }

    private static Texture2D Flat(string name, Color c)
    {
        var t = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = name };
        t.hideFlags = HideFlags.HideAndDontSave;
        var px = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32>(16);
        for (int i = 0; i < 16; i++) px[i] = c;
        t.SetPixels32(px);
        t.Apply(false);
        return t;
    }

    private static Mesh CrackMesh(float len) =>
        MeshBuild.Painted("HourglassMage_WatchCrack", Solids.Bar(0.05f, 0f, len, 0.02f), 0f, len, 0.01f);

    private static Transform Child(Transform parent, string name)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        return t;
    }

    private static Mesh Disc(float r)
    {
        var m = MeshBuild.New("HourglassMage_WatchBack");
        OverheadClock.Fill(m, Shapes.Arc(0f, r, 1f, 48));
        return m;
    }

    private static List<Mesh> BuildCodeFrame()
    {
        var res = new List<Mesh>();
        int i = 0;
        foreach (var (part, inner, outer) in FrameMeshes.CodeWatch())
            res.Add(MeshBuild.Painted("HourglassMage_WatchCase" + i++, part, inner, outer, 0.06f));
        return res;
    }

    /// <summary>A small 8-tooth gear as a solid (for the code fallback of the sprung gear).</summary>
    private static Solids.Mesh GearSolid()
    {
        var (pos, nor, tris) = Shapes.Gear(8, 0.72f, 1f, 0.3f, 0.3f);
        var m = new Solids.Mesh();
        m.Pos.AddRange(pos);
        m.Nor.AddRange(nor);
        m.Tris.AddRange(tris);
        return m;
    }
}
