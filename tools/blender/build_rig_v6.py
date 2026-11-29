# Give the Hourglass Mage its own skeleton and its own Idle / Run / Flip animations (rig v6).
#   blender -b HourglassMage_rigged_v5.blend -P build_rig_v6.py -- <out.blend>
#
# Skeleton (Blender armature space, the character faces -Y, +X is its left):
#   Root (ground) > Pelvis > Spine > Chest > Neck (collar ring) > Head (the glass, pivot at the hourglass waist)
#   Chest > UpperArm/LowerArm/Hand .L/.R      Pelvis > Thigh/Shin/Foot .L/.R      Pelvis > FlapFront, FlapBack (coat)
# Joint positions come from the v5 model, whose arms were already fitted to the old (Eugenie) arm chain, plus measured
# points of the hourglass (waist, collar) and the coat (belt, hem). Weights are the v5 weights moved onto the new bones,
# the hourglass split into collar (Neck) and glass (Head), and the lower coat handed to two flap bones.
# Clips are keyed procedurally at 30 fps, then reviewed frame by frame (tools/blender/render_review.py + tools/anim_review.py):
#   Idle 90 frames (3 s, loop): one slow breath, weight onto one leg and back, the glass following late.
#   Run 16 frames (0.533 s, loop; feet down at 12.5 % and 62.5 % like Eugenie's Move, where the footstep events are):
#     contact / down / passing / up with a flight phase, hips that shift, turn and roll, a counter-twisting chest,
#     arms and mitts a frame behind, the carrying foot locked to the ground (ground_lock) and a glass that trails.
#   Flip 24 frames (one shot): crouch, the glass lifts and turns a full circle in the screen plane about its own centre.
#   MenuIdle 94 frames (loop): the left arm is a clock hand ticking 12 -> 5, then rewinds. Select 27 frames: the flip
#   from the clock pose. The glass is rigid (100 % Head) and pivots at its own centre.
import bpy, sys, math, numpy as np
from mathutils import Vector, Quaternion, Matrix

OUT = sys.argv[sys.argv.index('--') + 1]
sc = bpy.context.scene
old = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
body = bpy.data.objects['HourglassMage']
old.data.pose_position = 'REST'
for a in list(bpy.data.actions): bpy.data.actions.remove(a)  # Eugenie's clips: our clips reuse the names
ob = {b.name: (old.data.bones[b.name].head_local.copy(), old.data.bones[b.name].tail_local.copy()) for b in old.data.bones}

# ---------- shorter arms ----------
# Even fitted to Eugenie's arm chain (v5) the sleeves and mitts read too long in game. Pull each arm (sleeve and mitt,
# weighted by how much of the vertex follows the arm) towards its shoulder by ARM_SCALE, and the arm joints with it.
ARM_SCALE = 0.8
gi0 = {g.index: g.name for g in body.vertex_groups}
for s_ in ('L', 'R'):
    S0 = ob[f'ArmUpper.{s_}'][0].copy()
    arm_bones = {f'ArmUpper.{s_}', f'ArmLower.{s_}', f'Hand.{s_}'} | {f'Finger{f}.{s_}' for f in ('01', '02', '11', '12', '21', '22', '31', '32')}
    for v in body.data.vertices:
        wa = sum(g.weight for g in v.groups if gi0[g.group] in arm_bones)
        if wa <= 0: continue
        target = S0 + (v.co - S0) * ARM_SCALE
        v.co = v.co + (target - v.co) * min(1.0, wa)
    for n in list(ob):
        if n in arm_bones and n != f'ArmUpper.{s_}':
            h, t = ob[n]; ob[n] = (S0 + (h - S0) * ARM_SCALE, S0 + (t - S0) * ARM_SCALE)
    h, t = ob[f'ArmUpper.{s_}']; ob[f'ArmUpper.{s_}'] = (h, S0 + (t - S0) * ARM_SCALE)
body.data.update()

# ---------- measurements ----------
gi = {g.index: g.name for g in body.vertex_groups}
P = np.array([v.co[:] for v in body.data.vertices])
W = [{gi[g.group]: g.weight for g in v.groups} for v in body.data.vertices]
dom = np.array([max(w, key=w.get) for w in W])
H = P[dom == 'Head']
glass = H[H[:, 2] > 1.45]
hx, hy = float(np.median(glass[:, 0])), float(np.median(glass[:, 1]))
# the waist: the narrowest slice of the glass between the two bulbs
best, waist = 9, 1.715
for z in np.linspace(1.62, 1.82, 21):
    s = glass[np.abs(glass[:, 2] - z) < 0.012]
    if len(s) < 4: continue
    r = np.percentile(np.hypot(s[:, 0] - hx, s[:, 1] - hy), 50)
    if r < best: best, waist = r, float(z)
