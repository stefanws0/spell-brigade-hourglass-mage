namespace SpellBrigadeHourglassMage.Game;

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Core;
using SpellBrigadeHourglassMage.Spell;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// Last Grain look "Shrine" (0.9.x, the VFX rework): the game's magic-circle shrine idea rebuilt as a clock, a ground
/// decal with nothing inside it. Bottom to top (all with depth test on, so players and enemies draw over them):
///  1. a gold glow band under the plates, showing through the gaps between them, pulsing;
///  2. ONE ring of 24 brass plates (procedural trapezoids with a seeded jitter and a notch in every third), drawn with
///     a copy of the game's lit "Shader Graphs/MagicCircle" material on the mod's own plate maps: warm light brass,
///     its edges glowing gold through the material's own emission, pulsed via _IntensityOverWrite;
///  3. the game's MagicGlow edge plane (MagicCircleEdge) at the rim, alpha 0.5;
///  4. the game shrine's MagicCone wall (its MagicCircleVfxWall mesh and gradient), low (0.35 m) and gold;
///  5. 12 brushed brass ticks with a gold glow (12, 3, 6, 9 twice as long) and one tapered brass hand with a round
///     hub and a gold glow, sweeping BACKWARDS once over the duration.
/// At the end the wall drops, the ring flashes and the wounds' ripple pops (WoundSystem). Everything is in metres,
/// scaled from the live radius. Game parts that aren't in memory are skipped and logged.
/// </summary>
internal sealed class ShrineVisual : IGrainVisual
{
    private static readonly Color PlateBrass = new(1.0f, 0.92f, 0.78f, 1f);   // multiplies the plate map's own brass
    private static readonly Color PlateGlow = new(4.0f, 2.6f, 0.5f, 1f);
    private static readonly Color GapTint = new(1.0f, 0.78f, 0.3f, 1f);
    private static readonly Color GapGlow = new(3.2f, 2.1f, 0.4f, 1f);
    private static readonly Color EdgeTint = new(1.0f, 0.80f, 0.36f, 1f);
    private static readonly Color EdgeGlow = new(2.2f, 1.45f, 0.25f, 1f);
    private static readonly Color WallGold1 = new(3.0f, 2.05f, 0.4f, 1f);
    private static readonly Color WallGold2 = new(1.0f, 0.68f, 0.1f, 1f);
    private static readonly Color CoreTint = new(1.0f, 0.84f, 0.52f, 1f);
    private static readonly Color CoreGlow = new(0.6f, 0.42f, 0.12f, 1f);
    private static readonly Color HaloTint = new(1.0f, 0.74f, 0.25f, 1f);
    private static readonly Color HaloGlow = new(3.0f, 2.0f, 0.4f, 1f);

    // the plate ring (fractions of R)
    private const int Plates = 24;
    private const float PlateIn = 0.904f, PlateOut = 0.97f;
    private const float Notch = 0.4f, NotchHalf = 0.08f;

    // the vanilla shrine's proportions (crawl): stones 7.14 m, edge plane 7.98 m, wall 3.034 x a 1.025 m mesh radius, 0.891 m tall
    private const float EdgeOverStones = 7.98f / 7.14f;
    private const float WallMeshRadius = 1.025f, WallMeshHeight = 0.891f, WallRadius = 0.86f, WallHeight = 0.35f;
    private const float Intro = 0.3f, EndTime = 0.5f;

    // the hand's hub centre sits 11 % up its texture (tools/make_shrine_masks.py)
    private const float HandLen = 0.62f, HandWidth = 0.2f, HubAt = 0.11f;

    public bool Local = true;

    private readonly GameObject _root;
    private readonly Transform? _plates, _gap, _edge, _wall, _hand, _ticks;
    private readonly Material? _plateMat, _gapMat, _edgeMat, _wallMat, _tickMat, _tickHalo, _handMat, _handHalo;
    private bool _playing, _loggedWall;
    private int _ticksDone;
    private float _lastT, _radius = 1f, _endAt = -1f, _tickAt = -10f;

    private static readonly List<ShrineVisual> Ending = new();
    private static Mesh? _plateMesh, _gapMesh;
    private static Texture2D? _band;
    private static bool _loggedParts;

