namespace SpellBrigadeHourglassMage.Game;

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Core;
using SpellBrigadeHourglassMage.Spell;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// Last Grain look "D" (0.8.0, Stefan's pick): a solid painted brass clock frame over an old-photo sepia interior.
/// Bottom to top: a multiply sepia disc (+ a faint warm add), the game's brushy MagicCircleEdge sitting on the frame,
/// the brass frame (painted with the Sawblade's own gold material, dark outline, light and dark painted bands, a thin
/// inner ring), 12 chunky lozenge markers, one long hand with a counterweight and a spade tip trailing a soft wedge,
/// and sand orbiting backwards. The timeline (anticipation, impact, ticks, release) is <see cref="BrassTiming"/>;
/// this class also fires the feel at those moments (<see cref="GrainFeel"/>). Everything is built at radius 1 and
/// scaled by the live radius. Other players' bubbles: no shake or rumble, half-volume sounds, edge and wedge at 0.8.
/// </summary>
internal sealed class BrassDialVisual : IGrainVisual
{
    private static readonly Color Sepia = new(1.0f, 0.86f, 0.62f, 1f);
    private static readonly Color Warm = new(0.06f, 0.04f, 0.0f, 1f);
    private static readonly Color SepiaTone = new(0.60f, 0.50f, 0.36f, 1f);
    private static readonly Color EdgeTint = new(1.0f, 0.80f, 0.38f, 1f);
    private static readonly Color Outline = new(0.24f, 0.12f, 0.03f, 1f); // darker (0.7.17 review: the frame must read as painted and solid)
    private static readonly Color Brass = new(0.93f, 0.72f, 0.28f, 1f);
    private static readonly Color Light = new(1f, 0.95f, 0.75f, 1f);
    private static readonly Color Shade = new(0.35f, 0.18f, 0.05f, 1f);
    private static readonly Color WarmGold = new(0.95f, 0.62f, 0.18f, 1f); // nudges the outer ring towards the markers' gold
    private static readonly Color FlashCol = new(1f, 0.95f, 0.75f, 1f);
    private const float Thick = 0.003f; // frame thickness at radius 1 (about 2 cm at 7.8 m): a near-flat ring

    /// <summary>Set by LastGrainSystem: your own bubble (shake, rumble, full volume) or someone else's.</summary>
    public bool Local
    {
        get => _local;
        set
        {
            _local = value;
            if (_border != null) _border.Local = value;
        }
    }

    private bool _local = true;

    /// <summary>0.9.2: the shrine border around the dial (Visual.ShrineBorder); the dial's own frame and edge are hidden for it.</summary>
    private readonly ShrineVisual? _border;

    private readonly GameObject _root;       // at the centre, unscaled
    private readonly Transform _dial;        // flat, scaled by the radius: everything built at radius 1
    private readonly SoftDiscMesh _sepiaDisc, _warmDisc, _toneDisc;
    private readonly Transform _sepiaT, _warmT, _toneT, _edgeT, _handPivot, _shockT, _flashT;
    private readonly Material? _sepia, _warm, _tone, _edge, _wedge, _shock, _flash, _lightBand, _shadeBand, _warmGold;
    private readonly ParticleSystem? _orbit, _suck, _burst, _tick, _sparkles;
    private readonly float _orbitRate, _suckRate, _sparkleRate;
    private readonly GameObject? _fx;
    private bool _impactDone;
    private int _ticksDone;
    private bool _playing;
    private Vector3 _lastPos;
    private float _lastT;

    public bool Alive => _root != null;

