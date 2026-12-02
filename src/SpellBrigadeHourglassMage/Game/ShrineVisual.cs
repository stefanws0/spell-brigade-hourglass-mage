namespace SpellBrigadeHourglassMage.Game;

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Core;
using SpellBrigadeHourglassMage.Spell;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// The shrine BORDER of Last Grain (0.9.x VFX rework), a ground decal at the bubble's rim, drawn with the depth test
/// on so players and enemies draw over it. 0.9.2 (Stefan): it frames the 0.8.x brass dial (the inside stays as it
/// was; <see cref="BrassDialVisual"/> owns one and hides its own frame), or stands alone as DialStyle Shrine. Parts:
///  1. a gold glow band under the plates, showing through the gaps between them, pulsing;
///  2. ONE ring of 24 painted brass plates (procedural trapezoids: width jitter ±15 %, angle ±1°, a notch in every
///     third), drawn with a copy of the game's lit "Shader Graphs/MagicCircle" material whose albedo is the game's own
///     MagicCircle_b in memory (each plate shows a window of its stone detail; the mod ships no game art), tinted dark
///     brass so the gold pops; over them a shading layer (darker bevels along the inner and outer edges, a light top
///     edge, each plate ±10 % brightness) and a gold glowing rim;
///  3. the bright band of the game's MagicGlow edge (MagicCircleEdge) on a ring over the plates, alpha 0.5;
///  4. the game shrine's MagicCone wall (its MagicCircleVfxWall mesh and gradient), low (0.35 m) and gold;
///  5. (Visual.ShrineStrokes, off) the 0.9.1 brushed ticks and hand, only when the shrine stands alone.
/// At the end the wall drops and the ring flashes (the wounds' ripple is WoundSystem's).
/// </summary>
internal sealed class ShrineVisual : IGrainVisual
{
    // the game's stone albedo is dark (about 80, 80, 64 of 255 where the windows sit; 0.9.2 capture: near-black plates):
    // x (2.0, 1.45, 0.8) gives about (0.62, 0.45, 0.20) before lighting
    private static readonly Color StoneTint = new(2.5f, 1.85f, 1.0f, 1f);     // 0.9.6: about (0.78, 0.57, 0.26), light warm brass
    private static readonly Color OwnTint = new(0.82f, 0.73f, 0.56f, 1f);      // the fallback ShrinePlate.png brass -> the same
    private static readonly Color RimGold = new(3.2f, 2.1f, 0.42f, 1f);
    private static readonly Color GapTint = new(1.0f, 0.78f, 0.35f, 1f);
    // 0.9.8 (AAA): gold at rest, not white: (1.0, 0.78, 0.35), its HDR glow kept low so bloom doesn't bleach it
    private static readonly Color GapGlow = new(1.2f, 0.94f, 0.42f, 1f);
    private static readonly Color EdgeTint = new(1.0f, 0.80f, 0.36f, 1f);
    private static readonly Color EdgeGlow = new(2.2f, 1.45f, 0.25f, 1f);
    private static readonly Color WallGold1 = new(3.0f, 2.05f, 0.4f, 1f);
    private static readonly Color WallGold2 = new(1.0f, 0.68f, 0.1f, 1f);
    private static readonly Color CoreTint = new(1.0f, 0.84f, 0.52f, 1f);
    private static readonly Color CoreGlow = new(0.6f, 0.42f, 0.12f, 1f);
    private static readonly Color HaloTint = new(1.0f, 0.74f, 0.25f, 1f);
    private static readonly Color HaloGlow = new(3.0f, 2.0f, 0.4f, 1f);

    // the plate ring (fractions of R): just outside the brass dial's markers (they end at 0.955 R)
    private const int Plates = 24;
    private const float PlateIn = 0.958f, PlateOut = 1.024f;
    private const float Notch = 0.4f, NotchHalf = 0.08f;