    public bool Alive => _root != null;

    public ShrineVisual()
    {
        _root = new GameObject("HourglassMage_LastGrainShrine");
        UObject.DontDestroyOnLoad(_root);

        // 1. the gold band under the plates (MagicGlow on a soft band mask), seen through the gaps
        _band ??= Band();
        _gapMat = GameVfx.Glow("ShrineGap", _band, GapTint, GapGlow, 2501);
        _gapMesh ??= Annulus(PlateIn - 0.02f, PlateOut + 0.015f);
        if (_gapMat != null) _gap = MeshBuild.Part(_root.transform, "Gap", _gapMesh, _gapMat, new Vector3(0f, 0.02f, 0f));

        // 2. the plate ring: the game's lit MagicCircle material on the mod's plate maps (else a plain textured brass)
        var plate = TextureFiles.Texture("ShrinePlate.png");
        var plateEm = TextureFiles.Texture("ShrinePlate_em.png");
        var stones = GameVfx.FindMaterial("Shader Graphs/MagicCircle", "MagicCircle_");
        if (stones != null)
        {
            _plateMat = new Material(stones) { name = "HourglassMage_ShrinePlates" };
            _plateMat.hideFlags = HideFlags.HideAndDontSave;
            SetTex(_plateMat, "_BaseMap", plate);
            SetTex(_plateMat, "_EmmisionMap", plateEm);
            SetColor(_plateMat, "_BaseColor", PlateBrass);
            SetColor(_plateMat, "_Color", PlateBrass);
            SetColor(_plateMat, "_EmissionColor", PlateGlow);
            SetFloat(_plateMat, "_NormalStrenght", 0f); // the game's stone normals don't fit our UVs
        }
        else _plateMat = Fx.TexturedMaterial("HourglassMage_ShrinePlatesFallback", plate, PlateBrass, 2000);

        _plateMesh ??= PlateRing();
        _plates = MeshBuild.Part(_root.transform, "Plates", _plateMesh, _plateMat, new Vector3(0f, 0.035f, 0f));

        // 3. the edge plane (the game's magiccircle_edge material: MagicCircleEdge on MagicGlow)
        _edgeMat = GameVfx.Glow("ShrineEdge", GameVfx.Texture("MagicCircleEdge"), EdgeTint, EdgeGlow, 2502, edge: true);
        if (_edgeMat != null)
        {
            var go = Fx.Primitive(PrimitiveType.Plane, "Edge", _root.transform, _edgeMat);
            go.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            _edge = go.transform;
        }

        // 4. the wall: the shrine's own mesh and MagicCone material, gold
        var wallMesh = GameVfx.FindMesh("MagicCircleVfxWall");
        var wall = GameVfx.FindMaterial("Shader Graphs/MagicCone", "MagicCircleVfxWall");
        if (wallMesh != null && wall != null)
        {
            _wallMat = new Material(wall) { name = "HourglassMage_ShrineWall" };
            _wallMat.hideFlags = HideFlags.HideAndDontSave;
            SetColor(_wallMat, "_Color1", WallGold1);
            SetColor(_wallMat, "_Color2", WallGold2);
            _wallMat.renderQueue = 3002;
            _wall = MeshBuild.Part(_root.transform, "Wall", wallMesh, _wallMat, Vector3.zero);
        }

        // 5. ticks and the hand: a gold glow under a brass brush stroke
        _tickHalo = GameVfx.Glow("ShrineTickHalo", TextureFiles.Texture("ShrineTickGlow.png"), HaloTint, HaloGlow, 2503);
        _tickMat = GameVfx.Glow("ShrineTick", TextureFiles.Texture("ShrineTick.png"), CoreTint, CoreGlow, 2504);
        _handHalo = GameVfx.Glow("ShrineHandHalo", TextureFiles.Texture("ShrineHandGlow.png"), HaloTint, HaloGlow, 2505);
        _handMat = GameVfx.Glow("ShrineHand", TextureFiles.Texture("ShrineHand.png"), CoreTint, CoreGlow, 2506);
        if (_tickMat != null)
        {
            _ticks = new GameObject("Ticks").transform;
            _ticks.SetParent(_root.transform, false);
            for (int i = 0; i < 12; i++)
            {
                var pivot = new GameObject("Tick" + i).transform;
                pivot.SetParent(_ticks, false);
                pivot.localRotation = Quaternion.Euler(0f, i * 30f, 0f);
                FlatQuad(pivot, "Halo", _tickHalo, 0.055f);
                FlatQuad(pivot, "Stroke", _tickMat, 0.065f);
            }
        }

        if (_handMat != null)
        {
            _hand = new GameObject("Hand").transform;
            _hand.SetParent(_root.transform, false);
            FlatQuad(_hand, "Halo", _handHalo, 0.075f);
            FlatQuad(_hand, "Stroke", _handMat, 0.085f);
        }

        if (!_loggedParts)
        {
            _loggedParts = true;
            ModLog.Info($"Last Grain shrine: plates {(stones != null ? "game MagicCircle material on the mod's plate maps" : "FALLBACK unlit brass (no MagicCircle material in memory)")}, " +
                        $"gap glow {(_gap != null ? "yes" : "MISSING")}, edge {(_edge != null ? "yes" : "MISSING")}, wall {(_wall != null ? "game MagicCone" : "MISSING")}, " +
                        $"ticks {(_ticks != null ? "yes" : "MISSING")}, hand {(_hand != null ? "yes" : "MISSING")}.");
        }

        _root.SetActive(false);
    }

