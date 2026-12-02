namespace SpellBrigadeHourglassMage.Game;

using System;
using SpellBrigadeHourglassMage.Core;
using UnityEngine;

/// <summary>
/// Plays the Hourglass Mage's own clips on its own bones. Sits on the GameObject with Eugenie's (hidden) Animator and
/// reads from it: IsMoving (Idle/Run crossfade), SpeedMultiplier (run speed), Animator.speed (frozen, tiny mode) and the
/// phase of her Move state, so our feet land when her footstep events fire. Flip is started by the Last Grain code.
/// On a character-select model (a MenuSkinVisual above it) it plays MenuIdle instead of Idle, and the Select one-shot
/// when the menu shows the Hourglass Mage (see MenuPatches.OnShow): the game's own menu controller has no per-wizard
/// pose, it just plays the gameplay Idle.
/// Managed fields aren't copied when Unity clones this component, so everything is found again on first use.
/// </summary>
public class HourglassAnimator : MonoBehaviour
{
    private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
    private static readonly int SpeedHash = Animator.StringToHash("SpeedMultiplier");

    private Animator? _animator;
    private Transform[]? _bones;
    private HgaFile? _anim;
    private HgaClip? _idle, _run, _flip, _select, _shot;
    private BonePose[]? _a, _b;
    private readonly ClipMixer _mixer = new();
    private readonly HeadSpring _spring = new();
    private int _head = -1, _neck = -1;
    private float _collarFraction;

    /// <summary>The base's rim lifts by radius·sin(tilt): past ~4 degrees it would show a gap on one side.</summary>
    private const float MaxSeatedTilt = 4f;
    private Transform? _model;
    private Transform? _hourHand, _minuteHand;
    private Vector3 _faceNormal = Vector3.forward;
    private readonly ClockHandsMotion _hands = new();

    // Candle Clock: the flame (its cards get this player's own materials) and the embers
    private Transform? _flame;
    private readonly System.Collections.Generic.List<(MeshRenderer R, MeshFilter F, bool Outer)> _cards = new();
    private readonly System.Collections.Generic.List<Material> _cardMats = new();
    private bool _cardsGlow;
    private string _skinKey = "?";
    private float _nextGlowTry;
    private readonly FlameMotion _flameMotion = new();
    private ParticleSystem? _flameGlow;
    private Light? _flameLight;
    private int _flameFrame = -1;

    // Cuckoo Clock: the bird, and the level-up banner it calls on
    private Transform? _bird, _levelUp;
    private MeshRenderer? _birdRenderer;
    private Vector3 _birdHidden, _birdOut, _birdScale = Vector3.one;

    /// <summary>0.8.13: from the front, sliding out of the door reads as nothing; the bird also grows this much.</summary>
    public const float BirdOutGrow = 0.3f;
    private readonly CuckooMotion _cuckoo = new();
    private bool _levelUpShown, _levelUpSearched;
    private float _lastIdlePhase = -1f, _birdPopIn = -1f;

    // 0.8.18: the colour is in FlameSheet.png; the outer cards draw it as it is, the inner ones a touch paler (a hotter
    // core), and a Last Grain flare deepens both towards gold. Up to 0.8.17 a white mask tinted gold and orange.
    private static readonly Color FlameOuterTint = Color.white, FlameInnerTint = new(1f, 0.93f, 0.75f, 1f);
    private static readonly Color FlareGold = new(1f, 0.82f, 0.42f, 1f);
    // the halo (alpha-blended, LDR) and the light, normal and at the full flare
    private static readonly Color GlowColor = new(1f, 0.62f, 0.24f, 0.26f), GlowFlare = new(1f, 0.72f, 0.3f, 0.36f);
    public const float LightIntensity = 0.7f, LightFlare = 1.2f, LightRange = 1.2f;   // range in model units
    private readonly MotionTracker _motion = new();
    private bool _broken, _hasMoving, _hasSpeed, _menu;

    public HourglassAnimator(IntPtr ptr) : base(ptr)
    {
    }

    /// <summary>The Last Grain flip: a twirl of the glass about its vertical axis since 0.5.5 (off in 0.5.4).</summary>
    public const bool FlipEnabled = true;

    public void PlayFlip()
    {
        if (!FlipEnabled || !Init() || _flip == null) return;
        _shot = _flip;
        _mixer.PlayFlip();
    }