COLLAR_TOP = 1.22
# the glass turns about its own centre: the middle of everything above the collar
HEAD_Z0, HEAD_Z1 = COLLAR_TOP, float(P[:, 2].max())
GLASS_C = (HEAD_Z0 + HEAD_Z1) / 2
pel = ob['Pelvis'][0]
PE = P[dom == 'Pelvis']
BELT, HEM = float(pel.z) + 0.02, float(PE[:, 2].min())
print('MEASURE waist', round(waist, 3), 'glass centre', round(hx, 3), round(hy, 3), 'belt', round(BELT, 3), 'hem', round(HEM, 3))

# ---------- new armature ----------
ad = bpy.data.armatures.new('HourglassRig'); rig = bpy.data.objects.new('HourglassRig', ad)
sc.collection.objects.link(rig)
bpy.context.view_layer.objects.active = rig
bpy.ops.object.mode_set(mode='EDIT')
E = {}
def bone(name, head, tail, parent=None, connect=False):
    b = ad.edit_bones.new(name); b.head = Vector(head); b.tail = Vector(tail); b.roll = 0
    if parent: b.parent = E[parent]; b.use_connect = connect
    E[name] = b; return b
cx = float(pel.x)
bone('Root', (cx, 0, 0), (cx, 0, 0.25))
bone('Pelvis', pel, (cx, pel.y, ob['Back'][1].z * 0 + 0.80), 'Root')
bone('Spine', ob['Back'][0], ob['Back'][1], 'Pelvis')
bone('Chest', ob['Chest'][0], (ob['Chest'][1].x, ob['Chest'][1].y, 1.12), 'Spine')
bone('Neck', (hx, hy, 1.12), (hx, hy, COLLAR_TOP), 'Chest')
bone('Head', (hx, hy, GLASS_C), (hx, hy, GLASS_C + 0.3), 'Neck')
for s in ('L', 'R'):
    bone(f'UpperArm.{s}', ob[f'ArmUpper.{s}'][0], ob[f'ArmUpper.{s}'][1], 'Chest')
    bone(f'LowerArm.{s}', ob[f'ArmLower.{s}'][0], ob[f'ArmLower.{s}'][1], f'UpperArm.{s}', True)
    m = P[dom == f'Hand.{s}'].mean(0)
    bone(f'Hand.{s}', ob[f'Hand.{s}'][0], tuple(m), f'LowerArm.{s}', True)
    bone(f'Thigh.{s}', ob[f'LegUpper.{s}'][0], ob[f'LegUpper.{s}'][1], 'Pelvis')
    bone(f'Shin.{s}', ob[f'LegLower.{s}'][0], ob[f'LegLower.{s}'][1], f'Thigh.{s}', True)
    bone(f'Foot.{s}', ob[f'Foot.{s}'][0], ob[f'Toes.{s}'][1], f'Shin.{s}', True)
bone('FlapFront', (cx, float(PE[:, 1].min()) + 0.02, BELT), (cx, float(PE[:, 1].min()) - 0.01, HEM), 'Pelvis')
bone('FlapBack', (cx, 0.16, BELT), (cx, 0.36, HEM), 'Pelvis')
bpy.ops.object.mode_set(mode='OBJECT')

# ---------- weights ----------
MAP = {'ROOT': 'Pelvis', 'Pelvis': 'Pelvis', 'Back': 'Spine', 'Chest': 'Chest', 'Brestplate': 'Chest',
       'Flap1': 'FlapFront', 'Flap2': 'FlapFront'}
for s in ('L', 'R'):
    MAP.update({f'ArmUpper.{s}': f'UpperArm.{s}', f'ArmLower.{s}': f'LowerArm.{s}', f'Hand.{s}': f'Hand.{s}',
                f'LegUpper.{s}': f'Thigh.{s}', f'LegLower.{s}': f'Shin.{s}', f'Foot.{s}': f'Foot.{s}', f'Toes.{s}': f'Foot.{s}'})
    for f in ('01', '02', '11', '12', '21', '22', '31', '32'): MAP[f'Finger{f}.{s}'] = f'Hand.{s}'
def smooth(x): x = min(1, max(0, x)); return x * x * (3 - 2 * x)
NW = []
for i, w in enumerate(W):
    n = {}
    for g, x in w.items():
        if g == 'Head': t = 'Neck' if P[i, 2] < COLLAR_TOP else 'Head'
        else: t = MAP.get(g, 'Chest' if g.startswith('Cape') or g.startswith('Feather') else None)
        if t is None: continue
        n[t] = n.get(t, 0) + x
    if 'Head' in w:
        # The hourglass and collar came in with ~35 % of every vertex on the root (now Pelvis): any turn of the glass
        # sheared it and left the bottom cap behind. Rigid: glass 100 % Head, collar 100 % Neck.
        n = {'Neck' if P[i, 2] < COLLAR_TOP else 'Head': 1.0}
    wp = n.get('Pelvis', 0)
    if wp > 0 and P[i, 2] < BELT:
        f = 0.9 * smooth((BELT - P[i, 2]) / max(0.05, BELT - HEM)) * wp
        front = min(1, max(0, 0.5 - (P[i, 1] - float(pel.y)) / 0.25))
        n['Pelvis'] = wp - f
        n['FlapFront'] = n.get('FlapFront', 0) + f * front
        n['FlapBack'] = n.get('FlapBack', 0) + f * (1 - front)
    NW.append(n)