    public void Show(Vector3 pos, float radius, float elapsed, float remaining, float now)
    {
        if (_root == null) return;
        if (_endAt >= 0f) CancelEnd();
        if (!_root.activeSelf) _root.SetActive(true);
        float t = elapsed, rem = remaining, duration = t + rem;
        _root.transform.position = pos;
        _radius = radius;
        if (_playing && t < _lastT - 0.05f) _playing = false; // restarted (Ctrl+G again)
        _lastT = t;
        if (!_playing)
        {
            _playing = true;
            _ticksDone = 0;
            GrainFeel.Activation(pos, Local);
            GrainFeel.Shake(0.3f, 25f, 0.25f, pos, Local);
            if (Local) GrainFeel.Snapshot(true);
        }

        int ticks = BrassTiming.Ticks(t, duration);
        while (_ticksDone < ticks)
        {
            _ticksDone++;
            _tickAt = now;
            GrainFeel.Tick(pos, Local, BrassTiming.FinalTick(rem));
        }

        float k = ModConfig.BubbleIntensity.Value * (Local ? 1f : 0.8f);
        float intro = BrassTiming.EaseOut(t / Intro);
        Layout(radius, intro, 1f);

        // gold pulses once a second (the shrine's Active clip: 0.5 -> 1 -> 0.5), brighter on each tick
        float tickPulse = Mathf.Exp(-(now - _tickAt) * 6f);
        float pulse = 0.5f + 0.5f * (0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f));
        SetFloat(_plateMat, "_IntensityOverWrite", (0.6f + 0.6f * pulse + 0.8f * tickPulse) * intro * k);
        GameVfx.SetGlow(_gapMat, GapTint, GapGlow, (0.45f + 0.35f * pulse + 0.2f * tickPulse) * intro * k);
        GameVfx.SetGlow(_edgeMat, EdgeTint, EdgeGlow, (0.5f + 0.1f * pulse + 0.2f * tickPulse) * intro * k);
        SetFloat(_wallMat, "_alpha", intro * k);
        GameVfx.SetGlow(_tickHalo, HaloTint, HaloGlow, (0.45f + 0.25f * pulse + 0.3f * tickPulse) * intro * k);
        GameVfx.SetGlow(_tickMat, CoreTint, CoreGlow, intro * k);
        GameVfx.SetGlow(_handHalo, HaloTint, HaloGlow, (0.55f + 0.25f * pulse) * intro * k);
        GameVfx.SetGlow(_handMat, CoreTint, CoreGlow, intro * k);

        // the hand sweeps backwards (anticlockwise seen from above) once from 12 over the whole duration
        if (_hand != null) _hand.localRotation = Quaternion.Euler(0f, -360f * Mathf.Clamp01(t / Mathf.Max(0.01f, duration)), 0f);