    public BrassDialVisual()
    {
        _root = new GameObject("HourglassMage_LastGrainBrass");
        _dial = new GameObject("Dial").transform;
        _dial.SetParent(_root.transform, false);
        _dial.localRotation = Quaternion.Euler(90f, 0f, 0f); // local XY on the ground, local -Z (front faces) up

        // 1. sepia interior: multiply disc + faint warm add (both slightly above the ground). Real disc meshes with the
        //    soft edge in vertex colour, never quads (0.7.16 drew a tinted square: the build has no alpha-modulate variant
        //    of the particle shader, so a quad's corners were multiplied too). The multiply's own colour goes into the
        //    vertex colours (white at the rim = the ground untouched), the material stays white.
        _sepia = ParticleMat("BrassSepia", null, multiply: true, 3000);
        _sepiaDisc = new SoftDiscMesh("HourglassMage_BrassSepiaDisc");
        _sepiaT = FlatDisc("Sepia", _sepiaDisc, _sepia, 0.02f);
        SetCol(_sepia, Color.white);
        _warm = ParticleMat("BrassWarm", null, multiply: false, 3001);
        _warmDisc = new SoftDiscMesh("HourglassMage_BrassWarmDisc");
        _warmDisc.SetColors(Color.white, new Color(1f, 1f, 1f, 0f));
        _warmT = FlatDisc("Warm", _warmDisc, _warm, 0.019f);
        // multiply can't turn green grass brown: an alpha-blended sepia mid-tone on top does (0.8.0 review v3), its
        // alpha mottled by noise so it isn't flat. The game has no shader that reads the screen for a real desaturate.
        _tone = ParticleMat("BrassTone", NoisyDisc(), multiply: false, 3001, alphaBlend: true);
        _toneDisc = new SoftDiscMesh("HourglassMage_BrassToneDisc");
        _toneDisc.SetColors(Color.white, new Color(1f, 1f, 1f, 0f));
        _toneT = FlatDisc("Tone", _toneDisc, _tone, 0.021f);

        // 2. the game's brushy edge: only its bright band (texture radius 0.62-0.82, peak 0.73) on a ring mesh over the
        //    frame, so nothing washes inwards (0.8.0 review: the whole texture made a wide cream band)
        _edge = GameVfx.Glow("BrassEdge", GameVfx.Texture("MagicCircleEdge") ?? GameVfx.Texture("ps_circle_soft_outline"), EdgeTint, EdgeTint, 3002, edge: true)
                ?? Fx.TexturedMaterial("HourglassMage_BrassEdge", GameVfx.Texture("ps_circle_soft_outline"), EdgeTint, 3002);

        var edgeMesh = MeshBuild.New("Brass_Edge");
        RadialRing(edgeMesh, 0.95f, 1.02f, 0.31f, 0.41f, 96);
        _edgeT = MeshBuild.Part(_dial, "Edge", edgeMesh, _edge, new Vector3(0f, 0f, -Thick - 0.002f));

        // 3. brass frame: outline, painted ring, painted bands, thin inner ring
        var paint = SpellMaterials.Sawblade("BrassFrame", 3003);
        var outline = Fx.TexturedMaterial("HourglassMage_BrassOutline", null, Outline, 3003);
        _lightBand = Fx.TexturedMaterial("HourglassMage_BrassLight", null, new Color(Light.r, Light.g, Light.b, 0.18f), 3004);
        _shadeBand = Fx.TexturedMaterial("HourglassMage_BrassShade", null, new Color(Shade.r, Shade.g, Shade.b, 0.35f), 3004);
        // 0.7.17 in-game review: the frame read as a thin pale line, so 1.5x wider (0.055 R) with a wider dark outline
        float rc = 0.98f, hw = 0.0275f;
        Flat("FrameOutline", Shapes.Arc(rc - hw - 0.009f, rc + hw + 0.009f, 1f, 96), outline, Thick / 2f + 0.001f);
        // an opaque brass base under the painted ring (0.7.19 capture: the frame read as a thin translucent orange line)
        var brassBase = Fx.TexturedMaterial("HourglassMage_BrassBase", null, new Color(0.72f, 0.50f, 0.20f, 1f), 3003);
        Flat("FrameBase", Shapes.Arc(rc - hw, rc + hw, 1f, 96), brassBase, Thick / 2f + 0.0005f);
        Solid("Frame", Solids.Tube(rc + hw, rc - hw, Thick, 96), paint, rc - hw, rc + hw);
        _warmGold = Fx.TexturedMaterial("HourglassMage_BrassWarmGold", null, new Color(WarmGold.r, WarmGold.g, WarmGold.b, 0.22f), 3004);
        Flat("FrameWarm", Shapes.Arc(rc - hw, rc + hw, 1f, 96), _warmGold, -Thick / 2f - 0.0005f);
        Flat("FrameLight", ArcFrom(rc - hw, rc + hw, 0.75f, 0.25f), _lightBand, -Thick / 2f - 0.001f);
        Flat("FrameShade", ArcFrom(rc - hw, rc + hw, 0.25f, 0.25f), _shadeBand, -Thick / 2f - 0.001f);
        Flat("InnerOutline", Shapes.Arc(0.8f - 0.006f - 0.004f, 0.8f + 0.006f + 0.004f, 1f, 96), outline, Thick / 2f + 0.001f);
        Solid("InnerRing", Solids.Tube(0.806f, 0.794f, Thick * 0.6f, 96), paint, 0.794f, 0.806f);

        // 4. twelve chunky lozenge markers pointing inwards
        for (int k = 0; k < 12; k++)
        {
            bool big = k % 3 == 0;
            // twice the width of the 0.7.18 markers and 1.6x their length (double length would run into the inner ring)
            float len = big ? 0.29f : 0.17f, w = big ? 0.156f : 0.096f;
            var poly = Lozenge(0.955f, len, w);
            var holder = new GameObject($"Marker{k}").transform;
            holder.SetParent(_dial, false);
            holder.localRotation = Quaternion.Euler(0f, 0f, -30f * k);
            Solid($"MarkerOutline{k}", Solids.Prism(Grow(poly, 0.009f), Thick * 0.5f), outline, 0.955f - len, 0.955f, holder, Thick * 0.3f);
            Solid($"Marker{k}", Solids.Prism(poly, Thick), paint, 0.955f - len, 0.955f, holder);
        }

        // 5. one long hand: counterweight ring, tapered shaft, spade tip, and a soft wedge trailing 40° behind it
        _handPivot = new GameObject("HandPivot").transform;
        _handPivot.SetParent(_dial, false);
        const float L = 0.76f;
        _wedge = ParticleMat("BrassWedge", null, multiply: false, 3005);
        var wedgeMesh = MeshBuild.New("Brass_Wedge");
        GradientWedge(wedgeMesh, 0.04f, L, 40f, 24);
        MeshBuild.Part(_handPivot, "Wedge", wedgeMesh, _wedge, new Vector3(0f, 0f, -0.0005f));
        var hand = HandShape(L);
        Solid("HandOutline", Solids.Prism(Grow(hand, 0.006f), Thick * 0.5f), outline, 0f, L, _handPivot, Thick * 0.3f);
        Solid("Hand", Solids.Prism(hand, Thick), paint, 0f, L, _handPivot);
        var cw = Solids.Tube(0.05f, 0.026f, Thick, 32);
        Offset(cw, 0f, -0.16f * L);
        Solid("Counterweight", cw, paint, 0.026f, 0.05f, _handPivot);
        Solid("Hub", Solids.Disc(0.035f, Thick * 1.2f, 16), paint, 0f, 0.035f, _handPivot);

        // impact shockwave (ground) and the white-gold flash on the hourglass (camera-facing)
        // never a null texture on a quad: that draws the whole quad (the square at the start in 0.7.21)
        var ring = (Texture)(GameVfx.Texture("ps_circle_soft_outline") ?? GameVfx.Texture("ps_circle_soft")) ?? RingTex();
        _shock = ParticleMat("BrassShock", ring, multiply: false, 3006);
        _shockT = FlatQuad("Shock", _shock, 2f, 0.03f);
        _flash = ParticleMat("BrassFlash", (Texture)GameVfx.Texture("ps_circle_soft") ?? SoftDisc(), multiply: false, 3010);
        var fq = Fx.Primitive(PrimitiveType.Quad, "Flash", _root.transform, _flash);
        _flashT = fq.transform;

        // 6. sand: the mod's bundle effects (orbit, suck-in, burst, tick, sparkles) without the old dial meshes
        if (VfxBundle.Ready && VfxBundle.Dial != null)
        {
            try
            {
                _fx = VfxBundle.Spawn(VfxBundle.Dial, _root.transform);
                for (int i = 0; i < _fx.transform.childCount; i++)
                {
                    var c = _fx.transform.GetChild(i);
                    if (c.name != "FX") c.gameObject.SetActive(false);
                }

                var fx = _fx.transform.Find("FX");
                ParticleSystem? P(string n) => fx?.Find(n)?.GetComponent<ParticleSystem>();
                _orbit = P("SandOrbit");
                _suck = P("OutroSuck");
                _burst = P("UnfoldBurst");
                _tick = P("TickFlash");
                _sparkles = P("RimSparkles");
                var sand = new Color(0.95f, 0.78f, 0.42f, 1f);
                foreach (var ps in new[] { _orbit, _suck, _burst, _tick, _sparkles })
                {
                    var pr = ps != null ? ps.GetComponent<ParticleSystemRenderer>() : null;
                    if (pr == null || pr.sharedMaterial == null) continue;
                    var pm = new Material(pr.sharedMaterial) { name = "HourglassMage_Brass_" + ps!.gameObject.name };
                    pm.hideFlags = HideFlags.HideAndDontSave;
                    if (pm.HasProperty(Props.Id("_BaseColor"))) pm.SetColor(Props.Id("_BaseColor"), sand);
                    pr.sharedMaterial = pm;
                }

                if (_burst != null)
                {
                    var bm = _burst.main;
                    bm.maxParticles = Math.Max(1, bm.maxParticles / 2); // the unfold burst: half as many grains
                }

                _orbitRate = _orbit != null ? _orbit.emission.rateOverTimeMultiplier : 0f;
                _suckRate = _suck != null ? _suck.emission.rateOverTimeMultiplier : 0f;
                _sparkleRate = _sparkles != null ? _sparkles.emission.rateOverTimeMultiplier : 0f;
            }
            catch (Exception ex)
            {
                ModLog.ErrorThrottled("brass-fx", ex, Time.realtimeSinceStartup, 30f);
            }
        }

        // 0.9.6 (AAA: dozens of small orange dots on the ground inside the zone): no particle emitters inside Last Grain
        // (Visual.DialParticles, off). The bundle's FX (sand orbit, suck-in, unfold burst, tick flash, rim sparkles) go,
        // and the code fallback orbit isn't made
        if (!ModConfig.DialParticles.Value)
        {
            var removed = new List<string>();
            foreach (var ps in new[] { _orbit, _suck, _burst, _tick, _sparkles })
                if (ps != null)
                    removed.Add(ps.gameObject.name);
            if (_fx != null) UObject.Destroy(_fx);
            _fx = null;
            _orbit = _suck = _burst = _tick = _sparkles = null;
            ModLog.InfoOnce("dial-particles-off", $"Last Grain: no particle emitters inside the zone (removed: {(removed.Count > 0 ? string.Join(", ", removed) : "none")}, and the code sand orbit isn't made).");
        }
        else if (_orbit == null)
        {
            _orbit = Fx.Sand(_root.transform, "BrassSandOrbit", 1f, 30f, 0f, 0.14f, new Color(0.95f, 0.78f, 0.42f, 1f), ParticleSystemShapeType.Circle, 1.2f, speed: 0.1f);
            _orbitRate = 30f;
        }

        if (ModConfig.ShrineBorder.Value)
        {
            try
            {
                _border = new ShrineVisual(border: true);
                // the border replaces the painted frame ring and its brushy edge; the inside (sepia, inner ring,
                // markers, hand, sand) stays exactly as it was
                foreach (var n in new[] { "FrameOutline", "FrameBase", "Frame", "FrameWarm", "FrameLight", "FrameShade", "Edge" })
                {
                    var part = _dial.Find(n);
                    if (part != null) part.gameObject.SetActive(false);
                }
            }
            catch (Exception ex)
            {
                ModLog.Error($"Shrine border failed ({ex.Message}); the brass frame stays.");
                _border = null;
            }
        }

        StopFx();
        _root.SetActive(false);
        ModLog.InfoOnce("brass-dial", $"Last Grain dial: BrassSepia (painted frame {(paint != null && paint.shader != null ? paint.shader.name : "none")}, " +
                                      $"sepia {(_sepia != null && _sepia.shader != null ? _sepia.shader.name : "none")}, sand {(_fx != null ? "bundle" : "code")}).");
    }