# The sleeves came in almost entirely on the upper arm. Share each sleeve vertex's arm weight between the upper and
# lower arm by how close it is to each segment, so the sleeve bends at the elbow.
def seg_dist(p, a, b):
    ab = b - a; t = max(0.0, min(1.0, float(np.dot(p - a, ab) / np.dot(ab, ab)))); return float(np.linalg.norm(p - (a + t * ab)))
for s in ('L', 'R'):
    sh, el, wr = (np.array(ob[f'ArmUpper.{s}'][0]), np.array(ob[f'ArmLower.{s}'][0]), np.array(ob[f'Hand.{s}'][0]))
    for i, n in enumerate(NW):
        wa = n.get(f'UpperArm.{s}', 0) + n.get(f'LowerArm.{s}', 0)
        if wa <= 0: continue
        du, dl = seg_dist(P[i], sh, el) + 1e-3, seg_dist(P[i], el, wr) + 1e-3
        ku, kl = du ** -4, dl ** -4
        n[f'UpperArm.{s}'] = wa * ku / (ku + kl); n[f'LowerArm.{s}'] = wa * kl / (ku + kl)
# The model is ~1700 loose parts. Parts of the glass that reach below the collar top had their lowest vertices put on
# the Neck, so lifting the glass stretched them into a cone. Every loose part with any vertex on the glass goes to the
# glass as a whole.
import bmesh
_bm = bmesh.new(); _bm.from_mesh(body.data); _bm.verts.ensure_lookup_table()
_seen = set(); _moved = 0
for _v in _bm.verts:
    if _v.index in _seen: continue
    _st = [_v]; _seen.add(_v.index); _part = []
    while _st:
        _a = _st.pop(); _part.append(_a.index)
        for _e in _a.link_edges:
            _b = _e.other_vert(_a)
            if _b.index not in _seen: _seen.add(_b.index); _st.append(_b)
    if any(NW[i].get('Head', 0) >= 0.5 for i in _part):
        for i in _part:
            if NW[i] != {'Head': 1.0}: _moved += 1; NW[i] = {'Head': 1.0}
_bm.free()
print('GLASS PARTS: moved', _moved, 'vertices of glass parts onto Head')
for g in list(body.vertex_groups): body.vertex_groups.remove(g)
groups = {b.name: body.vertex_groups.new(name=b.name) for b in ad.bones}
for i, n in enumerate(NW):
    for t, x in n.items():
        if x > 1e-4: groups[t].add([i], x, 'REPLACE')
for m in body.modifiers:
    if m.type == 'ARMATURE': m.object = rig
body.parent = rig
doomed = [o for o in bpy.data.objects if o == old or (o.type == 'EMPTY' and o.parent == old)]
for o in doomed: bpy.data.objects.remove(o)
print('WEIGHTS', {g.name: sum(1 for n in NW if n.get(g.name, 0) > 0.5) for g in body.vertex_groups})

# ---------- animation helpers ----------
# rot(bone, (x, y, z) degrees): rotation about the ARMATURE axes through the bone's head (applied as a local
# quaternion B^-1 R B, B = the bone's rest orientation); loc(bone, (x, y, z)) metres in armature axes.
def qlocal(name, deg):
    B = rig.data.bones[name].matrix_local.to_3x3()
    R = (Matrix.Rotation(math.radians(deg[2]), 3, 'Z') @ Matrix.Rotation(math.radians(deg[1]), 3, 'Y') @ Matrix.Rotation(math.radians(deg[0]), 3, 'X'))
    return (B.inverted() @ R @ B).to_quaternion()
def vlocal(name, v):
    return rig.data.bones[name].matrix_local.to_3x3().inverted() @ Vector(v)
def key(action_name, frames, pose_fn, loop):
    act = bpy.data.actions.new(action_name)
    rig.animation_data_create(); rig.animation_data.action = act
    if hasattr(rig.animation_data, 'action_slot') and act.slots: rig.animation_data.action_slot = act.slots[0]
    for pb in rig.pose.bones: pb.rotation_mode = 'QUATERNION'
    for f in range(frames + (1 if loop else 0)):
        t = (f % frames) / frames if loop else f / (frames - 1)
        pose = pose_fn(t)
        for pb in rig.pose.bones:
            r, l = pose.get(pb.name, ((0, 0, 0), (0, 0, 0)))
            pb.rotation_quaternion = qlocal(pb.name, r); pb.location = vlocal(pb.name, l)
            pb.keyframe_insert('rotation_quaternion', frame=f); pb.keyframe_insert('location', frame=f)
    act.use_fake_user = True
    act['frames'] = frames; act['loop'] = loop
    print('CLIP', action_name, frames, 'loop' if loop else 'once')
    return act
