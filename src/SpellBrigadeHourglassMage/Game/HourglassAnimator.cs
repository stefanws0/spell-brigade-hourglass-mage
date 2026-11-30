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

    /// <summary>Last Grain on a clock-faced skin: the hands spin back, then stand still for <paramref name="hold"/> s.</summary>
    public void PlayRewind(float hold)
    {
        if (!Init() || _minuteHand == null) return;
        _hands.Rewind(hold);
    }

    /// <summary>The "selected / ready" hop with the glass spin (menu models only).</summary>
    public void PlaySelect()
    {
        if (!Init() || _select == null) return;
        _shot = _select;
        _mixer.PlayFlip();
    }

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
            _anim = skin?.Hga;
            if (_anim == null)
            {
                _broken = true;
                return false;
            }

            _hourHand = FindDeep(model, OwnRig.HourHandName);
            _minuteHand = FindDeep(model, OwnRig.MinuteHandName);
            if (skin!.Layout is { } l) _faceNormal = new Vector3(l.Normal[0], l.Normal[1], l.Normal[2]);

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