    // ---------------------------------------------------------------- per frame

    public void Show(Vector3 pos, float radius, float elapsed, float remaining, float now)
    {
        if (!_root.activeSelf) _root.SetActive(true);
        _border?.Show(pos, radius, elapsed, remaining, now);
        _lastPos = pos;
        float t = elapsed, rem = remaining, duration = t + rem;
        float intensity = ModConfig.BubbleIntensity.Value * (Local ? 1f : 0.8f);
        float scale = BrassTiming.Scale(t, rem);
        float fade = BrassTiming.Fade(rem) * intensity;
        float sepiaF = BrassTiming.Sepia(t, rem);
        float dark = BrassTiming.Darken(t);
        _root.transform.position = pos;

        // restarted while open (Ctrl+G again): replay the whole timeline
        if (_playing && t < _lastT - 0.05f)
        {
            StopFx();
            _playing = false;
        }

        _lastT = t;
        if (!_playing)
        {
            _playing = true;
            _impactDone = false;
            _ticksDone = 0;
            _suck?.Play();
            GrainFeel.Activation(pos, Local);
            if (Local) GrainFeel.Snapshot(true);
        }

        // the dial (frame, markers, hand, edge) scales with the pop and the release shrink
        float r = radius * Mathf.Max(0.0001f, scale);
        _dial.localScale = new Vector3(r, r, r);
        _dial.gameObject.SetActive(scale > 0.001f);

        // sepia: full radius during the anticipation (darkening), then with the dial
        float sr = t < BrassTiming.Impact ? radius : r;
        _sepiaT.localScale = new Vector3(sr * 2f, sr * 2f, 1f);
        _warmT.localScale = _sepiaT.localScale;
        _toneT.localScale = _sepiaT.localScale;
        float strength = ModConfig.SepiaStrength.Value / 0.7f;
        var grey = new Color(1f - dark, 1f - dark, 1f - dark, 1f);
        var tint = Color.Lerp(grey, Sepia, sepiaF);
        // 0.8.0 review: 0.55 read as a cream wash; the grass must stay clearly visible (an aged photo of the same ground)
        float alpha = Mathf.Clamp01(Mathf.Lerp(dark > 0f ? 1f : 0f, 0.32f * strength, sepiaF) * BrassTiming.Fade(rem));
        // multiply by lerp(white, tint, alpha) inside R, by exactly white at the rim (outside R nothing is drawn)
        var mul = Color.Lerp(Color.white, tint, alpha);
        _sepiaDisc.SetColors(new Color(mul.r, mul.g, mul.b, 1f), Color.white);
        _sepiaT.gameObject.SetActive(alpha > 0.002f);
        SetCol(_warm, new Color(Warm.r, Warm.g, Warm.b, 0.35f * sepiaF * strength * BrassTiming.Fade(rem)));
        SetCol(_tone, new Color(SepiaTone.r, SepiaTone.g, SepiaTone.b, Mathf.Clamp01(0.35f * strength * sepiaF * BrassTiming.Fade(rem))));

        // edge: alpha 0.12 (+ the tick pulse), turning slowly
        float edgeA = (0.12f + BrassTiming.EdgePulse(t, duration)) * fade;
        GameVfx.SetGlow(_edge, EdgeTint, EdgeTint, edgeA);
        if (_edge != null && !_edge.HasProperty(Props.Id("_EmmisionColor"))) SetCol(_edge, new Color(EdgeTint.r, EdgeTint.g, EdgeTint.b, edgeA));
        _edgeT.localRotation = Quaternion.Euler(0f, 0f, now * 10f);

        // the hand: clockwise angle from 12 (negative = backwards); local Z on the flat dial turns the other way
        _handPivot.localRotation = Quaternion.Euler(0f, 0f, -BrassTiming.HandAngle(t, rem));
        SetCol(_wedge, new Color(1f, 0.85f, 0.45f, fade)); // the wedge's own vertex alpha fades 0.25 -> 0
        SetCol(_lightBand, new Color(Light.r, Light.g, Light.b, 0.18f * fade));
        SetCol(_warmGold, new Color(WarmGold.r, WarmGold.g, WarmGold.b, 0.22f * fade));
        SetCol(_shadeBand, new Color(Shade.r, Shade.g, Shade.b, 0.35f * fade));

        // impact: flash on the hourglass, shockwave, dust, shake, rumble
        if (!_impactDone && t >= BrassTiming.Impact)
        {
            _impactDone = true;
            _suck?.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            _burst?.Play();
            _orbit?.Play();
            _sparkles?.Play();
            GrainFeel.Shake(0.4f, 25f, 0.3f, pos, Local);
            GrainFeel.Rumble(0.5f, 0.15f, Local);
        }

        float flash = BrassTiming.Flash(t);
        _flashT.gameObject.SetActive(flash > 0f);
        if (flash > 0f)
        {
            _flashT.position = pos + Vector3.up * 2.0f;
            var cam = Camera.main;
            if (cam != null) _flashT.rotation = cam.transform.rotation;
            float fs = 1.2f + 1.2f * (1f - flash);
            _flashT.localScale = new Vector3(fs, fs, 1f);
            SetCol(_flash, new Color(FlashCol.r, FlashCol.g, FlashCol.b, flash));
        }

        var (shockR, shockA) = BrassTiming.Shock(t);
        _shockT.gameObject.SetActive(shockA > 0f);
        if (shockA > 0f)
        {
            _shockT.localScale = new Vector3(radius * shockR * 2f, radius * shockR * 2f, 1f);
            SetCol(_shock, new Color(1f, 0.88f, 0.55f, shockA * 0.8f));
        }

        // ticks: sound (final-seconds variant in the last 3 s) and the bundle's tick flash
        int ticks = BrassTiming.Ticks(t, duration);
        while (_ticksDone < ticks)
        {
            _ticksDone++;
            GrainFeel.Tick(pos, Local, BrassTiming.FinalTick(rem));
            _tick?.Play();
        }

        // sand: orbit backwards between 0.5 and 1 R at 0.8x, suck in during the anticipation and the release
        float release = BrassTiming.ReleaseProgress(rem);
        // 0.7.17 in-game review: the sand around Horatio was noisy: half the particles, kept within about 0.5 R
        Radius(_orbit, 0.45f * r);
        Rate(_orbit, _orbitRate * 0.4f * fade * (1f - release) * radius / 6f);
        Radius(_suck, 0.5f * (t < BrassTiming.Impact ? radius : r));
        if (release > 0f && _suck != null && !_suck.isPlaying) _suck.Play();
        Rate(_suck, _suckRate * 0.5f * radius / 6f);
        Radius(_sparkles, 0.97f * r);
        Rate(_sparkles, _sparkleRate * 0.5f * fade * radius / 6f);
        Radius(_burst, 0.15f * radius);
        Radius(_tick, r);
    }