S = math.sin; C = math.cos; TAU = 2 * math.pi

def curve(keys, u):
    """Periodic Catmull-Rom spline through (phase, value) keys, phase in [0, 1): eased, no corners, loops cleanly."""
    u %= 1.0
    ks = sorted(keys); n = len(ks)
    i = max(j for j in range(n) if ks[j][0] <= u) if u >= ks[0][0] else n - 1
    p1, p2 = ks[i], ks[(i + 1) % n]
    p0, p3 = ks[(i - 1) % n], ks[(i + 2) % n]
    span = (p2[0] - p1[0]) % 1.0 or 1.0
    x = ((u - p1[0]) % 1.0) / span
    v0, v1, v2, v3 = p0[1], p1[1], p2[1], p3[1]
    return 0.5 * ((2 * v1) + (-v0 + v2) * x + (2 * v0 - 5 * v1 + 4 * v2 - v3) * x * x + (-v0 + 3 * v1 - 3 * v2 + v3) * x ** 3)

# ---------- gameplay Idle: 3 s, calm like the game's idles (Eugenie's moves her pelvis 2.5 cm side to side and a few
# millimetres up and down). One slow breath: the chest rises and the shoulders lift, the weight settles onto the left
# leg (hip shifts out, the right knee softens) and back, and the heavy glass follows the body a few frames late.
IDLE_FRAMES = 90
def idle(t):
    br = S(TAU * t)                                  # breath: in on the first half
    br_late = S(TAU * (t - 0.06))                    # the glass and arms follow ~5 frames later
    shift = S(TAU * t + 0.6)                         # weight to the left (+) and back
    shift_late = S(TAU * (t - 0.08) + 0.6)
    p = {
        'Pelvis': ((0, 1.6 * shift, 0), (0.018 * shift, 0, -0.006 + 0.004 * br)),   # hip out over the left leg, drops on the right
        'Spine': ((-1.0 * br, -1.2 * shift, 0), (0, 0, 0)),                        # rib cage lifts (leans back a touch) on the in-breath
        'Chest': ((-1.5 * br, -0.8 * shift_late, 1.2 * S(TAU * t + 2)), (0, 0, 0.006 * br)),
        'Neck': ((0.8 * br_late, 0.6 * shift_late, 0), (0, 0, 0)),
        # the glass: delayed bob (sinks into the collar a hair when the chest drops) and a damped sway
        'Head': ((1.5 * br_late, 3.0 * shift_late, 0), (0, 0, 0.009 * br_late)),
        'FlapFront': ((-1.2 * br_late, 0, -1.5 * shift_late), (0, 0, 0)),
        'FlapBack': ((1.8 * br_late, 0, -2 * shift_late), (0, 0, 0)),
        'Thigh.L': ((0, -1.6 * shift, 0), (0, 0, 0)), 'Thigh.R': ((-3 * max(0.0, shift), -1.6 * shift, 0), (0, 0, 0)),
        'Shin.R': ((5 * max(0.0, shift), 0, 0), (0, 0, 0)),                        # the unloaded knee softens
        'Foot.R': ((-2 * max(0.0, shift), 0, 0), (0, 0, 0)),
    }
    for s_, sg in (('L', 1), ('R', -1)):
        p[f'UpperArm.{s_}'] = ((2 * S(TAU * t - 0.5), sg * (22 + 2.5 * br_late), 0), (0, 0, 0.005 * br))   # shoulders lift with the breath
        p[f'LowerArm.{s_}'] = ((-12 - 2 * br_late, 0, 0), (0, 0, 0))
        p[f'Hand.{s_}'] = ((0, 0, sg * 4 * S(TAU * (t - 0.12))), (0, 0, 0))
    return p

# ---------- gameplay Run: 16 frames (0.533 s), feet down at 12.5 % and 62.5 % like Eugenie's Move (footstep events).
# A real run, exaggerated like the game's (Eugenie's pelvis bobs 24 cm, knees come up to the hip, chest twists +-19):
# per step contact -> down (lowest, knee absorbs) -> passing -> up (push-off, flight) -> next contact. The pelvis bobs
# twice per cycle, shifts over the planted foot, turns towards the forward leg and drops on the swing side; the chest
# counter-twists; arms swing against the legs with bent elbows, a frame behind the shoulders, the mitts a frame behind
# that. The heavy glass lags the bob by 2-3 frames, settles into the collar on landing and sways late with the hips.
CONTACT = (0.125, 0.625)  # left foot, right foot
RUN_FRAMES = 16
F = 1.0 / RUN_FRAMES                                  # one frame in cycle phase
# keys in the leg's own phase u (0 = its heel strike, foot forward; 0.5 = the other foot's strike)
THIGH = [(0.0, -32), (0.08, -22), (0.22, 5), (0.36, 34), (0.5, 22), (0.62, -20), (0.78, -58), (0.9, -48)]
SHIN = [(0.0, 12), (0.08, 38), (0.22, 22), (0.36, 14), (0.5, 70), (0.62, 105), (0.78, 70), (0.9, 25)]
FOOT = [(0.0, -14), (0.08, 0), (0.22, 6), (0.36, 30), (0.5, 26), (0.66, 0), (0.85, -10)]
def step_phase(t): return ((t - CONTACT[0]) * 2) % 1.0   # 0 at every contact, both feet
def pelvis_z(t):
    s_ = step_phase(t)
    return 0.065 * C(TAU * (s_ - 0.62))               # lowest ~1 frame after contact (down), highest in the flight

