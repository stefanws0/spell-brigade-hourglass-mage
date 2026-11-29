# Give the Hourglass Mage its own skeleton and its own Idle / Run / Flip animations (rig v6).
#   blender -b HourglassMage_rigged_v5.blend -P build_rig_v6.py -- <out.blend>
#
# Skeleton (Blender armature space, the character faces -Y, +X is its left):
#   Root (ground) > Pelvis > Spine > Chest > Neck (collar ring) > Head (the glass, pivot at the hourglass waist)
#   Chest > UpperArm/LowerArm/Hand .L/.R      Pelvis > Thigh/Shin/Foot .L/.R      Pelvis > FlapFront, FlapBack (coat)
# Joint positions come from the v5 model, whose arms were already fitted to the old (Eugenie) arm chain, plus measured
# points of the hourglass (waist, collar) and the coat (belt, hem). Weights are the v5 weights moved onto the new bones,
# the hourglass split into collar (Neck) and glass (Head), and the lower coat handed to two flap bones.
# Clips are keyed procedurally in the game's chunky, bouncy style at 30 fps:
#   Idle 30 frames (1.0 s, loop), Run 16 frames (0.533 s, loop; feet down at 12.5 % and 62.5 % like Eugenie's Move,
#   where the game's footstep events are), Flip 21 frames (0.7 s, one shot: the glass turns a full circle on its waist).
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
bone('Head', (hx, hy, waist), (hx, hy, waist + 0.3), 'Neck')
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

def idle(t):
    b = S(TAU * t)
    p = {
        'Pelvis': ((0, 0, 0), (0, 0, -0.012 + 0.012 * b)),
        'Spine': ((1.5 * b, 0, 0), (0, 0, 0)),
        'Chest': ((2.5 * b, 0, 1.5 * S(TAU * t + 1)), (0, 0, 0)),
        'Neck': ((-2 * b, 4 * S(TAU * t + 0.6), 0), (0, 0, 0)),
        'Head': ((0, 2.5 * S(TAU * t + 1.2), 0), (0, 0, 0)),
        'FlapFront': ((-2 * b, 0, 0), (0, 0, 0)), 'FlapBack': ((3 * b, 0, 0), (0, 0, 0)),
    }
    for s, sg in (('L', 1), ('R', -1)):
        p[f'UpperArm.{s}'] = ((4 * S(TAU * t + 0.4), sg * (22 + 3 * b), 0), (0, 0, 0))   # mitts hang close to the body
        p[f'LowerArm.{s}'] = ((-12 - 3 * b, 0, 0), (0, 0, 0))
        p[f'Hand.{s}'] = ((0, 0, sg * 6 * S(TAU * t + 0.8)), (0, 0, 0))
    return p

CONTACT = (0.125, 0.625)  # left foot, right foot (same phases as the game's Move clip footstep events)
def run(t):
    hop = S(TAU * (t - CONTACT[0])) ** 2          # 0 at each foot contact, 1 mid-air
    stride = C(TAU * (t - CONTACT[0]))            # +1 when the left foot is forward
    flut = S(2 * TAU * t)
    p = {
        'Pelvis': ((0, 0, -7 * stride), (0, 0, -0.05 + 0.10 * hop)),
        'Spine': ((13 - 3 * hop, 0, 0), (0, 0, 0)),          # lean forward into the run
        'Chest': ((3, 3 * stride, 9 * stride), (0, 0, 0)),
        'Neck': ((2 * hop, 0, -3 * stride), (0, 0, 0)),             # no counter-tilt: the glass stays in line with the body
        'Head': ((2 * S(2 * TAU * (t - 0.2)), 2 * S(TAU * (t - 0.2)), 0), (0, 0, 0)),   # a tiny lag, otherwise upright
        'FlapFront': ((-12 - 8 * hop, 0, 4 * stride), (0, 0, 0)),
        'FlapBack': ((28 + 12 * flut, 0, -5 * stride), (0, 0, 0)),
    }
    for s, sg, ph in (('L', 1, CONTACT[0]), ('R', -1, CONTACT[1])):
        c = C(TAU * (t - ph)); sw = S(TAU * (t - ph))
        p[f'Thigh.{s}'] = ((-38 * c, 0, 0), (0, 0, 0))                           # forward at its contact
        p[f'Shin.{s}'] = ((10 + 55 * max(0.0, sw), 0, 0), (0, 0, 0))            # knee folds on the way back
        p[f'Foot.{s}'] = ((-15 * c, 0, 0), (0, 0, 0))
        p[f'UpperArm.{s}'] = ((34 * c, sg * 30, 0), (0, 0, 0))                   # arms pump against the legs, tucked in
        p[f'LowerArm.{s}'] = ((-35 - 15 * max(0.0, -c), 0, 0), (0, 0, 0))
        p[f'Hand.{s}'] = ((10 * c, 0, 0), (0, 0, 0))
    return p