    /// <summary>The bubble closed: end flash, small shake and the clunk (the visual itself is hidden right after).</summary>
    public void Ended(Vector3 pos)
    {
        GrainFeel.End(pos, Local);
        GrainFeel.Shake(0.3f, 25f, 0.25f, pos, Local);
        if (Local) GrainFeel.Snapshot(false);
        EndFlashes.Add((pos + Vector3.up * 2.0f, Time.time, Local ? 1f : 0.8f));
        _border?.Ended(pos);
    }

    public void Hide()
    {
        _border?.Hide();
        if (_root == null) return;
        if (_playing)
        {
            StopFx();
            _playing = false;
            if (Local) GrainFeel.Snapshot(false);
        }

        if (_root.activeSelf) _root.SetActive(false);
    }

    public void Destroy()
    {
        _border?.Destroy();
        if (_root != null) UObject.Destroy(_root);
    }

    private void StopFx()
    {
        foreach (var ps in new[] { _orbit, _suck, _burst, _tick, _sparkles })
            if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
    }

    // ---------------------------------------------------------------- end flashes (live on after the dial hides)

    private static readonly List<(Vector3 Pos, float Start, float Strength)> EndFlashes = new();
    private static readonly List<Transform> FlashPool = new();
    private static Material? _endFlashMat;