        if (!_loggedWall && t > 0.5f)
        {
            _loggedWall = true;
            var wr = _wall != null ? _wall.GetComponent<MeshRenderer>() : null;
            ModLog.Info(wr != null
                ? $"Last Grain shrine wall: renderer enabled {wr.enabled}, active {wr.gameObject.activeInHierarchy}, bounds {wr.bounds.center} size {wr.bounds.size}, " +
                  $"queue {(_wallMat != null ? _wallMat.renderQueue : -1)}, _alpha {(_wallMat != null && _wallMat.HasProperty("_alpha") ? _wallMat.GetFloat("_alpha") : -1f):0.##}."
                : "Last Grain shrine wall: not built (the game's MagicCircleVfxWall mesh or MagicCone material wasn't in memory).");
        }
    }

    /// <summary>Sizes the parts for <paramref name="radius"/>: <paramref name="grow"/> 0..1 (intro), <paramref name="wall"/> the wall's height share.</summary>
    private void Layout(float radius, float grow, float wall)
    {
        float s = radius * (0.92f + 0.08f * grow);
        if (_plates != null) _plates.localScale = new Vector3(s, 1f, s);
        if (_gap != null) _gap.localScale = new Vector3(s, 1f, s);
        if (_edge != null)
        {
            // the vanilla edge plane is 7.98 m for 7.14 m of stones: the same over our plate ring's outer edge
            float e = EdgeOverStones * 2f * PlateOut * radius / 10f; // the Plane primitive is 10 m across
            _edge.localScale = new Vector3(e, 1f, e);
        }

        if (_wall != null)
        {
            float w = WallRadius * radius / WallMeshRadius;
            _wall.localScale = new Vector3(w, Mathf.Max(0.001f, WallHeight / WallMeshHeight * grow * wall), w);
        }

        if (_ticks != null)
        {
            for (int i = 0; i < _ticks.childCount; i++)
            {
                var pivot = _ticks.GetChild(i);
                bool major = i % 3 == 0;
                float len = (major ? 0.24f : 0.12f) * radius, wid = 0.135f * radius;
                float pop = Mathf.Clamp01(grow * 1.6f - i * 0.05f);
                float centre = (0.86f - (major ? 0.12f : 0.06f)) * radius;
                for (int c = 0; c < pivot.childCount; c++)
                {
                    var q = pivot.GetChild(c);
                    q.localPosition = new Vector3(0f, q.localPosition.y, centre);
                    q.localScale = new Vector3(wid * pop, len * pop, 1f);
                }
            }
        }

        if (_hand != null)
        {
            float len = HandLen * radius * grow;
            for (int c = 0; c < _hand.childCount; c++)
            {
                var q = _hand.GetChild(c);
                q.localPosition = new Vector3(0f, q.localPosition.y, len * (0.5f - HubAt)); // the hub on the centre
                q.localScale = new Vector3(HandWidth * radius, Mathf.Max(0.001f, len), 1f);
            }
        }
    }

    /// <summary>The bubble closed: the wall drops, the ring flashes (the wounds' ripple is WoundSystem's).</summary>
    public void Ended(Vector3 pos)
    {
        GrainFeel.End(pos, Local);
        GrainFeel.Shake(0.3f, 25f, 0.25f, pos, Local);
        if (Local) GrainFeel.Snapshot(false);
        _endAt = Time.time;
        if (!Ending.Contains(this)) Ending.Add(this);
    }

    public void Hide()
    {
        if (_root == null) return;
        if (_playing)
        {
            _playing = false;
            if (Local) GrainFeel.Snapshot(false);
        }

        if (_endAt >= 0f) return; // the end animation hides it (TickEnding)
        if (_root.activeSelf) _root.SetActive(false);
    }

    public void Destroy()
    {
        Ending.Remove(this);
        if (_root != null) UObject.Destroy(_root);
    }

    private void CancelEnd()
    {
        _endAt = -1f;
        Ending.Remove(this);
    }

    /// <summary>Every frame from LastGrainSystem: closing shrines (wall dropping, ring flash) until they hide.</summary>
    public static void TickEnding(float now)
    {
        for (int i = Ending.Count - 1; i >= 0; i--)
        {
            var v = Ending[i];
            if (v._root == null)
            {
                Ending.RemoveAt(i);
                continue;
            }

            float u = (now - v._endAt) / EndTime;
            if (u >= 1f)
            {
                v._endAt = -1f;
                v._root.SetActive(false);
                Ending.RemoveAt(i);
                continue;
            }

            float k = ModConfig.BubbleIntensity.Value * (v.Local ? 1f : 0.8f);
            float drop = 1f - BrassTiming.EaseOut(u / 0.5f);        // the wall drops in the first 0.25 s
            v.Layout(v._radius, 1f, drop);
            float flash = u < 0.15f ? u / 0.15f : 1f - (u - 0.15f) / 0.85f;
            SetFloat(v._plateMat, "_IntensityOverWrite", (1.2f + 3f * flash) * (1f - u) * k);
            GameVfx.SetGlow(v._gapMat, Color.white, GapGlow * 2f, Mathf.Clamp01(0.6f + 0.4f * flash) * (1f - u) * k);
            GameVfx.SetGlow(v._edgeMat, Color.white, EdgeGlow * 2.5f, Mathf.Clamp01(0.5f + 0.5f * flash) * (1f - u * u) * k);
            GameVfx.SetGlow(v._tickHalo, HaloTint, HaloGlow, (0.6f + 0.4f * flash) * (1f - u) * k);
            GameVfx.SetGlow(v._tickMat, CoreTint, CoreGlow, (1f - u) * k);
            GameVfx.SetGlow(v._handHalo, HaloTint, HaloGlow, (1f - u) * k);
            GameVfx.SetGlow(v._handMat, CoreTint, CoreGlow, (1f - u) * k);
            SetFloat(v._wallMat, "_alpha", drop * k);
        }
    }

    private static void FlatQuad(Transform parent, string name, Material? m, float y)
    {
        if (m == null) return;
        var q = Fx.Primitive(PrimitiveType.Quad, name, parent, m);
        q.transform.localPosition = new Vector3(0f, y, 0f);
        q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f); // flat, facing up, the texture's top outwards (+Z)
    }

    private static void SetFloat(Material? m, string p, float v)
    {
        if (m != null && m.HasProperty(p)) m.SetFloat(p, v);
    }

    private static void SetColor(Material? m, string p, Color c)
    {
        if (m != null && m.HasProperty(p)) m.SetColor(p, c);
    }

    private static void SetTex(Material? m, string p, Texture? t)
    {
        if (m != null && t != null && m.HasProperty(p)) m.SetTexture(p, t);
    }

    /// <summary>
    /// 24 trapezoid plates on one ring (radius 1 = R), seeded jitter in width and angle, a notch in the outer edge of
    /// every third plate. Each plate: 5 columns (u 0, 0.42, 0.5, 0.58, 1) of inner/outer vertices; UV u across the
    /// plate, v from its inner (0) to its outer (1) edge; normals up.
    /// </summary>
    private static Mesh PlateRing()
    {
        var rnd = new System.Random(1907);
        float[] cols = { 0f, 0.5f - NotchHalf, 0.5f, 0.5f + NotchHalf, 1f };
        int nc = cols.Length;
        var v = new Il2CppStructArray<Vector3>(Plates * nc * 2);
        var nor = new Il2CppStructArray<Vector3>(Plates * nc * 2);
        var tan = new Il2CppStructArray<Vector4>(Plates * nc * 2);
        var uv = new Il2CppStructArray<Vector2>(Plates * nc * 2);
        var tris = new Il2CppStructArray<int>(Plates * (nc - 1) * 6);
        float slot = 360f / Plates;
        int vi = 0, ti = 0;
        for (int p = 0; p < Plates; p++)
        {
            float share = 0.8f + (float)(rnd.NextDouble() * 0.16 - 0.08);
            float centre = p * slot + slot / 2f + (float)(rnd.NextDouble() * 2.0 - 1.0);
            float a0 = centre - slot * share / 2f, a1 = centre + slot * share / 2f;
            bool notched = p % 3 == 0;
            int b = vi;
            for (int c = 0; c < nc; c++)
            {
                float a = (a0 + (a1 - a0) * cols[c]) * Mathf.Deg2Rad;
                float sx = Mathf.Sin(a), cz = Mathf.Cos(a);
                float rOut = notched && c == 2 ? PlateOut - (PlateOut - PlateIn) * Notch : PlateOut;
                float vOut = (rOut - PlateIn) / (PlateOut - PlateIn);
                var tangent = new Vector4(cz, 0f, -sx, 1f);
                v[vi] = new Vector3(sx * PlateIn, 0f, cz * PlateIn);
                uv[vi] = new Vector2(cols[c], 0f);
                nor[vi] = Vector3.up;
                tan[vi++] = tangent;
                v[vi] = new Vector3(sx * rOut, 0f, cz * rOut);
                uv[vi] = new Vector2(cols[c], vOut);
                nor[vi] = Vector3.up;
                tan[vi++] = tangent;
            }

            for (int c = 0; c < nc - 1; c++)
            {
                int i0 = b + c * 2; // inner c, outer c, inner c+1, outer c+1 (angle grows clockwise seen from above)
                tris[ti++] = i0;
                tris[ti++] = i0 + 1;
                tris[ti++] = i0 + 2;
                tris[ti++] = i0 + 2;
                tris[ti++] = i0 + 1;
                tris[ti++] = i0 + 3;
            }
        }

        var m = MeshBuild.New("HourglassMage_ShrinePlates");
        m.vertices = v;
        m.normals = nor;
        m.tangents = tan;
        m.uv = uv;
        m.triangles = tris;
        m.RecalculateBounds();
        return m;
    }

    /// <summary>A flat ring (radius 1 = R) from <paramref name="r0"/> to <paramref name="r1"/>, UV v across it, facing up.</summary>
    private static Mesh Annulus(float r0, float r1)
    {
        const int n = 96;
        var v = new Il2CppStructArray<Vector3>((n + 1) * 2);
        var uv = new Il2CppStructArray<Vector2>((n + 1) * 2);
        var tris = new Il2CppStructArray<int>(n * 6);
        for (int k = 0; k <= n; k++)
        {
            float a = 2f * Mathf.PI * k / n, sx = Mathf.Sin(a), cz = Mathf.Cos(a);
            v[k * 2] = new Vector3(sx * r0, 0f, cz * r0);
            v[k * 2 + 1] = new Vector3(sx * r1, 0f, cz * r1);
            uv[k * 2] = new Vector2(k / (float)n, 0f);
            uv[k * 2 + 1] = new Vector2(k / (float)n, 1f);
        }

        int ti = 0;
        for (int k = 0; k < n; k++)
        {
            int i0 = k * 2;
            tris[ti++] = i0;
            tris[ti++] = i0 + 1;
            tris[ti++] = i0 + 2;
            tris[ti++] = i0 + 2;
            tris[ti++] = i0 + 1;
            tris[ti++] = i0 + 3;
        }

        var m = MeshBuild.New("HourglassMage_ShrineGap");
        m.vertices = v;
        m.uv = uv;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    /// <summary>A soft band mask (white, alpha peaking across the middle of v) for the gap glow.</summary>
    private static Texture2D Band()
    {
        const int h = 64;
        var t = new Texture2D(4, h, TextureFormat.RGBA32, false) { name = "HourglassMage_ShrineBand" };
        var px = new Il2CppStructArray<Color32>(4 * h);
        for (int y = 0; y < h; y++)
        {
            float x = (y + 0.5f) / h * 2f - 1f;
            byte a = (byte)(255f * Mathf.Clamp01(1f - x * x) * Mathf.Clamp01(1f - x * x));
            for (int i = 0; i < 4; i++) px[y * 4 + i] = new Color32(255, 255, 255, a);
        }

        t.SetPixels32(px);
        t.wrapMode = TextureWrapMode.Clamp;
        t.Apply();
        t.hideFlags = HideFlags.HideAndDontSave;
        return t;
    }
}