def run(t):
    s_ = step_phase(t)
    uL = (t - CONTACT[0]) % 1.0
    side = C(TAU * (uL - 0.08))                       # +1 while the left foot carries the weight
    twist = C(TAU * uL)                               # +1 when the left leg is forward
    push = max(0.0, S(TAU * (s_ - 0.2)))              # push-off / flight
    lag = pelvis_z(t - 2.5 * F) - pelvis_z(t)         # the glass trails the bob by 2-3 frames
    p = {
        'Pelvis': ((0, -5 * C(TAU * (uL - 0.08 - F)), -9 * twist), (0.022 * side, 0, -0.03 + pelvis_z(t))),
        # forward lean (more at push-off); the spine straightens out the pelvis roll a frame late and the upper body
        # then sways over the planted foot 2 frames after the hips
        'Spine': ((11 + 3 * push, 5 * C(TAU * (uL - 0.08 - F)) + 3 * C(TAU * (uL - 0.08 - 2 * F)), 5 * C(TAU * (uL - F))), (0, 0, 0)),
        'Chest': ((2 + 2 * push, 1.5 * C(TAU * (uL - 0.08 - 3 * F)), 8 * C(TAU * (uL - 2 * F))), (0, 0, 0)),   # counter-twist
        'Neck': ((-4 * push, -2 * C(TAU * (uL - 3 * F)), -6 * C(TAU * (uL - 3 * F))), (0, 0, 0)),     # head keeps facing ahead
        'Head': ((3 * S(TAU * (s_ - 0.35)), 3.5 * C(TAU * (uL - 0.08 - 3 * F)), 0),
                 (0, 0, 0)),   # its late bob is keyed by ground_lock from the real pelvis motion
        'FlapFront': ((-10 - 10 * C(TAU * (s_ - 0.5 - 2 * F)), 0, 5 * C(TAU * (uL - 2 * F))), (0, 0, 0)),
        'FlapBack': ((26 + 12 * C(TAU * (s_ - 0.55 - 2 * F)), 0, -6 * C(TAU * (uL - 2 * F))), (0, 0, 0)),
    }
    for s2, sg, ph in (('L', 1, CONTACT[0]), ('R', -1, CONTACT[1])):
        u = (t - ph) % 1.0
        p[f'Thigh.{s2}'] = ((curve(THIGH, u), 0, 0), (0, 0, 0))
        p[f'Shin.{s2}'] = ((curve(SHIN, u), 0, 0), (0, 0, 0))
        p[f'Foot.{s2}'] = ((curve(FOOT, u), 0, 0), (0, 0, 0))
        # arm opposite to this side's leg: back when the leg is forward; 1 frame behind the shoulders, hand 1 more
        ua = u - F
        swing = C(TAU * ua)
        p[f'UpperArm.{s2}'] = ((34 * swing, sg * 28, sg * -6 * swing), (0, 0, 0))
        p[f'LowerArm.{s2}'] = ((-48 - 22 * max(0.0, -C(TAU * (ua - F))), 0, 0), (0, 0, 0))   # elbow folds on the forward swing
        p[f'Hand.{s2}'] = ((14 * C(TAU * (ua - 2 * F)), 0, sg * 6), (0, 0, 0))
    return p

TWIRL_LIFT = 0.07   # the glass rises only this much, so its foot stays hidden in the collar
def turn_glass(f, start=0):
    """The glass twirls (0.5.5), by frame (30 fps): a small crouch with the glass settling 1.5 cm into the collar
    (f 0-4), the glass rises 7 cm (f 4-7, ease-out), spins a full turn about its own vertical axis (f 6-16, ease
    in-out) with a coin-like wobble tilt that rises and dies away, drops back (f 16-18, ease-in), squashes and bounces
    (f 18-21) while the body lands its small hop. Returns (crouch, lift, spin, wobble, land, hop)."""
    f = f - start
    crouch = S(math.pi * f / 4) if 0 <= f < 4 else 0
    rise = 1 - (1 - min(1, max(0, (f - 4) / 3))) ** 2
    fall = min(1, max(0, (f - 16) / 2)) ** 2
    lift = TWIRL_LIFT * rise * (1 - fall) - 0.015 * crouch
    x = min(1, max(0, (f - 6) / 10))
    spin = 360 * (0.5 - 0.5 * C(math.pi * x))
    wobble = 6 * S(math.pi * x)                                    # degrees of tilt, precessing with the spin
    land = (S(math.pi * (f - 18) / 3) if 18 <= f < 21 else 0) - (0.35 * S(math.pi * (f - 21) / 2) if 21 <= f < 23 else 0)
    hop = S(math.pi * (f - 4) / 8) if 4 <= f <= 12 else 0
    return crouch, lift, spin, wobble, land, hop