    /// <summary>Every frame from LastGrainSystem: the 0.2 s flashes left by closing bubbles.</summary>
    public static void TickFlashes(float now)
    {
        if (EndFlashes.Count == 0)
        {
            foreach (var f in FlashPool) if (f != null && f.gameObject.activeSelf) f.gameObject.SetActive(false);
            return;
        }

        _endFlashMat ??= ParticleMat("BrassEndFlash", (Texture)GameVfx.Texture("ps_circle_soft") ?? SoftDisc(), multiply: false, 3010);
        while (FlashPool.Count < EndFlashes.Count)
        {
            var go = Fx.Primitive(PrimitiveType.Quad, "HourglassMage_EndFlash", null!, _endFlashMat);
            UObject.DontDestroyOnLoad(go);
            FlashPool.Add(go.transform);
        }

        var cam = Camera.main;
        for (int i = EndFlashes.Count - 1; i >= 0; i--)
            if (now - EndFlashes[i].Start > 0.2f) EndFlashes.RemoveAt(i);
        for (int i = 0; i < FlashPool.Count; i++)
        {
            var f = FlashPool[i];
            if (f == null) continue;
            if (i >= EndFlashes.Count) { f.gameObject.SetActive(false); continue; }
            var (p, start, strength) = EndFlashes[i];
            float u = (now - start) / 0.2f;
            f.gameObject.SetActive(true);
            f.position = p;
            if (cam != null) f.rotation = cam.transform.rotation;
            float s = 1.4f + 1.6f * u;
            f.localScale = new Vector3(s, s, 1f);
            SetCol(_endFlashMat, new Color(FlashCol.r, FlashCol.g, FlashCol.b, (1f - u) * strength));
        }
    }