    // windows into the game's MagicCircle_b where its big plain stones are (UV centre), 0.13 x 0.045 of the texture
    private static readonly Vector2[] StoneWindows = { new(0.40f, 0.63f), new(0.69f, 0.55f), new(0.42f, 0.35f), new(0.70f, 0.38f) };
    private const float WinU = 0.13f, WinV = 0.045f;

    // the vanilla shrine's proportions (crawl): stones 7.14 m, edge plane 7.98 m, wall 3.034 x a 1.025 m mesh radius, 0.891 m tall
    private const float WallMeshRadius = 1.025f, WallMeshHeight = 0.891f, WallRadius = 0.95f, WallHeight = 0.35f;
    private const float Intro = 0.3f, EndTime = 0.5f;
    private const float HandLen = 0.62f, HandWidth = 0.2f, HubAt = 0.11f;

    /// <summary>Your own bubble (shake, rumble, full volume) or someone else's; set by LastGrainSystem or the brass dial.</summary>
    public bool Local = true;

    private readonly bool _border;  // framing the brass dial: no sounds or shake of its own, no strokes
    private readonly GameObject _root;
    private readonly Transform? _plates, _shade, _rim, _gap, _edge, _wall, _hand, _ticks;
    private readonly Material? _plateMat, _shadeMat, _rimMat, _gapMat, _edgeMat, _wallMat, _tickMat, _tickHalo, _handMat, _handHalo;
    private bool _playing, _loggedWall;
    private int _ticksDone;
    private float _lastT, _radius = 1f, _endAt = -1f, _tickAt = -10f;

    private static readonly List<ShrineVisual> Ending = new();
    private static Mesh? _gameUvPlates, _ownUvPlates, _shadeMesh, _rimMesh, _gapMesh, _edgeMesh;
    private static Texture2D? _band;
    private static bool _loggedParts;

    public bool Alive => _root != null;

