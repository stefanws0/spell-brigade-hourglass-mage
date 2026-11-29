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
    private bool _broken, _hasMoving, _hasSpeed, _menu;

    public HourglassAnimator(IntPtr ptr) : base(ptr)
    {
    }

    public void PlayFlip()
    {
        if (!Init() || _flip == null) return;
        _shot = _flip;
        _mixer.PlayFlip();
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
            _anim = OwnRig.Anim;
            if (_anim == null)
            {
                _broken = true;
                return false;
            }

            _animator = GetComponent<Animator>();
            var model = FindDeep(transform, OwnRig.ModelName);
            if (_animator == null || model == null)
            {
                _broken = true;
                ModLog.WarnOnce("anim-init", $"HourglassAnimator on '{name}': no Animator or no {OwnRig.ModelName}; not animating.");
                return false;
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
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("hganim", ex, Time.realtimeSinceStartup);
        }
    }
}