    // ---------------------------------------------------------------- building blocks

    /// <summary>A <see cref="SoftDiscMesh"/> lying on the ground (radius 0.5, scaled like the old unit quads).</summary>
    private Transform FlatDisc(string name, SoftDiscMesh disc, Material? m, float y)
    {
        if (m != null && m.HasProperty(Props.Id("_Cull"))) m.SetFloat(Props.Id("_Cull"), 0f); // either side up draws
        var t = MeshBuild.Part(_root.transform, name, disc.Mesh, m, new Vector3(0f, y, 0f));
        t.localRotation = Quaternion.Euler(90f, 0f, 0f);
        t.localScale = new Vector3(2f, 2f, 1f);
        return t;
    }

    private Transform FlatQuad(string name, Material? m, float size, float y)
    {
        var go = Fx.Primitive(PrimitiveType.Quad, name, _root.transform, m);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localPosition = new Vector3(0f, y, 0f);
        go.transform.localScale = new Vector3(size, size, 1f);
        return go.transform;
    }

    private Transform Flat(string name, (float[] Xy, int[] Tris) shape, Material? m, float z, Transform? parent = null)
    {
        var mesh = MeshBuild.New("Brass_" + name);
        MeshBuild.Fill(mesh, shape);
        return MeshBuild.Part(parent ?? _dial, name, mesh, m, new Vector3(0f, 0f, z));
    }

    private void Solid(string name, Solids.Mesh s, Material? m, float inner, float outer, Transform? parent = null, float z = 0f)
    {
        var mesh = MeshBuild.Painted("Brass_" + name, s, inner, outer, Thick / 2f);
        MeshBuild.Part(parent ?? _dial, name, mesh, m, new Vector3(0f, 0f, z));
    }

    /// <summary>
    /// A ring from <paramref name="r0"/> to <paramref name="r1"/> whose UVs show only texture radii
    /// <paramref name="t0"/>..<paramref name="t1"/> (of 0.5) of a round texture: one band of it, stretched over the ring.
    /// </summary>
    private static void RadialRing(Mesh mesh, float r0, float r1, float t0, float t1, int segs)
    {
        var v = new Il2CppStructArray<Vector3>((segs + 1) * 2);
        var uv = new Il2CppStructArray<Vector2>((segs + 1) * 2);
        var tris = new Il2CppStructArray<int>(segs * 6);
        for (int i = 0; i <= segs; i++)
        {
            float a = i * Mathf.PI * 2f / segs, sx = Mathf.Sin(a), cy = Mathf.Cos(a);
            v[i * 2] = new Vector3(sx * r0, cy * r0, 0f);
            v[i * 2 + 1] = new Vector3(sx * r1, cy * r1, 0f);
            uv[i * 2] = new Vector2(0.5f + sx * t0, 0.5f + cy * t0);
            uv[i * 2 + 1] = new Vector2(0.5f + sx * t1, 0.5f + cy * t1);
        }

        for (int i = 0; i < segs; i++)
        {
            int a = i * 2, b = a + 1, c = a + 2, d = a + 3; // a, c inner; b, d outer; clockwise seen from -Z
            tris[i * 6] = a; tris[i * 6 + 1] = b; tris[i * 6 + 2] = d;
            tris[i * 6 + 3] = a; tris[i * 6 + 4] = d; tris[i * 6 + 5] = c;
        }

        mesh.vertices = v;
        mesh.uv = uv;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
    }

    /// <summary>The hand's trailing wedge: alpha 0.25 at the hand, fading to 0 over <paramref name="degrees"/> clockwise (vertex colours).</summary>
    private static void GradientWedge(Mesh mesh, float r0, float r1, float degrees, int segs)
    {
        var v = new Il2CppStructArray<Vector3>((segs + 1) * 2);
        var col = new Il2CppStructArray<Color32>((segs + 1) * 2);
        var uv = new Il2CppStructArray<Vector2>((segs + 1) * 2);
        var tris = new Il2CppStructArray<int>(segs * 6);
        for (int i = 0; i <= segs; i++)
        {
            float f = (float)i / segs, a = f * degrees * Mathf.Deg2Rad, sx = Mathf.Sin(a), cy = Mathf.Cos(a);
            byte alpha = (byte)Mathf.RoundToInt(255f * 0.25f * (1f - f) * (1f - f));
            v[i * 2] = new Vector3(sx * r0, cy * r0, 0f);
            v[i * 2 + 1] = new Vector3(sx * r1, cy * r1, 0f);
            col[i * 2] = new Color32(255, 255, 255, (byte)(alpha / 3));
            col[i * 2 + 1] = new Color32(255, 255, 255, alpha);
            uv[i * 2] = new Vector2(0.5f, 0.5f);
            uv[i * 2 + 1] = new Vector2(0.5f, 0.5f);
        }

        for (int i = 0; i < segs; i++)
        {
            int a = i * 2, b = a + 1, c = a + 2, d = a + 3;
            tris[i * 6] = a; tris[i * 6 + 1] = b; tris[i * 6 + 2] = d;
            tris[i * 6 + 3] = a; tris[i * 6 + 4] = d; tris[i * 6 + 5] = c;
        }

        mesh.vertices = v;
        mesh.colors32 = col;
        mesh.uv = uv;
        mesh.triangles = tris;
        mesh.RecalculateBounds();
    }