    /// <param name="border">true: the frame of the brass dial (silent, no strokes); false: Last Grain's whole look.</param>
    public ShrineVisual(bool border = false)
    {
        _border = border;
        _root = new GameObject(border ? "HourglassMage_LastGrainBorder" : "HourglassMage_LastGrainShrine");
        UObject.DontDestroyOnLoad(_root);

        // 1. the gold band under the plates (MagicGlow on a soft band mask), seen through the gaps
        _band ??= Band();
        _gapMat = GameVfx.Glow("ShrineGap", _band, GapTint, GapGlow, 2501);
        _gapMesh ??= Annulus(PlateIn - 0.02f, PlateOut + 0.015f);
        if (_gapMat != null) _gap = MeshBuild.Part(_root.transform, "Gap", _gapMesh, _gapMat, new Vector3(0f, 0.02f, 0f));

        // 2. the plates: the game's lit MagicCircle material, its own in-memory albedo (MagicCircle_b) by window
        var stones = GameVfx.FindMaterial("Shader Graphs/MagicCircle", "MagicCircle_");
        Texture? albedo = stones != null && stones.HasProperty(Props.Id("_BaseMap")) ? stones.GetTexture(Props.Id("_BaseMap")) : null;
        string plateSource;
        if (stones != null && albedo != null)
        {
            _plateMat = new Material(stones) { name = "HourglassMage_ShrinePlates" };
            _plateMat.hideFlags = HideFlags.HideAndDontSave;
            SetColor(_plateMat, "_BaseColor", StoneTint);
            SetColor(_plateMat, "_Color", StoneTint);
            SetColor(_plateMat, "_EmissionColor", Color.black); // the glow is the rim layer's and the gap band's
            SetFloat(_plateMat, "_IntensityOverWrite", 0f);
            _gameUvPlates ??= PlateGrid("HourglassMage_ShrinePlates", gameUv: true, out _);
            _plates = MeshBuild.Part(_root.transform, "Plates", _gameUvPlates, _plateMat, new Vector3(0f, 0.035f, 0f));
            plateSource = $"the game's MagicCircle material, albedo '{albedo.name}' from memory";
        }
        else
        {
            _plateMat = Fx.TexturedMaterial("HourglassMage_ShrinePlatesFallback", TextureFiles.Texture("ShrinePlate.png"), OwnTint, 2000);
            _ownUvPlates ??= PlateGrid("HourglassMage_ShrinePlatesOwn", gameUv: false, out _);
            _plates = MeshBuild.Part(_root.transform, "Plates", _ownUvPlates, _plateMat, new Vector3(0f, 0.035f, 0f));
            plateSource = "FALLBACK ShrinePlate.png (no MagicCircle material or albedo in memory)";
        }

        // the shading (bevels, light top edge, per-plate brightness) and the gold rim: vertex colours on UI/Default
        _shadeMesh ??= PlateGrid("HourglassMage_ShrineShade", gameUv: false, out _, Shading);
        _shadeMat = Fx.TexturedMaterial("HourglassMage_ShrineShade", null, Color.white, 2503);
        if (_shadeMat != null) _shade = MeshBuild.Part(_root.transform, "Shade", _shadeMesh, _shadeMat, new Vector3(0f, 0.04f, 0f));
        _rimMesh ??= PlateGrid("HourglassMage_ShrineRim", gameUv: false, out _, Rim);
        _rimMat = Fx.TexturedMaterial("HourglassMage_ShrineRim", null, RimGold, 2504);
        // 0.9.6 (AAA: the plates read as a film strip, every one framed in gold): no per-plate outline; the gold is only
        // the glow in the gaps (the band under the plates)
        if (_rimMat != null && ModConfig.ShrinePlateRim.Value) _rim = MeshBuild.Part(_root.transform, "Rim", _rimMesh, _rimMat, new Vector3(0f, 0.045f, 0f));

        // 3. the edge plane (the game's magiccircle_edge material: MagicCircleEdge on MagicGlow)
        // 0.9.5: UNDER the plates (an earlier queue and below them: the opaque plates hide it, it shows in the gaps and
        // just outside), at 0.3 (0.9.4 capture: a wide pale band over the plates hid their detail)
        _edgeMat = GameVfx.Glow("ShrineEdge", GameVfx.Texture("MagicCircleEdge"), EdgeTint, EdgeGlow, 2499, edge: true);
        // 0.9.3: only the texture's bright band (radius 0.62-0.82 of it) on a ring over the plates, never the whole plane
        // (0.9.2 capture: the full plane washed the whole inside yellow, and white at the end flash)
        // 0.9.5 (AAA): from 0.05 m outside the plates' outer edge, 0.25 m wide, alpha 0.35, nothing over the plates
        float rad = Mathf.Max(1f, ModConfig.Radius.Value);
        float e0 = PlateOut + 0.05f / rad;
        _edgeMesh ??= BandRing(e0, e0 + 0.25f / rad, 0.31f, 0.41f);
        if (_edgeMat != null) _edge = MeshBuild.Part(_root.transform, "Edge", _edgeMesh, _edgeMat, new Vector3(0f, 0.025f, 0f));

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

        // 5. the 0.9.1 strokes, only alone and only when asked for
        if (!border && ModConfig.ShrineStrokes.Value)
        {
            _tickHalo = GameVfx.Glow("ShrineTickHalo", TextureFiles.Texture("ShrineTickGlow.png"), HaloTint, HaloGlow, 2505);
            _tickMat = GameVfx.Glow("ShrineTick", TextureFiles.Texture("ShrineTick.png"), CoreTint, CoreGlow, 2506);
            _handHalo = GameVfx.Glow("ShrineHandHalo", TextureFiles.Texture("ShrineHandGlow.png"), HaloTint, HaloGlow, 2507);
            _handMat = GameVfx.Glow("ShrineHand", TextureFiles.Texture("ShrineHand.png"), CoreTint, CoreGlow, 2508);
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
        }

        if (!_loggedParts)
        {
            _loggedParts = true;
            ModLog.Info($"Last Grain shrine {(border ? "border (around the brass dial)" : "(alone)")}: plates {plateSource}, shading {(_shade != null ? "yes" : "MISSING")}, " +
                        $"rim {(_rim != null ? "yes" : "MISSING")}, gap glow {(_gap != null ? "yes" : "MISSING")}, edge {(_edge != null ? "yes" : "MISSING")}, " +
                        $"wall {(_wall != null ? "game MagicCone" : "MISSING")}, strokes {(_ticks != null ? "yes" : "no")}.");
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
            if (!_border)
            {
                GrainFeel.Activation(pos, Local);
                GrainFeel.Shake(0.3f, 25f, 0.25f, pos, Local);
                if (Local) GrainFeel.Snapshot(true);
            }
        }

        int ticks = BrassTiming.Ticks(t, duration);
        while (_ticksDone < ticks)
        {
            _ticksDone++;
            _tickAt = now;
            if (!_border) GrainFeel.Tick(pos, Local, BrassTiming.FinalTick(rem));
        }

        float k = ModConfig.BubbleIntensity.Value * (Local ? 1f : 0.8f);
        // with the brass dial the border arrives with the dial's pop (its impact at 0.3 s)
        float intro = _border ? BrassTiming.EaseOut((t - BrassTiming.Impact) / Intro) : BrassTiming.EaseOut(t / Intro);
        _root.SetActive(intro > 0.001f);
        Layout(radius, intro, 1f);

        // gold pulses once a second (the shrine's Active clip: 0.5 -> 1 -> 0.5), brighter on each tick
        float tickPulse = Mathf.Exp(-(now - _tickAt) * 6f);
        float pulse = 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f);
        GameVfx.SetGlow(_gapMat, GapTint, GapGlow, (0.45f + 0.35f * pulse + 0.2f * tickPulse) * intro * k);
        // 0.9.20 (review: the start should land): a short gold flash on the rim and edge when the border arrives (0.3 s)
        float since = t - (_border ? BrassTiming.Impact : 0f);
        float beat = since >= 0f && since < 0.3f ? 1f - since / 0.3f : 0f;
        Fx.SetColor(_rimMat, RimGold * (0.55f + 0.45f * pulse + 0.6f * tickPulse + 4f * beat) * intro * k); // review: 1.6 read as only 10-15 % brighter
        Fx.SetColor(_shadeMat, new Color(1f, 1f, 1f, intro));
        GameVfx.SetGlow(_edgeMat, EdgeTint, EdgeGlow, (0.35f + 0.06f * pulse + 0.12f * tickPulse + 1.2f * beat) * intro * k);
        SetFloat(_wallMat, "_alpha", intro * k);
        GameVfx.SetGlow(_tickHalo, HaloTint, HaloGlow, (0.45f + 0.25f * pulse + 0.3f * tickPulse) * intro * k);
        GameVfx.SetGlow(_tickMat, CoreTint, CoreGlow, intro * k);
        GameVfx.SetGlow(_handHalo, HaloTint, HaloGlow, (0.55f + 0.25f * pulse) * intro * k);
        GameVfx.SetGlow(_handMat, CoreTint, CoreGlow, intro * k);
        if (_hand != null) _hand.localRotation = Quaternion.Euler(0f, -360f * Mathf.Clamp01(t / Mathf.Max(0.01f, duration)), 0f);