    /// <summary>0.8.16 capture aid (the skin tour's "flip"): shows the Flip held at <paramref name="seconds"/>; a
    /// negative value lets go.</summary>
    public void HoldFlip(float seconds)
    {
        if (!Init() || _flip == null) return;
        _shot = _flip;
        _mixer.HoldFlip(seconds);
    }

    /// <summary>
    /// Last Grain on a skin with moving parts: clock hands spin back and stand still for <paramref name="hold"/> s, a
    /// candle flame flares gold for as long, a cuckoo pops out of its house.
    /// </summary>
    public void PlayRewind(float hold)
    {
        if (!Init()) return;
        if (_minuteHand != null) _hands.Rewind(hold);
        if (_flame != null) _flameMotion.Flare(hold);
        if (_bird != null) _cuckoo.Pop();
    }

    /// <summary>The "selected / ready" hop with the glass spin (menu models only).</summary>
    public void PlaySelect()
    {
        if (!Init() || _select == null) return;
        _shot = _select;
        DebugCapture.SkinShown(_skinKey, _menu, "select");
        _mixer.PlayFlip();
        // 0.8.3: the skins' own select clips have their moving parts join in: the candle's bow flares the flame, the
        // cuckoo's bird dance brings the bird out for the whole dance
        if (_flame != null) _flameMotion.Flare(_select.Length * 0.6f);
        // the Cuckoo's bird comes out to call during his bob (0.8.7); the Pocket Watch's hands put on
        // their show (spin, snap onto 12) while he presents the watch
        if (_bird != null) _birdPopIn = CuckooSelectPopAt;
        if (_minuteHand != null && _bird == null) _hands.Show(_select.Length);
    }

    /// <summary>Where in the Cuckoo's MenuIdle loop the bird peeks out (its small wing-flap), in seconds.</summary>
    public const float MenuPeekAt = 2.8f, MenuPeekCall = 0.8f;

    /// <summary>Seconds the Select clip takes to blend in from the idle and back out (select screen only).</summary>
    public const float SelectBlend = 0.3f;

    /// <summary>The Cuckoo's Select (0.8.7, Cuckoo bob): the bird pops out this many seconds in and calls for as long
    /// (two bobs); the clip tips the house forward on each.</summary>
    public const float CuckooSelectPopAt = 0.1f, CuckooSelectCall = 1.2f;

