# Small posing kit for writing a skin's own clips (MenuIdle, Select) on Horatio's 20-bone v6 rig, exec'd by the
# per-skin clip scripts (menu_candle.py, menu_cuckoo.py). Poses are described in the rig's armature space (Blender:
# character faces -Y, +X is its left, Z up) and turned into keyframes:
#   body: Pelvis offset, delta rotations (degrees about armature X/Y/Z) for Pelvis, Spine, Chest, Neck, Head
#   arms: a wrist target and an elbow pole per side (two-bone IK), a hand bend
#   legs: foot targets (two-bone IK, knees forward); by default the feet stay planted where they rest
# Each frame's pose is keyed on every bone (location + quaternion), linear, like the clips it replaces.
import bpy, math
from mathutils import Matrix, Vector, Euler, Quaternion

rig = bpy.data.objects['HourglassRig']
BONES = list(rig.data.bones)                     # parents before children
REST = {b.name: b.matrix_local.copy() for b in BONES}
HEAD = {b.name: b.head_local.copy() for b in BONES}
LEN = {b.name: b.length for b in BONES}


def rot_about(M, pivot, R):
    return Matrix.Translation(pivot) @ R.to_4x4() @ Matrix.Translation(-pivot) @ M


def E(deg):
    return Euler([math.radians(a) for a in deg], 'XYZ').to_matrix()


def aim(M, new_dir):
    """Turn a posed bone matrix about its head so its Y axis points along new_dir (shortest arc)."""
    cur = (M.to_3x3() @ Vector((0, 1, 0))).normalized()
    q = cur.rotation_difference(new_dir.normalized())
    return rot_about(M, M.to_translation(), q.to_matrix())


def two_bone(S, T, l1, l2, pole):
    """Joint position for a chain S -> joint -> T of lengths l1, l2 bending towards pole."""
    d = T - S; L = min(d.length, l1 + l2 - 1e-4); L = max(L, abs(l1 - l2) + 1e-4)
    u = d.normalized(); T2 = S + u * L
    a = (l1 * l1 - l2 * l2 + L * L) / (2 * L); h = math.sqrt(max(l1 * l1 - a * a, 0))
    p = pole - u * pole.dot(u)
    p = p.normalized() if p.length > 1e-6 else Vector((0, 0, -1))
    return S + u * a + p * h, T2


def pose(spec):
    """spec keys (all optional): pelvis_off Vector, pelvis/spine/chest/neck/head (deg xyz), hand_L/hand_R
    (Vector wrist targets), pole_L/pole_R (Vector directions), bend_L/bend_R (deg xyz on the hand), foot_L/foot_R
    (Vector targets, default rest), kpole_L/kpole_R (knee directions, default forward), arm_follow (bool: no IK, arms follow the chest)."""
    M = {}
    for b in BONES:
        n = b.name
        if b.parent is None:
            M[n] = REST[n].copy(); continue
        p = b.parent.name
        F = M[p] @ REST[p].inverted() @ REST[n]          # follow the parent
        if n == 'Pelvis':
            F = Matrix.Translation(spec.get('pelvis_off', Vector())) @ F
            F = rot_about(F, F.to_translation(), E(spec.get('pelvis', (0, 0, 0))))
        elif n in ('Spine', 'Chest', 'Neck', 'Head'):
            F = rot_about(F, F.to_translation(), E(spec.get(n.lower(), (0, 0, 0))))
        elif n.startswith('UpperArm.') or n.startswith('LowerArm.'):
            s = n[-1]; tgt = spec.get(f'hand_{s}')
            if tgt is not None:
                S = F.to_translation() if n.startswith('Upper') else M[f'UpperArm.{s}'].to_translation()
                if n.startswith('Upper'):
                    el, _ = two_bone(S, tgt, LEN[f'UpperArm.{s}'], LEN[f'LowerArm.{s}'], spec.get(f'pole_{s}', Vector((0, 0.3, -1))))
                    F = aim(F, el - S)
                else:
                    el = F.to_translation()
                    _, T2 = two_bone(M[f'UpperArm.{s}'].to_translation(), tgt, LEN[f'UpperArm.{s}'], LEN[f'LowerArm.{s}'], spec.get(f'pole_{s}', Vector((0, 0.3, -1))))
                    F = aim(F, T2 - el)
        elif n.startswith('Hand.'):
            s = n[-1]
            F = rot_about(F, F.to_translation(), E(spec.get(f'bend_{s}', (0, 0, 0))))
        elif n.startswith('Thigh.') or n.startswith('Shin.'):
            s = n[-1]
            tgt = spec.get(f'foot_{s}', HEAD[f'Foot.{s}'])
            hip = (F.to_translation() if n.startswith('Thigh') else M[f'Thigh.{s}'].to_translation())
            kn, T2 = two_bone(hip, tgt, LEN[f'Thigh.{s}'], LEN[f'Shin.{s}'], spec.get(f'kpole_{s}', Vector((0, -1, 0.15))))
            F = aim(F, (kn - hip) if n.startswith('Thigh') else (T2 - F.to_translation()))
        elif n.startswith('Foot.'):
            # flat on the floor: the rest orientation, at the shin's end
            F = Matrix.Translation(F.to_translation()) @ REST[n].to_3x3().to_4x4()
            F = rot_about(F, F.to_translation(), E(spec.get(f'toe_{n[-1]}', (0, 0, 0))))
        M[n] = F
    return M


