namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// The cog stuck in a wounded enemy (Temporal Wound): Stefan's Meshy cog, its hole filled with the cast element's
/// field, floating CogGap above the enemy's model and lying flat like a halo (0.8.5). While it records it spins BACKWARDS (-120°/s empty, -600°/s full), grows 1.0 -> 1.6x
/// and its field brightens; every recorded hit pulses it +6 % for 80 ms. At the pop it flies up 1.2 m in a 0.45 s arc,
/// spinning forwards, and shrinks away. Nothing else is drawn on the enemy.
/// </summary>
internal sealed class StuckCog
{
    private static readonly List<StuckCog> Popping = new();

    private readonly GameObject _root;
    private readonly Transform _face, _spin;
    private readonly Material? _field, _overlay, _hot, _halo, _rim;
    private readonly float _seed = UnityEngine.Random.value * 100f;
    private static Mesh? _rimMesh;
    private static Texture2D? _rimTex;
    private readonly GameObject? _haloGo;
    private readonly ElementColors _look;
    private float _angle, _hitAt = -10f, _born;
    private float _popAt = -1f;
    private Vector3 _popFrom;
    private float _popScale;

    /// <summary>Half the cog's thickness at radius 1 (its mesh's depth), for keeping its underside above the enemy.</summary>
    private readonly float _halfDepth = 0.06f;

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
        if (meshy != null)
        {
            MeshBuild.Part(_spin, "Body", meshy, FrameMeshes.Material(FrameMeshes.CogName), Vector3.zero);
            _halfDepth = Mathf.Clamp(meshy.bounds.extents.z, 0.01f, 0.5f);
            // 0.9.8 (Stefan): the teeth's edge glow in the element's colour, on a band that hugs the cog's own outline
            _rimMesh ??= RimMesh(meshy);
            _rimTex ??= RimTexture();
            _rim = GameVfx.Glow("StuckCogRim", _rimTex, Color.white, Color.white, 3003)
                   ?? Fx.TexturedMaterial("HourglassMage_StuckCogRim", _rimTex, Color.white, 3003);
            if (_rimMesh != null && _rim != null) MeshBuild.Part(_spin, "TeethRim", _rimMesh, _rim, new Vector3(0f, 0f, -_halfDepth - 0.005f));
        }

        var field = MeshBuild.New("HourglassMage_StuckCogField");
        MeshBuild.Swirl(field, Solids.Swirl(0f, hole, 1f, 0f, 32, 3));
        _field = Field.Create("StuckCogField", 3001);
        MeshBuild.Part(_spin, "Field", field, _field, new Vector3(0f, 0f, -0.01f));
        _overlay = Field.Overlay("StuckCogSwirl", 3002);
        if (_overlay != null) MeshBuild.Part(_spin, "FieldSwirl", field, _overlay, new Vector3(0f, 0f, -0.02f));
        // the "about to pop" halo: a soft disc in the element's colour, 1.4x the cog, lying flat just under it (hidden until 70 %)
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
    /// <summary>0.9.17: the cog's centre in the world (the self-test's close-up aims at it).</summary>
    public Vector3 Centre => _spin != null ? _spin.position : _root.transform.position;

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
        _angle = (_angle + WoundMath.SpinFor(fill) * dt) % 360f;
        _spin.localRotation = Quaternion.Euler(0f, 0f, -_angle); // backwards (clockwise seen from above)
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
        // the teeth's edge glow: the element's halo colour (DarkDouble: indigo), never past 1 per channel (no clipping
        // to magenta); its alpha grows with the fill, flickers +-40 % (stretched Perlin, 4 Hz; 0.9.16) and a bright patch runs round the rim
        if (_rim != null)
        {
            // 0.9.9: the SWIRL colour (pairs: the half that differs most from the field, so Fire+Lightning's rim is
            // Lightning blue; singles: the element's own hue), warm hues lifted towards (1, 0.9, 0.6) with +20 % alpha
            // so they stand out against the brass
            var (rc, warm) = CogRim.Tint(_look.Swirl1.Normalized());
            // 0.9.16: the flicker also drives the HDR glow, so it shows when the alpha is already at 1 (full warm cogs)
            float nz = Mathf.PerlinNoise(now * CogRim.FlickerHz, _seed);
            float a = Mathf.Min(1f, CogRim.Strength(fill, nz) * (warm ? CogRim.WarmAlpha : 1f)) * k;
            float gk = (warm ? CogRim.WarmGlow : CogRim.CoolGlow) * CogRim.Flicker(nz, CogRim.RimFlicker);
            GameVfx.SetGlow(_rim, new Color(rc.R, rc.G, rc.B, 1f), new Color(rc.R * gk, rc.G * gk, rc.B * gk, 1f), a);
            if (!_rim.HasProperty("_EmmisionColor")) Fx.SetColor(_rim, new Color(rc.R, rc.G, rc.B, a));
            foreach (var tp in new[] { "_MainTex", "_diffuse", "_Emmision" })
                if (_rim.HasProperty(tp)) _rim.SetTextureOffset(tp, new Vector2(now * 0.35f % 1f, 0f));
        }