def flip_pose(base, f, start=0):
    crouch, lift, spin, wobble, land, hop = turn_glass(f, start)
    p = dict(base)
    p['Pelvis'] = (base.get('Pelvis', ((0, 0, 0), (0, 0, 0)))[0], (0, 0, -0.05 * crouch + 0.06 * hop - 0.025 * land))
    p['Spine'] = ((4 * crouch - 2 * hop + 3 * land, base.get('Spine', ((0, 0, 0),))[0][1], 0), (0, 0, 0))
    p['Neck'] = ((0, 0, 0), (0, 0, -0.008 * land))
    # Euler XYZ = Rz(spin) Ry Rx(wobble): the tilt is in the glass's own frame and turns with it, like a spinning coin
    p['Head'] = ((wobble, 0, spin), (0, 0, lift - 0.015 * land))
    return p

FLIP_FRAMES = 24
def flip(t):
    f = t * (FLIP_FRAMES - 1)
    p = flip_pose(idle(0), f)
    crouch, lift, spin, wobble, land, hop = turn_glass(f)
    for s_, sg in (('L', 1), ('R', -1)):
        p[f'UpperArm.{s_}'] = ((0, sg * (22 - 14 * hop + 8 * crouch), 0), (0, 0, 0))   # arms flick out a little
        p[f'LowerArm.{s_}'] = ((-12 - 8 * hop, 0, 0), (0, 0, 0))
        p[f'Thigh.{s_}'] = ((-14 * hop - 8 * crouch - 5 * land, 0, 0), (0, 0, 0))
        p[f'Shin.{s_}'] = ((26 * hop + 16 * crouch + 10 * land, 0, 0), (0, 0, 0))
        p[f'Foot.{s_}'] = ((-10 * hop - 8 * crouch - 5 * land, 0, 0), (0, 0, 0))
    return p

# ---------- select screen ----------
# Ticking clock: the right mitt rests on the hip; the LEFT arm (on the viewer's right, so its sweep goes outward and
# never crosses the glass) is a stiff clock hand pivoting at the shoulder in the frontal plane. It ticks clockwise as
# seen from the front, 30 degrees per tick every 14 frames (0.47 s), from 12 o'clock to 5; each tick snaps in 2 frames
# with an overshoot and settles, the body bobs and the glass jiggles with it. Then the arm winds up a little and
# whooshes back counter-clockwise to 12 (time rewinding) and the loop starts again.
TICK = 14
HOURS = 5                          # 12 -> 5 o'clock
REWIND = 10
MENU_FRAMES = TICK * (HOURS + 1) + REWIND
ARM_REST_ANGLE = 0.0               # clock angle of the left arm at rest (measured below)
def shoulder_out(a):
    """The shoulder pops out (and up) as the arm rises, so the hand at 12 o'clock clears the glass."""
    k = max(0.0, C(math.radians(a)))
    return (0.05 + 0.11 * k, 0, 0.02 + 0.05 * k)

def clock_angle(f):
    """Clock angle of the arm (0 = 12 o'clock, clockwise as seen from the front) and the tick impulse, by frame."""
    f = f % MENU_FRAMES
    ticking = TICK * (HOURS + 1)
    if f < ticking:
        k, u = divmod(f, TICK)                     # k = hour shown (0 = 12), u frames since the tick
        a = 30 * k
        if k > 0:
            if u == 0: a = 30 * (k - 1) + 30 * 0.55                                   # 2-frame snap
            elif u == 1: a = 30 * k + 30 * 0.2                                        # overshoot
            else: a += 30 * 0.2 * math.exp(-(u - 1) * 0.9) * C((u - 1) * 1.9)         # settle
        impulse = math.exp(-u * 0.55) if k > 0 else 0
        return a, impulse
    r = (f - ticking) / REWIND                      # rewind: wind up, whoosh back, tiny overshoot past 12
    top = 30 * HOURS
    if r < 0.25: return top + 8 * S(math.pi * r / 0.25 * 0.5), 0
    x = (r - 0.25) / 0.75
    return (top + 8) * (1 - smooth(x)) - 6 * S(math.pi * x) * x, 0