    /// <summary>A ring sector starting <paramref name="start"/> of a turn after 12, clockwise.</summary>
    private static (float[] Xy, int[] Tris) ArcFrom(float inner, float outer, float start, float fraction)
    {
        var (xy, tris) = Shapes.Arc(inner, outer, fraction, 96);
        double a = -2 * Math.PI * start; // rotate the points clockwise by 'start'
        float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
        for (int i = 0; i < xy.Length; i += 2)
        {
            float x = xy[i], y = xy[i + 1];
            xy[i] = x * c - y * s;
            xy[i + 1] = x * s + y * c;
        }

        return (xy, tris);
    }

    /// <summary>A marker along +Y: flat base at <paramref name="outer"/>, a lozenge tip pointing to the centre.</summary>
    private static List<(float, float)> Lozenge(float outer, float len, float w) => new()
    {
        (-w / 2f, outer), (w / 2f, outer), (w / 2f, outer - 0.55f * len), (0f, outer - len), (-w / 2f, outer - 0.55f * len),
    };

    /// <summary>The hand along +Y: tapered shaft to 0.70 L, spade tip to L.</summary>
    private static List<(float, float)> HandShape(float L) => new()
    {
        (-0.015f, -0.16f * L + 0.04f), (0.015f, -0.16f * L + 0.04f), (0.0075f, 0.70f * L), (0.05f, 0.80f * L), (0f, L), (-0.05f, 0.80f * L), (-0.0075f, 0.70f * L),
    };

    /// <summary>The polygon pushed outwards from its centroid by <paramref name="d"/> (a cheap outline).</summary>
    private static List<(float, float)> Grow(List<(float, float)> poly, float d)
    {
        float cx = 0, cy = 0;
        foreach (var (x, y) in poly) { cx += x / poly.Count; cy += y / poly.Count; }
        var res = new List<(float, float)>();
        foreach (var (x, y) in poly)
        {
            float dx = x - cx, dy = y - cy, len = Mathf.Sqrt(dx * dx + dy * dy);
            res.Add(len < 1e-6f ? (x, y) : (x + dx / len * d, y + dy / len * d));
        }

        return res;
    }

    private static void Offset(Solids.Mesh m, float dx, float dy)
    {
        for (int i = 0; i < m.Pos.Count; i += 3)
        {
            m.Pos[i] += dx;
            m.Pos[i + 1] += dy;
        }
    }

    private static void SetCol(Material? m, Color c)
    {
        if (m == null) return;
        if (m.HasProperty(Props.Id("_BaseColor"))) m.SetColor(Props.Id("_BaseColor"), c);
        if (m.HasProperty(Props.Id("_Color"))) m.SetColor(Props.Id("_Color"), c);
    }

    private static void Radius(ParticleSystem? ps, float r)
    {
        if (ps == null) return;
        var sh = ps.shape;
        sh.radius = Mathf.Max(0.01f, r);
    }

    private static void Rate(ParticleSystem? ps, float rate)
    {
        if (ps == null) return;
        var em = ps.emission;
        em.rateOverTimeMultiplier = Mathf.Max(0f, rate);
    }

    // ---------------------------------------------------------------- materials

    private static Material? _particleTemplate;

    /// <summary>0.9.29 self-test: which template the dial's translucent layers were made from.</summary>
    public static string TemplateInfo() => _particleTemplate == null
        ? (_searchedTemplate ? "dial template: fallback tint" : "dial template: not made yet")
        : $"dial template '{_particleTemplate.name}' shader '{(_particleTemplate.shader != null ? _particleTemplate.shader.name : "none")}' queue {_particleTemplate.renderQueue}";
    private static bool _searchedTemplate;