        float halo = WoundMath.Halo(fill, now) * k;
        if (_haloGo != null)
        {
            _haloGo.SetActive(halo > 0.01f);
            var c = _look.Halo; // 0.9.3: the element's halo colour (DarkDouble: its deep purple rim, not the near-black core)
            if (halo > 0.01f) SpellMaterials.SetColor(_halo, new Color(c.R * halo, c.G * halo, c.B * halo, halo));
        }
    }

    /// <summary>
    /// The teeth rim band: the cog's outline (from its own vertices) from 0.05 inside to 0.09 outside, UV u round it;
    /// 0.9.17: only on the teeth's top lands (<see cref="CogRim.Tips"/>), each tooth's band narrowing to a sliver at its
    /// ends, none in the gaps between the teeth.
    /// </summary>
    private static Mesh? RimMesh(Mesh cog)
    {
        try
        {
            // points along every triangle edge, not only the vertices: the long low-poly arcs between the teeth have
            // few vertices, and the silhouette must not dip in where they are sparse
            var verts = cog.vertices;
            var tri = cog.triangles;
            const int per = 6;
            var xy = new float[tri.Length * per * 2];
            int o = 0;
            for (int t = 0; t + 2 < tri.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    var a0 = verts[tri[t + e]];
                    var a1 = verts[tri[t + (e + 1) % 3]];
                    for (int k = 0; k < per; k++)
                    {
                        float f = k / (float)per;
                        xy[o++] = a0.x + (a1.x - a0.x) * f;
                        xy[o++] = a0.y + (a1.y - a0.y) * f;
                    }
                }

            const int n = 240;
            var r = CogRim.Outline(xy, n);
            var tip = CogRim.Tips(r);
            var v = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector3>((n + 1) * 2);
            var uv = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector2>((n + 1) * 2);
            for (int k = 0; k <= n; k++)
            {
                float a = 2f * Mathf.PI * (k + 0.5f) / n, c = Mathf.Cos(a), s = Mathf.Sin(a);
                float rr = r[k % n];
                // a tooth's first and last bin: the band pinched to a sliver just outside the edge, so it ends softly
                bool end = tip[k % n] && (!tip[(k - 1 + n) % n] || !tip[(k + 1) % n]);
                float lo = end ? 0.01f : -0.05f, hi = end ? 0.04f : 0.09f;
                v[k * 2] = new Vector3(c * (rr + lo), s * (rr + lo), 0f);
                v[k * 2 + 1] = new Vector3(c * (rr + hi), s * (rr + hi), 0f);
                uv[k * 2] = new Vector2(k / (float)n * 4f, 0f);
                uv[k * 2 + 1] = new Vector2(k / (float)n * 4f, 1f);
            }

            var tl = new List<int>();
            int tipBins = 0;
            for (int k = 0; k < n; k++)
            {
                if (tip[k]) tipBins++;
                if (!tip[k] || !tip[(k + 1) % n]) continue; // 0.9.17: no band across a gap
                int i0 = k * 2; // inner k, inner k+1, outer k: clockwise seen from -Z, the front faces -Z like the Quad's
                tl.Add(i0);
                tl.Add(i0 + 2);
                tl.Add(i0 + 1);
                tl.Add(i0 + 1);
                tl.Add(i0 + 2);
                tl.Add(i0 + 3);
            }

            var tris = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<int>(tl.Count);
            for (int i = 0; i < tl.Count; i++) tris[i] = tl[i];

            var m = MeshBuild.New("HourglassMage_CogTeethRim");
            m.vertices = v;
            m.uv = uv;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            ModLog.Info(FormattableString.Invariant($"Borrowed Time: cog teeth rim from {verts.Length} vertices: outline {Min(r):0.00}-{Max(r):0.00} (cog radius 1), on the tooth tips only ({tipBins} of {n} bins)."));
            return m;
        }
        catch (Exception ex)
        {
            ModLog.Info($"Borrowed Time: no teeth rim on the cog ({ex.Message}).");
            return null;
        }
    }

    private static float Min(float[] a)
    {
        float m = float.MaxValue;
        foreach (var x in a) m = Math.Min(m, x);
        return m;
    }

    private static float Max(float[] a)
    {
        float m = 0f;
        foreach (var x in a) m = Math.Max(m, x);
        return m;
    }

    /// <summary>The rim's mask: white, alpha a soft band across v (brightest a little outside the teeth's edge), with bright patches along u.</summary>
    private static Texture2D RimTexture()
    {
        const int w = 128, h = 32;
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "HourglassMage_CogRimMask" };
        var px = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Color32>(w * h);
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h; // 0 = 0.05 inside the edge, 1 = 0.09 outside
            float band = Mathf.Exp(-Mathf.Pow((v - 0.4f) / 0.22f, 2f));
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float patch = 0.65f + 0.35f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(u * 2f * Mathf.PI), 3f);
                px[y * w + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(band * patch)));
            }
        }

        t.SetPixels32(px);
        t.wrapMode = TextureWrapMode.Repeat;
        t.Apply();
        t.hideFlags = HideFlags.HideAndDontSave;
        return t;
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

    /// <summary>
    /// 0.8.5 (Stefan): lies FLAT like a halo, its face up (the quad's front, local -Z, points to the sky) and spinning
    /// about the vertical; only its yaw follows the camera, so the pop's sideways arc stays screen-right.
    /// </summary>
    private void Face()
    {
        var cam = Camera.main;
        float yaw = cam != null ? cam.transform.eulerAngles.y : 0f;
        _face.rotation = Quaternion.Euler(90f, yaw, 0f);
    }
}