def basis(M):
    out = {}
    for b in BONES:
        n = b.name
        if b.parent is None:
            out[n] = REST[n].inverted() @ M[n]
        else:
            p = b.parent.name
            out[n] = (REST[n].inverted() @ REST[p]) @ M[p].inverted() @ M[n]
    return out


def write_clip(name, frames, loop, fn):
    """fn(frame) -> spec. Replaces the action <name> with one key per frame on every bone."""
    old = bpy.data.actions.get(name)
    if old: bpy.data.actions.remove(old)
    act = bpy.data.actions.new(name)
    rig.animation_data_create(); rig.animation_data.action = act
    for pb in rig.pose.bones: pb.rotation_mode = 'QUATERNION'
    prev = {}
    for f in range(frames + (1 if loop else 0)):
        B = basis(pose(fn(f % frames)))
        for pb in rig.pose.bones:
            loc, rot, _ = B[pb.name].decompose()
            if pb.name in prev and rot.dot(prev[pb.name]) < 0: rot = -rot
            prev[pb.name] = rot
            pb.location = loc; pb.rotation_quaternion = rot
            pb.keyframe_insert('location', frame=f); pb.keyframe_insert('rotation_quaternion', frame=f)
    for layer in act.layers:
        for strip in layer.strips:
            for cb in strip.channelbags:
                for fc in cb.fcurves:
                    for kp in fc.keyframe_points: kp.interpolation = 'LINEAR'
    act['frames'] = frames; act['loop'] = loop; act.use_fake_user = True
    print('CLIP', name, frames, 'loop' if loop else 'once')
    return act


def report(name, frames):
    """Elbow height below the shoulder (cm, min over the clip) per side, from the keyed clip."""
    act = bpy.data.actions[name]; rig.animation_data.action = act
    if act.slots: rig.animation_data.action_slot = act.slots[0]
    worst = {'L': (9.0, -1), 'R': (9.0, -1)}
    for f in range(frames):
        bpy.context.scene.frame_set(f)
        for s in 'LR':
            u = rig.pose.bones[f'UpperArm.{s}']
            if u.head.z - u.tail.z < worst[s][0]: worst[s] = (u.head.z - u.tail.z, f)
    print('ELBOW', name, {s: (round(v * 100, 1), f) for s, (v, f) in worst.items()}, 'cm below the shoulder at the highest (frame)')


# small helpers for timing
def wave(t, period, phase=0.0):
    return math.sin(2 * math.pi * (t / period + phase))


def bump(t, t0, t1, ease=0.25):
    """0 outside [t0, t1], 1 in the middle, smooth edges taking <ease> of the span on each side."""
    if t <= t0 or t >= t1: return 0.0
    e = (t1 - t0) * ease; x = min((t - t0) / e, (t1 - t) / e, 1.0)
    return x * x * (3 - 2 * x)


def lerp(a, b, k):
    return a + (b - a) * k


def spring(seq, freq=2.5, zeta=0.5, loop=False, fps=30.0):
    """A damped spring following a per-frame target sequence (floats): it lags, overshoots and settles, which is what
    makes a follower (a head on a body, a hand on a hip) read as weight instead of a puppet on wires. freq in Hz.
    For a loop the spring runs three times round and the last pass is kept, so the start and end meet."""
    w = 2 * math.pi * freq; dt = 1.0 / fps
    x, v = seq[0], 0.0
    passes = 3 if loop else 1
    out = []
    for p_ in range(passes):
        out = []
        for target in seq:
            # semi-implicit Euler on x'' = w^2 (target - x) - 2 zeta w x'
            v += (w * w * (target - x) - 2 * zeta * w * v) * dt
            x += v * dt
            out.append(x)
    return out