def menu_idle(t):
    f = round(t * MENU_FRAMES)
    a, imp = clock_angle(f)
    a = 10 + a * 140 / 150          # 12 o'clock tilted 10 degrees out so the mitt clears the glass on screen
    p = {
        'Pelvis': ((0, 0, 0), (0, 0, -0.012 * imp)),
        'Spine': ((0, -2 - 3 * max(0.0, C(math.radians(a))), 0), (0, 0, 0)),   # leans away from the raised arm
        'Chest': ((0, -2 - 1.5 * imp, 0), (0, 0, 0)),
        'Neck': ((0, 0, 0), (0, 0, 0)),
        'Head': ((0, -3 * imp * C((f % TICK) * 1.6), 0), (0, 0, 0)),   # the glass jiggles on each tick
        # right mitt on the hip: arm out and back, forearm folded in, hand turned in
        'UpperArm.R': ((18, -48, 18), (0, 0, 0)),
        'LowerArm.R': ((0, 20, -75), (0, 0, 0)),
        'Hand.R': ((0, 0, -25), (0, 0, 0)),
        # left arm = the clock hand: one rigid rotation in the frontal plane (armature Y), straight elbow and wrist
        'UpperArm.L': ((0, a - ARM_REST_ANGLE, 0), shoulder_out(a)),
        'LowerArm.L': (STRAIGHT_LOWER_L, (0, 0, 0)),     # elbow locked: forearm in line with the upper arm
        'Hand.L': (STRAIGHT_HAND_L, (0, 0, 0)),          # mitt pointing along the arm, the tip of the clock hand
        'Thigh.L': ((0, 3, 0), (0, 0, 0)), 'Thigh.R': ((0, -5, 0), (0, 0, 0)),
        'FlapFront': ((-2 * imp, 0, 0), (0, 0, 0)), 'FlapBack': ((2 * imp, 0, 0), (0, 0, 0)),
    }
    return p

SELECT_FRAMES = 24
def select(t):
    """Picked in character select (0.5.5): from the clock pose, a small crouch and hop while the glass twirls (the same
    twirl as the gameplay Flip); the clock arm ticks one hour forward on take-off and back to 12 after the landing."""
    f = t * (SELECT_FRAMES - 1)
    p = flip_pose(menu_idle(0), f)
    crouch, lift, spin, wobble, land, hop = turn_glass(f)
    for s_ in ('L', 'R'):
        p[f'Thigh.{s_}'] = ((-16 * hop - 10 * crouch - 6 * land, menu_idle(0).get(f'Thigh.{s_}', ((0, 0, 0),))[0][1], 0), (0, 0, 0))
        p[f'Shin.{s_}'] = ((28 * hop + 18 * crouch + 12 * land, 0, 0), (0, 0, 0))
        p[f'Foot.{s_}'] = ((-12 * hop - 10 * crouch - 6 * land, 0, 0), (0, 0, 0))
    def tick(u):
        if u < 0: return 0.0
        if u < 1: return 0.55
        if u < 2: return 1.2
        return 1 + 0.2 * math.exp(-(u - 2) * 0.9) * C((u - 2) * 1.9)
    hour = tick(f - 4) - tick(f - 18)
    a = 10 + 28 * hour
    p['UpperArm.L'] = ((0, a - ARM_REST_ANGLE, 0), shoulder_out(a))
    return p

# the left arm's clock angle at rest (shoulder -> hand, frontal plane, 0 = up, clockwise from the front = toward +X)
_sh = rig.data.bones['UpperArm.L'].head_local; _hd = rig.data.bones['UpperArm.L'].tail_local   # the straightened arm follows the upper arm
ARM_REST_ANGLE = math.degrees(math.atan2(_hd.x - _sh.x, _hd.z - _sh.z))
print('ARM rest clock angle', round(ARM_REST_ANGLE, 1))
# rotations (armature-axis Euler degrees, as qlocal takes them) that bring the forearm and the mitt in line with the
# upper arm, so the whole arm is one straight hand
def _align(child, ref):
    bones = rig.data.bones
    d_ref = (bones[ref].tail_local - bones[ref].head_local).normalized()
    d_ch = (bones[child].tail_local - bones[child].head_local).normalized()
    q = d_ch.rotation_difference(d_ref)
    e = q.to_matrix().to_euler('XYZ')
    return tuple(math.degrees(x) for x in e)
STRAIGHT_LOWER_L = _align('LowerArm.L', 'UpperArm.L')
STRAIGHT_HAND_L = _align('Hand.L', 'UpperArm.L')
# the hand is a child of the forearm: its alignment must not count the forearm's correction twice
from mathutils import Euler
_q_low = Euler([math.radians(x) for x in STRAIGHT_LOWER_L], 'XYZ').to_quaternion()
_q_hand = Euler([math.radians(x) for x in STRAIGHT_HAND_L], 'XYZ').to_quaternion()
HAND_ROLL = float(__import__('os').environ.get('HAND_ROLL', '0'))    # mitt roll about the arm; 0 = narrowest tip (90 shows the palm: reads as waving)
_d_up = (rig.data.bones['UpperArm.L'].tail_local - rig.data.bones['UpperArm.L'].head_local).normalized()
from mathutils import Quaternion
_q_hand = Quaternion(_d_up, math.radians(HAND_ROLL)) @ _q_hand
STRAIGHT_HAND_L = tuple(math.degrees(x) for x in (_q_low.inverted() @ _q_hand).to_matrix().to_euler('XYZ'))
print('ARM straighten lower', [round(x, 1) for x in STRAIGHT_LOWER_L], 'hand', [round(x, 1) for x in STRAIGHT_HAND_L])