        if (!_loggedWall && t > 0.8f)
        {
            _loggedWall = true;
            var wr = _wall != null ? _wall.GetComponent<MeshRenderer>() : null;
            ModLog.Info(wr != null
                ? $"Last Grain shrine wall: renderer enabled {wr.enabled}, active {wr.gameObject.activeInHierarchy}, bounds {wr.bounds.center} size {wr.bounds.size}, " +
                  $"queue {(_wallMat != null ? _wallMat.renderQueue : -1)}, _alpha {(_wallMat != null && _wallMat.HasProperty(Props.Id("_alpha")) ? _wallMat.GetFloat(Props.Id("_alpha")) : -1f):0.##}."
                : "Last Grain shrine wall: not built (the game's MagicCircleVfxWall mesh or MagicCone material wasn't in memory).");
        }
    }

    /// <summary>Sizes the parts for <paramref name="radius"/>: <paramref name="grow"/> 0..1 (intro), <paramref name="wall"/> the wall's height share.</summary>
    private void Layout(float radius, float grow, float wall)
    {
        float s = radius * (0.92f + 0.08f * grow);
        foreach (var p in new[] { _plates, _shade, _rim, _gap, _edge })
            if (p != null)
                p.localScale = new Vector3(s, 1f, s);

        if (_wall != null)
        {
            float w = WallRadius * radius / WallMeshRadius;
            _wall.localScale = new Vector3(w, Mathf.Max(0.001f, WallHeight / WallMeshHeight * grow * wall), w);
        }

        if (_ticks != null)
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

        if (_hand != null)
        {
            float len = HandLen * radius * grow;
            for (int c = 0; c < _hand.childCount; c++)
            {
                var q = _hand.GetChild(c);
                q.localPosition = new Vector3(0f, q.localPosition.y, len * (0.5f - HubAt));
                q.localScale = new Vector3(HandWidth * radius, Mathf.Max(0.001f, len), 1f);
            }
        }
    }

    /// <summary>The bubble closed: the wall drops, the ring flashes (the wounds' ripple is WoundSystem's).</summary>
    public void Ended(Vector3 pos)
    {
        if (!_border)
        {
            GrainFeel.End(pos, Local);
            GrainFeel.Shake(0.3f, 25f, 0.25f, pos, Local);
            if (Local) GrainFeel.Snapshot(false);
        }

        _endAt = Time.time;
        if (!Ending.Contains(this)) Ending.Add(this);
    }

    public void Hide()
    {
        if (_root == null) return;
        if (_playing)
        {
            _playing = false;
            if (Local && !_border) GrainFeel.Snapshot(false);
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

            if (!v._root.activeSelf) v._root.SetActive(true);
            float k = ModConfig.BubbleIntensity.Value * (v.Local ? 1f : 0.8f);
            float drop = 1f - BrassTiming.EaseOut(u / 0.5f);        // the wall drops in the first 0.25 s
            v.Layout(v._radius, 1f, drop);
            float flash = u < 0.15f ? u / 0.15f : 1f - (u - 0.15f) / 0.85f;
            Fx.SetColor(v._rimMat, RimGold * (1f + 2.5f * flash) * (1f - u) * k);
            Fx.SetColor(v._shadeMat, new Color(1f, 1f, 1f, 1f - u));
            GameVfx.SetGlow(v._gapMat, Color.white, GapGlow * 2f, Mathf.Clamp01(0.6f + 0.4f * flash) * (1f - u) * k);
            GameVfx.SetGlow(v._edgeMat, Color.Lerp(EdgeTint, Color.white, 0.5f), EdgeGlow * 2f, Mathf.Clamp01(0.5f + 0.4f * flash) * (1f - u * u) * k);
            GameVfx.SetGlow(v._tickHalo, HaloTint, HaloGlow, (0.6f + 0.4f * flash) * (1f - u) * k);
            GameVfx.SetGlow(v._tickMat, CoreTint, CoreGlow, (1f - u) * k);
            GameVfx.SetGlow(v._handHalo, HaloTint, HaloGlow, (1f - u) * k);
            GameVfx.SetGlow(v._handMat, CoreTint, CoreGlow, (1f - u) * k);
            SetFloat(v._wallMat, "_alpha", drop * k);
            // the plates themselves sink away at the very end (the opaque stones can't fade)
            float sink = u < 0.7f ? 1f : 1f - (u - 0.7f) / 0.3f;
            if (v._plates != null) v._plates.localScale = new Vector3(v._plates.localScale.x, Mathf.Max(0.001f, sink), v._plates.localScale.z);
        }
    }

    // ---------------------------------------------------------------- the plate ring

    private static readonly float[] Cols = { 0f, 0.04f, 0.5f - NotchHalf, 0.5f, 0.5f + NotchHalf, 0.96f, 1f };
    private static readonly float[] Rows = { 0f, 0.07f, 0.16f, 0.78f, 0.85f, 0.9f, 0.94f, 1f };

    /// <summary>Per-vertex colour of the shading layer at (u, v) of plate p with brightness b (-0.1..0.1).</summary>
    private static Color32 Shading(int p, float b, float u, float v)
    {
        // darker bevels along the inner and outer edges, a light top edge just inside the outer bevel, the plate's tone in between
        // 0.9.6: lighter bevels (the 0.9.5 ones made dark boxes)
        if (v <= 0.0001f) return new Color32(60, 36, 10, 70);
        if (v < 0.1f) return new Color32(60, 36, 10, 30);
        if (Math.Abs(v - 0.85f) < 0.03f) return new Color32(255, 246, 214, 120);
        if (v > 0.99f) return new Color32(60, 36, 10, 80);
        if (v > 0.88f) return new Color32(60, 36, 10, 35);
        bool side = u < 0.05f || u > 0.95f;
        if (side) return new Color32(60, 36, 10, 25);
        return b < 0f ? new Color32(0, 0, 0, (byte)(255f * -b)) : new Color32(255, 240, 200, (byte)(255f * b));
    }

    /// <summary>Per-vertex colour of the gold rim layer: bright on the plate's outline, nothing inside.</summary>
    private static Color32 Rim(int p, float b, float u, float v)
    {
        bool edge = v <= 0.0001f || v >= 0.9999f || u <= 0.0001f || u >= 0.9999f;
        return new Color32(255, 255, 255, (byte)(edge ? 255 : 0));
    }

    /// <summary>
    /// 24 trapezoid plates on one ring (radius 1 = R) as small grids (<see cref="Cols"/> x <see cref="Rows"/>), seeded
    /// width (±15 %) and angle (±1°) jitter and a notch in the outer edge of every third plate. UVs: a window into the
    /// game's MagicCircle_b per plate (<paramref name="gameUv"/>) or 0..1 across the plate; optional vertex colours.
    /// </summary>
    private static Mesh PlateGrid(string name, bool gameUv, out int vertices, Func<int, float, float, float, Color32>? colour = null)
    {
        var rnd = new System.Random(1907);
        int nc = Cols.Length, nr = Rows.Length, per = nc * nr;
        var v = new Il2CppStructArray<Vector3>(Plates * per);
        var nor = new Il2CppStructArray<Vector3>(Plates * per);
        var tan = new Il2CppStructArray<Vector4>(Plates * per);
        var uv = new Il2CppStructArray<Vector2>(Plates * per);
        var col = colour != null ? new Il2CppStructArray<Color32>(Plates * per) : null;
        var tris = new Il2CppStructArray<int>(Plates * (nc - 1) * (nr - 1) * 6);
        float slot = 360f / Plates;
        int vi = 0, ti = 0;
        for (int p = 0; p < Plates; p++)
        {
            float share = 0.76f * (1f + (float)(rnd.NextDouble() * 0.5 - 0.25)); // 0.9.6: visible width jitter (±25 %)
            float centre = p * slot + slot / 2f + (float)(rnd.NextDouble() * 2.0 - 1.0);
            float bright = (float)(rnd.NextDouble() * 0.2 - 0.1);
            var win = StoneWindows[p % StoneWindows.Length] + new Vector2((float)(rnd.NextDouble() * 0.04 - 0.02), (float)(rnd.NextDouble() * 0.03 - 0.015));
            float a0 = centre - slot * share / 2f, a1 = centre + slot * share / 2f;
            bool notched = p % 3 == 0;
            int b = vi;
            for (int c = 0; c < nc; c++)
            {
                float a = (a0 + (a1 - a0) * Cols[c]) * Mathf.Deg2Rad;
                float sx = Mathf.Sin(a), cz = Mathf.Cos(a);
                float rOut = notched && c == 3 ? PlateOut - (PlateOut - PlateIn) * Notch : PlateOut;
                var tangent = new Vector4(cz, 0f, -sx, 1f);
                for (int r = 0; r < nr; r++)
                {
                    float rr = PlateIn + (rOut - PlateIn) * Rows[r];
                    float vv = (rr - PlateIn) / (PlateOut - PlateIn);
                    v[vi] = new Vector3(sx * rr, 0f, cz * rr);
                    uv[vi] = gameUv ? new Vector2(win.x + (Cols[c] - 0.5f) * WinU, win.y + (vv - 0.5f) * WinV) : new Vector2(Cols[c], vv);
                    nor[vi] = Vector3.up;
                    tan[vi] = tangent;
                    if (col != null) col[vi] = colour!(p, bright, Cols[c], Rows[r]);
                    vi++;
                }
            }

            for (int c = 0; c < nc - 1; c++)
                for (int r = 0; r < nr - 1; r++)
                {
                    int i0 = b + c * nr + r, i1 = i0 + 1, j0 = i0 + nr, j1 = j0 + 1; // angle grows clockwise seen from above
                    tris[ti++] = i0;
                    tris[ti++] = i1;
                    tris[ti++] = j0;
                    tris[ti++] = j0;
                    tris[ti++] = i1;
                    tris[ti++] = j1;
                }
        }

        var m = MeshBuild.New(name);
        m.vertices = v;
        m.normals = nor;
        m.tangents = tan;
        m.uv = uv;
        if (col != null) m.colors32 = col;
        m.triangles = tris;
        m.RecalculateBounds();
        vertices = vi;
        return m;
    }

    private static void FlatQuad(Transform parent, string name, Material? m, float y)
    {
        if (m == null) return;
        var q = Fx.Primitive(PrimitiveType.Quad, name, parent, m);
        q.transform.localPosition = new Vector3(0f, y, 0f);
        q.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
    }

    private static void SetFloat(Material? m, string p, float v)
    {
        if (m != null && m.HasProperty(Props.Id(p))) m.SetFloat(Props.Id(p), v);
    }

    private static void SetColor(Material? m, string p, Color c)
    {
        if (m != null && m.HasProperty(Props.Id(p))) m.SetColor(Props.Id(p), c);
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

    /// <summary>
    /// A flat ring (radius 1 = R) from <paramref name="r0"/> to <paramref name="r1"/> whose UVs take the radial band
    /// <paramref name="t0"/>..<paramref name="t1"/> (texture half-widths) of a round texture centred at 0.5.
    /// </summary>
    private static Mesh BandRing(float r0, float r1, float t0, float t1)
    {
        const int n = 128;
        var v = new Il2CppStructArray<Vector3>((n + 1) * 2);
        var uv = new Il2CppStructArray<Vector2>((n + 1) * 2);
        var tris = new Il2CppStructArray<int>(n * 6);
        for (int k = 0; k <= n; k++)
        {
            float a = 2f * Mathf.PI * k / n, sx = Mathf.Sin(a), cz = Mathf.Cos(a);
            v[k * 2] = new Vector3(sx * r0, 0f, cz * r0);
            v[k * 2 + 1] = new Vector3(sx * r1, 0f, cz * r1);
            uv[k * 2] = new Vector2(0.5f + sx * t0, 0.5f + cz * t0);
            uv[k * 2 + 1] = new Vector2(0.5f + sx * t1, 0.5f + cz * t1);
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

        var m = MeshBuild.New("HourglassMage_ShrineEdge");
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