    /// <summary>
    /// A clone of one of the game's "Universal Render Pipeline/Particles/Unlit" materials set to Multiply
    /// (dst x colour, lerped to white by alpha: the sepia) or Additive. Falls back to the mod's unlit alpha material.
    /// </summary>
    private static Material? ParticleMat(string name, Texture? tex, bool multiply, int queue, bool alphaBlend = false)
    {
        if (!_searchedTemplate)
        {
            _searchedTemplate = true;
            // 0.9.29 (Stefan: the dial was an opaque salmon disc in one run): the template was the FIRST loaded material on
            // URP Particles/Unlit, whichever that was. Usually our own candle flame (fine), but in an Earth run the Elements
            // mod's 'earth_crack_glow (Instance)' came first, and its opaque surface, keywords and colour went into every
            // dial layer. Now always our own clean material on the shader (the candle flame's recipe, white).
            _particleTemplate = Fx.GlowCardMaterial("HourglassMage_BrassTemplate", null, Color.white, 3000);
            if (_particleTemplate != null && _particleTemplate.shader != null && _particleTemplate.shader.name != "Universal Render Pipeline/Particles/Unlit")
                _particleTemplate = null; // the UI-shader fallback has no URP blend modes: use the translucent tint

            ModLog.Info($"Last Grain brass: particle template {(_particleTemplate != null ? _particleTemplate.name : "not found (sepia falls back to a translucent tint)")}.");
        }

        if (_particleTemplate == null)
        {
            var fb = Fx.TexturedMaterial("HourglassMage_" + name, tex as Texture2D, multiply ? new Color(0.45f, 0.32f, 0.15f, 0.25f) : Color.white, queue);
            return fb;
        }

        var mat = new Material(_particleTemplate) { name = "HourglassMage_" + name };
        mat.hideFlags = HideFlags.HideAndDontSave;
        mat.SetTexture(Props.Id("_BaseMap"), tex != null ? tex : Texture2D.whiteTexture);
        mat.SetFloat(Props.Id("_Surface"), 1f);
        mat.SetFloat(Props.Id("_ZWrite"), 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (alphaBlend)
        {
            mat.SetFloat(Props.Id("_Blend"), 0f);                                   // URP particles: Alpha
            mat.SetFloat(Props.Id("_SrcBlend"), (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat(Props.Id("_DstBlend"), (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        }
        else if (multiply)
        {
            mat.SetFloat(Props.Id("_Blend"), 3f);                                   // URP particles: Multiply
            mat.SetFloat(Props.Id("_SrcBlend"), (float)UnityEngine.Rendering.BlendMode.DstColor);
            mat.SetFloat(Props.Id("_DstBlend"), (float)UnityEngine.Rendering.BlendMode.Zero);
            mat.EnableKeyword("_ALPHAMODULATE_ON");                       // lerp the colour to white by alpha
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        }
        else
        {
            mat.SetFloat(Props.Id("_Blend"), 2f);                                   // Additive
            mat.SetFloat(Props.Id("_SrcBlend"), (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            mat.SetFloat(Props.Id("_DstBlend"), (float)UnityEngine.Rendering.BlendMode.One);
            mat.DisableKeyword("_ALPHAMODULATE_ON");
            mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        }

        mat.renderQueue = queue;
        return mat;
    }

    private static Texture2D? _noisyDisc;

    /// <summary>The soft disc with its alpha mottled 70-100 % by smooth value noise (the sepia tone isn't flat).</summary>
    private static Texture2D NoisyDisc()
    {
        if (_noisyDisc != null) return _noisyDisc;
        const int n = 256, g = 9;
        var rnd = new System.Random(23);
        var grid = new float[g * g];
        for (int i = 0; i < grid.Length; i++) grid[i] = (float)rnd.NextDouble();
        float Noise(float x, float y)
        {
            int x0 = (int)x, y0 = (int)y;
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            float G(int a, int b) => grid[(b % g) * g + a % g];
            return Mathf.Lerp(Mathf.Lerp(G(x0, y0), G(x0 + 1, y0), fx), Mathf.Lerp(G(x0, y0 + 1), G(x0 + 1, y0 + 1), fx), fy);
        }

        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "HourglassMage_NoisyDisc" };
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Il2CppStructArray<Color32>(n * n);
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float nz = 0.65f * Noise(x / 32f, y / 32f) + 0.35f * Noise(x / 11f + 3f, y / 11f + 5f);
            float a = Mathf.Clamp01((1f - d) / 0.03f) * (0.7f + 0.3f * nz);
            px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }

        tex.SetPixels32(px);
        tex.Apply(false);
        return _noisyDisc = tex;
    }

    private static Texture2D? _ringTex;

    /// <summary>A soft white ring (radius 0.8-1 of the texture) with alpha, for the shockwave when the game's isn't loaded.</summary>
    private static Texture2D RingTex()
    {
        if (_ringTex != null) return _ringTex;
        const int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "HourglassMage_Ring" };
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Il2CppStructArray<Color32>(n * n);
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) / 0.1f);
            byte b = (byte)(a * 255f);
            px[y * n + x] = new Color32(b, b, b, b); // black + alpha 0 outside: nothing under additive or alpha blending
        }

        tex.SetPixels32(px);
        tex.Apply(false);
        return _ringTex = tex;
    }

    private static Texture2D? _softDisc;

    /// <summary>A white disc whose alpha falls off over the outer 3 % (≈ 0.2 m at 7.8 m): the sepia's soft edge.</summary>
    private static Texture2D SoftDisc()
    {
        if (_softDisc != null) return _softDisc;
        const int n = 256;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "HourglassMage_SoftDisc" };
        tex.hideFlags = HideFlags.HideAndDontSave;
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Il2CppStructArray<Color32>(n * n);
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01((1f - d) / 0.03f) * 255f));
        }

        tex.SetPixels32(px);
        tex.Apply(false);
        return _softDisc = tex;
    }
}