    private bool Init()
    {
        if (_bones != null) return true;
        if (_broken) return false;
        try
        {
            _animator = GetComponent<Animator>();
            var model = FindDeep(transform, OwnRig.ModelName);
            if (_animator == null || model == null)
            {
                _broken = true;
                ModLog.WarnOnce("anim-init", $"HourglassAnimator on '{name}': no Animator or no {OwnRig.ModelName}; not animating.");
                return false;
            }

            // each skin has its own skeleton proportions (same bones, same clips)
            var skin = OwnRig.Load(OwnRig.SkinOf(model));
            _skinKey = skin?.Info.Key ?? "?";
            _anim = skin?.Hga;
            if (_anim == null)
            {
                _broken = true;
                return false;
            }

            _hourHand = FindDeep(model, OwnRig.HourHandName);
            _minuteHand = FindDeep(model, OwnRig.MinuteHandName);
            if (skin!.Layout is { } l) _faceNormal = new Vector3(l.Normal[0], l.Normal[1], l.Normal[2]);
            _flame = FindDeep(model, OwnRig.FlameName);
            if (_flame != null)
            {
                // by hand: the generic GetComponentsInChildren<T> of this game's interop can throw (see OwnRig)
                for (int i = 0; i < _flame.childCount; i++)
                {
                    var c = _flame.GetChild(i);
                    var r = c.GetComponent<MeshRenderer>();
                    var mf = c.GetComponent<MeshFilter>();
                    if (r != null && mf != null) _cards.Add((r, mf, c.name == OwnRig.FlameOuterName));
                }
                _flameGlow = FindDeep(_flame, OwnRig.FlameGlowName)?.GetComponent<ParticleSystem>();
                _flameLight = FindDeep(_flame, OwnRig.FlameLightName)?.GetComponent<Light>();
                MakeFlameMaterials();
                var embers = FindDeep(_flame, OwnRig.EmbersName)?.GetComponent<ParticleSystem>();
                if (embers != null) embers.Play();
                _flameGlow?.Play();
            }

            _bird = FindDeep(model, OwnRig.BirdName);
            if (_bird != null && skin.BirdAt is { } b)
            {
                _birdRenderer = _bird.GetComponent<MeshRenderer>();
                _birdHidden = new Vector3(b.Hidden[0], b.Hidden[1], b.Hidden[2]);
                _birdOut = new Vector3(b.Out[0], b.Out[1], b.Out[2]);
                _birdScale = _bird.localScale;
            }

            var bones = new Transform[_anim.BoneCount];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = FindDeep(model, _anim.Bones[i].Name)!;
                if (bones[i] == null)
                {
                    _broken = true;
                    ModLog.WarnOnce("anim-bone", $"HourglassAnimator: bone {_anim.Bones[i].Name} missing; not animating.");
                    return false;
                }
            }

            _anim.Clips.TryGetValue("Idle", out _idle);
            _anim.Clips.TryGetValue("Run", out _run);
            _anim.Clips.TryGetValue("Flip", out _flip);
            _menu = IsMenuModel(transform);
            // 0.8.12: on the select screen the Select clip eases in from wherever the idle is and back out over
            // 0.3 s (in game 0.08 s: a Flip must hit fast); a quick cut from raised arms read as a jerk
            if (_menu) _mixer.FlipBlend = SelectBlend;
            if (_menu && _anim.Clips.TryGetValue("MenuIdle", out var menuIdle)) _idle = menuIdle;
            if (_menu) _anim.Clips.TryGetValue("Select", out _select);
            _a = new BonePose[bones.Length];
            _b = new BonePose[bones.Length];
            foreach (var p in _animator.parameters)
            {
                if (p.nameHash == IsMovingHash) _hasMoving = true;
                if (p.nameHash == SpeedHash) _hasSpeed = true;
            }

            _bones = bones;
            _model = model;
            _head = _anim.IndexOf("Head");
            _neck = _anim.IndexOf("Neck");
            if (_head >= 0 && _neck >= 0)
            {
                // the glass leans about the top of the collar (10 cm above the Neck joint), so its foot stays seated
                var hp = _anim.Bones[_head].Rest.Pos;
                float len = MathF.Sqrt(hp.X * hp.X + hp.Y * hp.Y + hp.Z * hp.Z);
                // 0.7.1: the whole hourglass, base plate included, rocks about the underside of its base (at the Neck
                // joint), so leaning never opens a gap between the base and the body
                _collarFraction = 0f;
            }

            DebugCapture.SkinShown(skin.Info.Key, _menu, "shown");
            ModLog.InfoOnce(_menu ? "anim-ok-menu" : "anim-ok",
                $"HourglassAnimator running ({bones.Length} bones, IsMoving {_hasMoving}, SpeedMultiplier {_hasSpeed}, idle clip {_idle?.Name}{(_menu ? ", menu model" : "")}).");
            return true;
        }
        catch (Exception ex)
        {
            _broken = true;
            ModLog.Error($"HourglassAnimator init failed: {ex}");
            return false;
        }
    }

    /// <summary>
    /// The glass's secondary motion from the character's real movement: world velocity and acceleration of the model,
    /// smoothed, turned into his own frame and fed to <see cref="HeadSpring"/>; the lean is applied about the top of
    /// the collar on top of the clip's pose.
    /// </summary>
    private void ApplyHeadSpring(float dt)
    {
        if (_head < 0 || _neck < 0 || _model == null || !(dt > 0f)) return;
        if (!ModConfig.HeadSpring.Value)
        {
            _motion.Clear();
            return;
        }

        var pos = _model.position;
        if (!_motion.Update(pos.x, pos.z, dt))
        {
            _spring.Reset();
            return;
        }

        var acc = new Vector3(_motion.AccelX, 0f, _motion.AccelZ);
        var fwd = _model.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 1e-4f) return;
        fwd.Normalize();
        var right = new Vector3(fwd.z, 0f, -fwd.x);
        _spring.Stiffness = ModConfig.HeadStiffness.Value;
        _spring.Damping = ModConfig.HeadDamping.Value;
        _spring.Gain = ModConfig.HeadGain.Value;
        _spring.MaxTilt = Math.Clamp(ModConfig.HeadMaxTilt.Value, 0f, MaxSeatedTilt);
        _spring.Step(dt, Vector3.Dot(acc, fwd), Vector3.Dot(acc, right)); // acceleration only: upright again at a steady run
        if (Math.Abs(_spring.TiltForward) < 0.01f && Math.Abs(_spring.TiltRight) < 0.01f) return;

        var head = _bones![_head];
        var neck = _bones[_neck];
        var pivot = Vector3.Lerp(neck.position, head.position, _collarFraction);
        // forward lean turns the top towards +fwd about the right axis; a lean to the right about -fwd
        var q = Quaternion.AngleAxis(_spring.TiltForward, right) * Quaternion.AngleAxis(-_spring.TiltRight, fwd);
        head.position = pivot + q * (head.position - pivot);
        head.rotation = q * head.rotation;
    }

    private static bool IsMenuModel(Transform? t)
    {
        var type = Il2CppInterop.Runtime.Il2CppType.Of<MenuSkinVisual>();
        for (; t != null; t = t.parent)
            if (t.GetComponent(type) != null) return true;
        return false;
    }

    private static Transform? FindDeep(Transform root, string n)
    {
        if (root.name == n) return root;
        for (int i = 0; i < root.childCount; i++)
        {
            var r = FindDeep(root.GetChild(i), n);
            if (r != null) return r;
        }

        return null;
    }

    /// <summary>
    /// This player's own flame materials: the game's MagicGlow shader (like the Last Grain dial) once it is in memory,
    /// else the plain alpha-blended fallback; retried every few seconds until the glow is found.
    /// </summary>
    /// <summary>
    /// This player's own flame materials. 0.8.12: soft LDR cards (<see cref="Fx.GlowCardMaterial"/>) in every scene;
    /// up to 0.8.11 the game's HDR MagicGlow shader, which the select screen drew black and the lobby's bloom blew up
    /// into a disc over the whole character.
    /// </summary>
    private void MakeFlameMaterials()
    {
        _nextGlowTry = Time.realtimeSinceStartup + 3f;
        var sheet = TextureFiles.Texture(Skins.CandleClock.FlameTexture!, true);
        var halo = TextureFiles.Texture(Skins.CandleClock.FlameGlowTexture!, true);
        foreach (var m in _cardMats) if (m != null) Destroy(m);
        _cardMats.Clear();
        var outer = Fx.GlowCardMaterial("HourglassMage_FlameOuter", sheet, FlameOuterTint, 3100);
        var inner = Fx.GlowCardMaterial("HourglassMage_FlameInner", sheet, FlameInnerTint, 3101);
        var glow = Fx.GlowCardMaterial("HourglassMage_FlameGlow", halo, GlowColor, 3099, clip: false);
        if (outer == null || inner == null) return;
        _cardMats.Add(outer);
        _cardMats.Add(inner);
        if (glow != null) _cardMats.Add(glow);
        foreach (var (r, _, isOuter) in _cards) r.sharedMaterial = isOuter ? outer : inner;
        var gr = _flameGlow != null ? _flameGlow.GetComponent<ParticleSystemRenderer>() : null;
        if (gr != null && glow != null) gr.sharedMaterial = glow;
        _flameFrame = -1;
        _cardsGlow = true;                      // made: no retry
    }

    private void UpdateFlame(float dt)
    {
        if (!_cardsGlow && Time.realtimeSinceStartup > _nextGlowTry) MakeFlameMaterials();
        _flameMotion.Update(dt);
        _flame!.localScale = new Vector3(_flameMotion.ScaleX, _flameMotion.ScaleY, _flameMotion.ScaleX);
        _flame.localRotation = Quaternion.Euler(_flameMotion.SwayX, 0f, _flameMotion.SwayZ);
        float f = _flameMotion.FlareAmount;
        if (_flameLight != null)
        {
            // flickers with the flame's height; the range follows the model's size on screen (lobby bigger than a run)
            _flameLight.intensity = Mathf.Lerp(LightIntensity, LightFlare, f) * (0.85f + 0.15f * _flameMotion.ScaleY);
            _flameLight.range = LightRange * _flame.lossyScale.y;
        }

        int frame = _flameMotion.Frame();
        if (frame != _flameFrame)
        {
            // the frame is in the card's mesh (see OwnRig.FlameFrameMesh); the inner cards run a few frames ahead
            _flameFrame = frame;
            var outerMesh = OwnRig.FlameFrameMesh(frame);
            var innerMesh = OwnRig.FlameFrameMesh(_flameMotion.Frame(FlameMotion.InnerOffset));
            foreach (var (_, mf, isOuter) in _cards) mf.sharedMesh = isOuter ? outerMesh : innerMesh;
        }

        if (_cardMats.Count < 2) return;

        Fx.SetColor(_cardMats[0], Fx.Clamp(Color.Lerp(FlameOuterTint, FlareGold, f)));
        Fx.SetColor(_cardMats[1], Fx.Clamp(Color.Lerp(FlameInnerTint, FlareGold, f)));
        if (_cardMats.Count > 2) Fx.SetColor(_cardMats[2], Fx.Clamp(Color.Lerp(GlowColor, GlowFlare, f)));
    }

    private void UpdateBird(float dt)
    {
        if (!_menu)
        {
            // the level-up banner over the player (Canvas/Levelup in the gameplay prefab) turning on = a level-up
            if (!_levelUpSearched)
            {
                _levelUpSearched = true; // once: a full tree walk every frame would cost
                _levelUp = FindDeep(transform.root, "Levelup");
                if (_levelUp == null) ModLog.WarnOnce("cuckoo-levelup", "Cuckoo: no Levelup banner under the player; the bird only calls on Last Grain.");
            }

            bool shown = _levelUp != null && _levelUp.gameObject.activeInHierarchy;
            if (shown && !_levelUpShown) _cuckoo.Pop();
            _levelUpShown = shown;
        }
        else if (_idle != null && _idle.Length > MenuPeekAt + 1f)
        {
            // the select screen: the bird peeks out once per MenuIdle loop
            float ph = _mixer.IdleTime % _idle.Length;
            if (_lastIdlePhase >= 0f && _lastIdlePhase < MenuPeekAt && ph >= MenuPeekAt && !_cuckoo.Visible) _cuckoo.Pop(MenuPeekCall);
            _lastIdlePhase = ph;
        }

        if (_birdPopIn >= 0f)
        {
            _birdPopIn -= dt;
            if (_birdPopIn < 0f) _cuckoo.Pop(CuckooSelectCall);
        }

        _cuckoo.Update(dt);
        if (_birdRenderer != null) _birdRenderer.enabled = _cuckoo.Visible;
        _bird!.localPosition = _birdHidden + _birdOut * _cuckoo.Out;
        _bird.localScale = _birdScale * (1f + BirdOutGrow * _cuckoo.Out);
        _bird.localRotation = Quaternion.Euler(_cuckoo.Bob, 0f, 0f);
    }

    public void LateUpdate()
    {
        if (!Init() || _idle == null || _animator == null) return;
        try
        {
            var anim = _anim!;
            bool moving = _hasMoving && _animator.GetBool(IsMovingHash);
            float rate = _hasSpeed ? _animator.GetFloat(SpeedHash) : 1f;
            float dt = Time.deltaTime * _animator.speed;
            if (_menu) dt = Time.deltaTime; // the menu animator may be paused or slowed; our pose keeps breathing
            _mixer.Advance(dt, moving && _run != null, rate, _shot?.Length ?? 0f);

            // follow Eugenie's own state clock: her Move clip has the footstep events and is as long as our Run
            var st = _animator.GetCurrentAnimatorStateInfo(0);
            float len = st.length, nt = st.normalizedTime;
            if (_run != null && moving && Math.Abs(len - _run.Length) < 0.08f) _mixer.SyncRun((nt - MathF.Floor(nt)) * _run.Length);
            else if (!_menu && !moving && Math.Abs(len - _idle.Length) < 0.1f) _mixer.SyncIdle((nt - MathF.Floor(nt)) * _idle.Length);

            anim.Sample(_idle, _mixer.IdleTime, _a!);
            if (_run != null && _mixer.RunWeight > 0)
            {
                anim.Sample(_run, _mixer.RunTime, _b!);
                HgaFile.Blend(_a!, _b!, _mixer.RunWeight);
            }

            if (_shot != null && _mixer.FlipTime >= 0)
            {
                anim.Sample(_shot, _mixer.FlipTime, _b!);
                HgaFile.Blend(_a!, _b!, _mixer.FlipWeight(_shot.Length));
            }

            var bones = _bones!;
            for (int i = 0; i < bones.Length; i++)
            {
                var p = _a![i];
                bones[i].localPosition = new Vector3(p.Pos.X, p.Pos.Y, p.Pos.Z);
                bones[i].localRotation = new Quaternion(p.Rot.X, p.Rot.Y, p.Rot.Z, p.Rot.W);
            }

            if (!_menu) ApplyHeadSpring(Time.deltaTime);
            if (_flame != null) UpdateFlame(Time.deltaTime);
            if (_bird != null) UpdateBird(Time.deltaTime);
            if (_minuteHand != null)
            {
                _hands.Update(Time.deltaTime);
                _minuteHand.localRotation = Quaternion.AngleAxis(_hands.Minute, _faceNormal);
                if (_hourHand != null) _hourHand.localRotation = Quaternion.AngleAxis(_hands.Hour, _faceNormal);
            }
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("hganim", ex, Time.realtimeSinceStartup);
        }
    }
}