def ground_lock(action_name):
    """Keeps the carrying foot on the ground: for every frame where a foot is in its stance phase (contact to toe-off),
    moves the pelvis so that foot's lowest point (ankle or toe) sits at its rest height. Flight frames keep the
    designed bob, shifted by the average of the neighbouring corrections. Prints the corrections."""
    act = bpy.data.actions[action_name]
    rig.animation_data.action = act
    if hasattr(rig.animation_data, 'action_slot') and act.slots: rig.animation_data.action_slot = act.slots[0]
    n = int(act['frames'])
    rest = {s_: min(rig.data.bones[f'Foot.{s_}'].head_local.z, rig.data.bones[f'Foot.{s_}'].tail_local.z) for s_ in ('L', 'R')}
    fix = {}
    for f in range(n):
        bpy.context.scene.frame_set(f)
        t = f / n
        for s_, ph in (('L', CONTACT[0]), ('R', CONTACT[1])):
            u = (t - ph) % 1.0
            if u < 0.23:   # heel strike to mid-stance: the toe-off and the flight keep the designed bob
                pb = rig.pose.bones[f'Foot.{s_}']
                low = min((rig.matrix_world @ pb.head).z, (rig.matrix_world @ pb.tail).z)
                fix[f] = rest[s_] - low
    known = sorted(fix)
    for f in range(n):
        if f not in fix:
            prev = max([k for k in known if k < f] or [known[-1] - n]); nxt = min([k for k in known if k > f] or [known[0] + n])
            a_, b_ = fix[prev % n], fix[nxt % n]; x = (f - prev) / (nxt - prev)
            fix[f] = a_ + (b_ - a_) * x
    pb = rig.pose.bones['Pelvis']
    base = []
    for f in range(n):
        bpy.context.scene.frame_set(f); base.append(pb.location.copy())
    for f in range(n + 1):
        pb.location = base[f % n] + vlocal('Pelvis', (0, 0, fix[f % n])); pb.keyframe_insert('location', frame=f)
    print('GROUNDLOCK', action_name, [round(fix[f], 3) for f in range(n)])
    # The heavy glass trails the body's real bob by 2.5 frames: it sinks into the collar as the body lands and
    # floats up late after the push-off. The collar (Neck) trails 1.5 frames by a smaller share, so the two add up.
    Z = []
    for f in range(n):
        bpy.context.scene.frame_set(f); Z.append((rig.matrix_world @ pb.head).z)
    keys = [(f / n, Z[f]) for f in range(n)]
    hb = rig.pose.bones['Head']
    hbase = []
    for f in range(n):
        bpy.context.scene.frame_set(f); hbase.append(hb.location.copy())
    offs = []
    for f in range(n + 1):
        late = curve(keys, ((f % n) - 2.5) / n)
        off = 0.32 * (late - Z[f % n])          # linear (no clamp to saturate into a pop): at most ~3 cm here
        offs.append(round(off, 3))
        hb.location = hbase[f % n] + vlocal('Head', (0, 0, off)); hb.keyframe_insert('location', frame=f)
    nb = rig.pose.bones['Neck']
    nbase = []
    for f in range(n):
        bpy.context.scene.frame_set(f); nbase.append(nb.location.copy())
    for f in range(n + 1):
        off = 0.15 * (curve(keys, ((f % n) - 1.5) / n) - Z[f % n])
        nb.location = nbase[f % n] + vlocal('Neck', (0, 0, off)); nb.keyframe_insert('location', frame=f)
    print('GLASSLAG', action_name, offs[:n])

key('MenuIdle', MENU_FRAMES, menu_idle, True)
key('Select', SELECT_FRAMES, select, False)
key('Idle', IDLE_FRAMES, idle, True)
key('Run', RUN_FRAMES, run, True)
ground_lock('Run')
key('Flip', FLIP_FRAMES, flip, False)
def lean_report():
    rig.animation_data.action = bpy.data.actions['Run']
    if hasattr(rig.animation_data, 'action_slot') and bpy.data.actions['Run'].slots: rig.animation_data.action_slot = bpy.data.actions['Run'].slots[0]
    for f in (0, 2, 6, 10):
        sc.frame_set(f); pb = rig.pose.bones
        pel = rig.matrix_world @ pb['Pelvis'].head; hd = rig.matrix_world @ pb['Head'].head; hdt = rig.matrix_world @ pb['Head'].tail
        lean = math.degrees(math.atan2(-(hd.y - pel.y), hd.z - pel.z))          # + = top ahead of the pelvis (facing -Y)
        tilt = math.degrees(math.atan2(-(hdt.y - hd.y), hdt.z - hd.z))
        print('LEAN frame', f, 'body lean fwd %.1f deg' % lean, 'glass tilt fwd %.1f deg' % tilt)
lean_report()
rig.animation_data.action = bpy.data.actions['Idle']
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('SAVED', OUT)