def flip(t):
    base = idle(0)
    ease = lambda x: x * x * (3 - 2 * x)
    a = min(1, t / 0.18); spin = ease(min(1, max(0, (t - 0.18) / 0.6))); s2 = max(0, (t - 0.78) / 0.22)
    crouch = math.sin(math.pi * a) * (1 - spin) if t < 0.18 else 0
    settle = math.sin(s2 * math.pi * 2) * (1 - s2) if t > 0.78 else 0
    lift = math.sin(math.pi * min(1, t / 0.85))
    p = dict(base)
    p['Pelvis'] = ((0, 0, 0), (0, 0, -0.05 * crouch + 0.06 * lift * (1 - s2)))
    p['Neck'] = ((-10 * crouch + 6 * settle, 0, 0), (0, 0, 0))
    p['Head'] = ((-360 * spin, 0, 8 * settle), (0, 0, 0.05 * lift * (1 - s2)))  # the full turn
    p['Chest'] = ((-8 * lift, 0, 0), (0, 0, 0))
    for s, sg in (('L', 1), ('R', -1)):
        p[f'UpperArm.{s}'] = ((0, sg * (12 - 55 * lift), 0), (0, 0, 0))            # arms fly up
        p[f'LowerArm.{s}'] = ((-20 * lift, 0, 0), (0, 0, 0))
    return p

# ---------- select screen ----------
def menu_idle(t):
    """Signature pose for the character-select screen: left mitt on the hip, right mitt raised to the glass and
    tapping it twice per loop, the glass tilted towards the tapping hand, a little weight shift."""
    b = S(TAU * t)
    tap = max(0.0, S(TAU * 2 * t)) ** 3          # two taps per loop
    p = {
        'Pelvis': ((0, 0, 4 * b), (0.01 * b, 0, -0.01 + 0.008 * S(TAU * 2 * t))),
        'Spine': ((-3, 2 * b, 0), (0, 0, 0)),
        'Chest': ((-2, -3, 4 + 2 * b), (0, 0, 0)),
        'Neck': ((-4, -9 + 2 * b, 6), (0, 0, 0)),
        'Head': ((0, -3 * tap, 0), (0, 0, 0)),
        # left mitt on the hip: arm down and back, elbow out, hand turned in
        'UpperArm.L': ((18, 48, -18), (0, 0, 0)),
        'LowerArm.L': ((0, -20, 75), (0, 0, 0)),
        'Hand.L': ((0, 0, 25), (0, 0, 0)),
        # right mitt up at the glass
        'UpperArm.R': ((-35, 20, 25), (0, 0, 0)),
        'LowerArm.R': ((-70 + 8 * tap, 0, 0), (0, 0, 0)),
        'Hand.R': ((-20 + 30 * tap, 0, 0), (0, 0, 0)),
        'Thigh.L': ((0, -4, 0), (0, 0, 0)), 'Thigh.R': ((0, 6, 0), (0, 0, 0)),
        'FlapFront': ((-2 * b, 0, 0), (0, 0, 0)), 'FlapBack': ((3 * b, 0, 0), (0, 0, 0)),
    }
    return p

def select(t):
    """Picked in character select: crouch, hop, the glass turns a full circle at the top of the hop, land, settle."""
    base = menu_idle(0)
    ease = lambda x: x * x * (3 - 2 * x)
    crouch = S(math.pi * min(1, t / 0.2)) if t < 0.2 else 0
    air = S(math.pi * min(1, max(0, (t - 0.18) / 0.5)))
    spin = ease(min(1, max(0, (t - 0.22) / 0.45)))
    land = S(math.pi * min(1, max(0, (t - 0.68) / 0.2))) if t > 0.68 else 0
    p = {k: v for k, v in base.items()}
    p['Pelvis'] = ((0, 0, 0), (0, 0, -0.06 * crouch + 0.28 * air - 0.04 * land))
    p['Spine'] = ((6 * crouch - 6 * air, 0, 0), (0, 0, 0))
    p['Neck'] = ((0, 0, 0), (0, 0, 0))
    p['Head'] = ((-360 * spin, 0, 0), (0, 0, 0.06 * air))
    for s_, sg in (('L', 1), ('R', -1)):
        p[f'UpperArm.{s_}'] = ((0, sg * (20 - 70 * air), 0), (0, 0, 0))   # arms fly up in the hop
        p[f'LowerArm.{s_}'] = ((-15 * air, 0, 0), (0, 0, 0))
        p[f'Hand.{s_}'] = ((0, 0, 0), (0, 0, 0))
        p[f'Thigh.{s_}'] = ((-25 * air, 0, 0), (0, 0, 0))
        p[f'Shin.{s_}'] = ((45 * air, 0, 0), (0, 0, 0))
    return p

key('MenuIdle', 40, menu_idle, True)
key('Select', 24, select, False)
key('Idle', 30, idle, True)
key('Run', 16, run, True)
key('Flip', 21, flip, False)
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
