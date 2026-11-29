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
BASE_Z = float(min(P[i, 2] for i in range(len(P)) if 'Head' in W[i]))   # underside of the hourglass's base plate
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
BASE_PIVOT = Vector((hx, hy, BASE_Z + 0.01))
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
        # 0.6.2: the gold rings below the old cut are the hourglass's own base plate, not a collar: with them on the
        # Neck the twirl lifted the glass off its base ("the base is missing during the spin"). The whole hourglass
        # is one rigid piece on the glass bone; the Neck bone carries no vertices any more.
        n = {'Head': 1.0}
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
        ku, kl = du ** -1, dl ** -1   # a soft elbow: the sleeve bends over a longer stretch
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
# Arm weights that strayed (0.6.2): the right arm carried 220 vertices of the back cape and the robe (up to 35 cm from
# the arm), so moving the arm dragged the cloth around ("clothing warps"). An arm group only keeps vertices within
# 16 cm of its own arm (shoulder -> elbow -> wrist -> mitt); the rest goes back to the torso.
def _seg(p, a, b):
    ab = b - a; t = max(0.0, min(1.0, float(np.dot(p - a, ab) / np.dot(ab, ab)))); return float(np.linalg.norm(p - (a + t * ab)))
_stray = 0
for _s in ('L', 'R'):
    _hc = P[dom == f'Hand.{_s}'].mean(0); _wr = np.array(ob[f'Hand.{_s}'][0])
    _ch = [np.array(ob[f'ArmUpper.{_s}'][0]), np.array(ob[f'ArmLower.{_s}'][0]), _wr, _hc + (_hc - _wr)]   # through the whole mitt
    for i, n in enumerate(NW):
        arm = [g for g in n if g in (f'UpperArm.{_s}', f'LowerArm.{_s}')]   # the mitts are measured and fine
        if not arm: continue
        d = min(_seg(P[i], _ch[k], _ch[k + 1]) for k in range(3))
        if d > 0.16:
            for g in arm: n.pop(g)
            if not n: n['Chest' if P[i, 2] > 0.95 else 'Spine' if P[i, 2] > 0.75 else 'Pelvis'] = 1.0
            _stray += 1
print('ARM STRAYS: removed arm weights from', _stray, 'vertices')
# Same for the legs: the coat's back panel was partly on the thighs (up to 40 cm from them), so every stride tore the
# coat. Leg groups keep only vertices within 16 cm of their own leg; the coat goes to the pelvis and the flaps.
_lstray = 0
for _s in ('L', 'R'):
    _ch = [np.array(ob[f'LegUpper.{_s}'][0]), np.array(ob[f'LegLower.{_s}'][0]), np.array(ob[f'Foot.{_s}'][0]), np.array(ob[f'Toes.{_s}'][1])]
    for i, n in enumerate(NW):
        leg = [g for g in n if g in (f'Thigh.{_s}', f'Shin.{_s}')]
        if not leg: continue
        if min(_seg(P[i], _ch[k], _ch[k + 1]) for k in range(3)) > 0.16:
            for g in leg: n.pop(g)
            if not n: n['FlapBack' if P[i, 1] > float(pel.y) + 0.05 else 'FlapFront' if P[i, 1] < float(pel.y) - 0.05 else 'Pelvis'] = 1.0
            _lstray += 1
print('LEG STRAYS: removed leg weights from', _lstray, 'vertices')
# ---------- puppet shoulders (0.6.4) ----------
# Stefan: "the arms/sleeves are too connected to the body, still morphing the body". Like a puppet joint, each sleeve
# is now its own piece: every face is either sleeve (left or right) or torso, the seam between them is ripped (the
# shared vertices are split), the sleeves sit 100 % on their arm bones and the torso, robe, collar and scarf carry no
# arm weight at all. A raised arm then moves its sleeve as a closed tube over the body and never pulls the cloth.
# (Eugenie still blends 5 % of her vertices across the armpit; her short sleeves hide it, Horatio's coat doesn't.)
import bmesh
ARM_GROUPS = {s_: (f'UpperArm.{s_}', f'LowerArm.{s_}', f'Hand.{s_}') for s_ in ('L', 'R')}
_SH = {s_: (np.array(ob[f'ArmUpper.{s_}'][0]), (lambda d: d / np.linalg.norm(d))(np.array(ob[f'ArmUpper.{s_}'][1]) - np.array(ob[f'ArmUpper.{s_}'][0]))) for s_ in ('L', 'R')}
SLEEVE_CUT = 0.08   # the sleeve starts this far down the arm from the shoulder joint; above it is coat (shoulder pads, trim)
def _vclass(i, n):
    for s_, gs in ARM_GROUPS.items():
        if sum(n.get(g, 0.0) for g in gs) >= 0.5:
            S0, u0 = _SH[s_]
            return s_ if float(np.dot(P[i] - S0, u0)) > SLEEVE_CUT else 'T'
    return 'T'
_vc = [_vclass(i, n) for i, n in enumerate(NW)]
# The model is ~1700 small loose patches. Decide per patch (never tear one in two), by its weights and shape, not by
# where its middle sits (0.7.1 did that and long trim slivers landed on the wrong side, sticking out as shards):
#  - long thin patches round a shoulder (pad edges, trim) go to the coat and are tucked into the shoulder ball;
#  - a patch rides with the arm when most of its weight is on that arm and most of its vertices are down the arm
#    from the joint; anything else is coat;
#  - coat patches outside a shoulder joint are tucked into the shoulder ball (10 cm), whole patch at a time.
def _armw(i, s_):
    return sum(NW[i].get(g, 0.0) for g in ARM_GROUPS[s_])
_bmp = bmesh.new(); _bmp.from_mesh(body.data); _bmp.verts.ensure_lookup_table()
_seenp = set(); _n_thin = 0; _n_sleeve = 0; _tucked = 0; _moved = set()
def _tuck(part, s_, r=0.095):
    global _tucked
    S0, u0 = _SH[s_]
    for i in part:
        d = P[i] - S0; L = float(np.linalg.norm(d))
        if L > r:
            P[i] = S0 + d * (r / L); _moved.add(i); _tucked += 1
for _v in _bmp.verts:
    if _v.index in _seenp: continue
    _st = [_v]; _seenp.add(_v.index); _part = []
    while _st:
        _a = _st.pop(); _part.append(_a.index)
        for _e in _a.link_edges:
            _b = _e.other_vert(_a)
            if _b.index not in _seenp: _seenp.add(_b.index); _st.append(_b)
    if any('Head' in NW[i] for i in _part):
        for i in _part: _vc[i] = 'T'
        continue
    Q = P[_part]
    near = min(('L', 'R'), key=lambda s_: float(np.min(np.linalg.norm(Q - _SH[s_][0], axis=1))))
    dnear = float(np.min(np.linalg.norm(Q - _SH[near][0], axis=1)))
    ext = np.sort(np.linalg.svd(Q - Q.mean(0), compute_uv=False))[::-1] if len(_part) >= 3 else np.array([0, 0, 0])
    thin = len(_part) >= 3 and ext[0] > 0.02 and ext[1] < ext[0] / 3.5
    S0, u0 = _SH[near]
    proj = (Q - S0) @ u0
    armw = sum(_armw(i, near) for i in _part) / len(_part)
    # only what lies outside the shoulder joint (the side the sleeve covered at rest) is ever tucked; the chest,
    # its trim and the collar stay exactly as modelled
    outside = float(np.mean((Q[:, 0] - S0[0]) * (1 if near == 'L' else -1))) > -0.01
    # radial distance from the arm itself (shoulder -> elbow -> wrist): flat coat panels under the armpit carry arm
    # weight too, but they sit well away from the sleeve tube; riding with the arm they swung out as dark shards
    _wr = np.array(ob[f'Hand.{near}'][0]); _hc = P[dom == f'Hand.{near}'].mean(0)
    _ch = [np.array(ob[f'ArmUpper.{near}'][0]), np.array(ob[f'ArmLower.{near}'][0]), _wr, _hc + (_hc - _wr)]
    rad = [min(_seg(P[i], _ch[k], _ch[k + 1]) for k in range(3)) for i in _part]
    hand = sum(NW[i].get(f'Hand.{near}', 0.0) for i in _part) / len(_part) >= 0.5
    tube = hand or (max(rad) <= 0.2 and float(np.mean(rad)) <= 0.14)
    if armw >= 0.5 and tube and float(np.mean(proj > 0.04)) >= 0.5 and not (thin and float(np.mean(proj)) < 0.12):
        _c = near; _n_sleeve += 1
    else:
        _c = 'T'
        if dnear < 0.22 and outside:
            if thin: _n_thin += 1
            _tuck(_part, near)
    for i in _part: _vc[i] = _c
_bmp.free()
# The sleeve's top rim sits 4-10 cm down the arm; with the arm raised overhead it swings out past the shoulder ball and
# shows as flaps. Round the sleeve top into the ball: sleeve vertices near the joint are drawn in to 10 cm from it,
# easing back to the modelled sleeve 12 cm down the arm.
_capped = 0
for i in range(len(P)):
    s_ = _vc[i]
    if s_ not in ('L', 'R'): continue
    S0, u0 = _SH[s_]
    d = P[i] - S0; L = float(np.linalg.norm(d)); pr = float(np.dot(d, u0))
    if L > 0.1 and pr < 0.12:
        k = smooth((pr - 0.05) / 0.07)
        Lt = 0.1 + (L - 0.1) * k
        if Lt < L - 1e-4:
            P[i] = S0 + d * (Lt / L); _moved.add(i); _capped += 1
print('SLEEVE CAPS: rounded', _capped, 'sleeve-top vertices into the shoulder balls')
if _moved:
    for i in _moved: body.data.vertices[i].co = Vector(P[i])
    body.data.update()
print('SHOULDER PATCHES:', _n_sleeve, 'sleeve patches,', _n_thin, 'thin trim slivers to the coat; tucked', _tucked, 'coat vertices into the shoulder balls')
_bm = bmesh.new(); _bm.from_mesh(body.data)
_orig = _bm.verts.layers.int.new('orig')
_bm.verts.ensure_lookup_table()
for v in _bm.verts: v[_orig] = v.index
def _fclass(f):
    cs = [_vc[v[_orig]] for v in f.verts]
    for s_ in ('L', 'R'):
        if cs.count(s_) * 2 > len(cs): return s_
    return 'T'
_fc = {f.index: _fclass(f) for f in _bm.faces}
_seam = [e for e in _bm.edges if len({_fc[f.index] for f in e.link_faces}) > 1]
bmesh.ops.split_edges(_bm, edges=_seam)
_bm.faces.ensure_lookup_table()
# vertices still shared by faces of two classes only through a corner: separate those fans too
_fcls = {}
for f in _bm.faces:
    for v in f.verts: _fcls.setdefault(v, set()).add(_fclass(f))
for v, cl in list(_fcls.items()):
    if len(cl) > 1 and v.is_valid: bmesh.utils.vert_separate(v, list(v.link_edges))
_bm.verts.ensure_lookup_table(); _bm.faces.ensure_lookup_table()
_newclass = {}
for f in _bm.faces:
    c = _fclass(f)
    for v in f.verts: _newclass[v.index] = c
# shoulder balls: a ball of coat round each shoulder joint (on the chest), so a raised arm shows coat, not a hole
_uv = _bm.loops.layers.uv.active
_balls = 0
for s_ in ('L', 'R'):
    S0, u0 = _SH[s_]
    centre = Vector(S0 + u0 * 0.02)
    # colour: the coat's purple, taken from the chest just inside the shoulder (on the body side, level with it)
    best, buv = 9.0, None
    sx = 1 if s_ == 'L' else -1
    for f in _bm.faces:
        if _fclass(f) != 'T': continue
        for l in f.loops:
            c = l.vert.co
            if abs(c.z - centre.z) > 0.06 or (c.x - centre.x) * sx > -0.06 or c.y < -0.05: continue
            dd = (c - centre).length
            if dd < best: best, buv = dd, l[_uv].uv.copy()
    res = bmesh.ops.create_uvsphere(_bm, u_segments=14, v_segments=9, radius=0.105, matrix=Matrix.Translation(centre))
    for v in res['verts']:
        v[_orig] = -1
        for f in v.link_faces:
            for l in f.loops: l[_uv].uv = buv
    _balls += len(res['verts'])
_bm.verts.ensure_lookup_table(); _bm.faces.ensure_lookup_table()
for f in _bm.faces:
    if any(v[_orig] < 0 for v in f.verts):
        for v in f.verts: _newclass[v.index] = 'T'
_src = [v[_orig] for v in _bm.verts]
_ripped = len(_bm.verts) - len(P)
_bm.to_mesh(body.data); body.data.update(); _bm.free()
NW2 = []
for i, o in enumerate(_src):
    if o < 0:
        NW2.append({'Chest': 1.0}); continue
    n = dict(NW[o]); c = _newclass.get(i, _vc[o])
    if c in ('L', 'R'):
        n = {g: x for g, x in n.items() if g in ARM_GROUPS[c]} or {f'UpperArm.{c}': 1.0}
    else:
        n = {g: x for g, x in n.items() if not g.startswith(('UpperArm', 'LowerArm', 'Hand'))} or {'Chest': 1.0}
    t = sum(n.values()); NW2.append({g: x / t for g, x in n.items()})
NW = NW2
P = np.array([v.co[:] for v in body.data.vertices])
print('PUPPET SHOULDERS: shoulder balls', _balls, 'vertices;', 'ripped the sleeve seams,', _ripped, 'vertices split;', sum(1 for i in range(len(NW)) if _newclass.get(i) in ('L', 'R')), 'sleeve vertices')
# The model is ~1700 loose parts welded only by position, and the cloth weights jump between neighbouring parts, so
# the seams open and the cloth creases when the body bends. Smooth the cloth weights over space (Gaussian), only
# within one piece: torso with torso, each sleeve with itself. The glass, mitts, legs and feet keep theirs.
from mathutils import kdtree as _kdt
_SMOOTH = {'Pelvis', 'Spine', 'Chest', 'Neck', 'FlapFront', 'FlapBack', 'UpperArm.L', 'LowerArm.L', 'UpperArm.R', 'LowerArm.R'}
_ok = [all(g in _SMOOTH for g in n) and len(n) > 0 for n in NW]
_reg = [_newclass.get(i, 'T') for i in range(len(NW))]
_kd = _kdt.KDTree(len(P))
for i in range(len(P)): _kd.insert(P[i], i)
_kd.balance()
_new = []
for i, n in enumerate(NW):
    if not _ok[i]: _new.append(n); continue
    acc = {}; tot = 0.0
    sg = 0.045 if _reg[i] == 'T' else 0.06
    for co_, j, d in _kd.find_range(P[i], 3 * sg):
        if not _ok[j] or _reg[j] != _reg[i]: continue
        w = math.exp(-d * d / (2 * sg * sg)); tot += w
        for g, x in NW[j].items(): acc[g] = acc.get(g, 0.0) + w * x
    _new.append({g: x / tot for g, x in acc.items() if x / tot > 0.01} if tot > 0 else n)
NW = _new
print('CLOTH SMOOTH: smoothed', sum(_ok), 'vertices')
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
            if pb.name == 'Head' and not pose.get('_free_head'):
                r, l = seated_head(r, l)
            pb.rotation_quaternion = r if isinstance(r, Quaternion) else qlocal(pb.name, r); pb.location = vlocal(pb.name, l)
            pb.keyframe_insert('rotation_quaternion', frame=f); pb.keyframe_insert('location', frame=f)
    act.use_fake_user = True
    act['frames'] = frames; act['loop'] = loop
    print('CLIP', action_name, frames, 'loop' if loop else 'once')
    return act
S = math.sin; C = math.cos; TAU = 2 * math.pi
# ---------- the glass stays seated (0.6.4) ----------
# Since the base plate moves with the glass (0.6.2), any lift or a tilt about the glass's centre opened a gap between
# the base and the body (Stefan: "the head looks less connected"). Outside the Flip/Select twirl the glass only
# rocks about the middle of its base underside and never lifts.
# BASE_PIVOT (the middle of the base underside) is set where the Head bone is made
def seated_head(r, l):
    R = (r if isinstance(r, Quaternion) else (Matrix.Rotation(math.radians(r[2]), 3, 'Z') @ Matrix.Rotation(math.radians(r[1]), 3, 'Y')
         @ Matrix.Rotation(math.radians(r[0]), 3, 'X')).to_quaternion())
    h = rig.data.bones['Head'].head_local
    d = BASE_PIVOT - h
    t = d - R @ d                              # keeps the pivot where it is
    return R, (t.x, t.y, t.z)

# ---------- arms (0.6.2) ----------
# Every arm pose goes through one of two solvers so the joints behave like joints: the upper arm only swings (its
# twist is chosen, never accidental), the elbow is a one-way hinge bending 0..140 degrees forward, the mitt follows
# the forearm. arm_fk takes the game's own vocabulary (swing forward, abduction out to the side, elbow flex),
# arm_ik puts the wrist on a target with the elbow pointing along a pole (hands on hips).
ELBOW_MAX = 140.0
FWD_DIR = Vector((0, -1, 0))
def _arm_rest(side):
    b = rig.data.bones
    up, lo, ha = b[f'UpperArm.{side}'], b[f'LowerArm.{side}'], b[f'Hand.{side}']
    u0 = (up.tail_local - up.head_local).normalized()
    l0 = (lo.tail_local - lo.head_local).normalized()
    h0 = (ha.tail_local - ha.head_local).normalized()
    return up, lo, ha, u0, l0, h0
def _to_local(name, R):
    """Armature-space rotation (about the bone's head, from rest) -> the bone's local quaternion."""
    B = rig.data.bones[name].matrix_local.to_3x3()
    return (B.inverted() @ R.to_matrix() @ B).to_quaternion()
def _arm_chain(side, R_up, flex, wrist=0.0, loc=(0, 0, 0)):
    up, lo, ha, u0, l0, h0 = _arm_rest(side)
    flex = max(0.0, min(ELBOW_MAX, flex))
    u = R_up @ u0
    hinge = (R_up @ u0.cross(FWD_DIR)).normalized()
    straight = l0.rotation_difference(u0)                 # forearm in line with the upper arm (rest-relative)
    R_lo_w = Quaternion(hinge, math.radians(flex)) @ R_up @ straight
    lw = (R_lo_w @ l0).normalized()
    R_ha_w = Quaternion(lw.cross(hinge).normalized(), math.radians(wrist)) @ R_lo_w @ h0.rotation_difference(l0)
    return {f'UpperArm.{side}': (_to_local(up.name, R_up), loc),
            f'LowerArm.{side}': (_to_local(lo.name, R_up.inverted() @ R_lo_w), (0, 0, 0)),
            f'Hand.{side}': (_to_local(ha.name, R_lo_w.inverted() @ R_ha_w), (0, 0, 0))}
def arm_dir(side, fwd, abd):
    """Upper-arm direction from swing forward (deg, + = forward) and abduction (deg out to its own side)."""
    sx = 1 if side == 'L' else -1
    a, f = math.radians(abd), math.radians(fwd)
    return Vector((sx * math.sin(a), -math.sin(f) * math.cos(a), -math.cos(f) * math.cos(a))).normalized()
def arm_fk(side, fwd, abd, flex, wrist=0.0, twist=0.0, loc=(0, 0, 0), direction=None):
    up, lo, ha, u0, l0, h0 = _arm_rest(side)
    u = direction if direction is not None else arm_dir(side, fwd, abd)
    R_up = Quaternion(u, math.radians(twist)) @ u0.rotation_difference(u)
    return _arm_chain(side, R_up, flex, wrist, loc)
def arm_ik(side, wrist_target, pole, wrist=0.0):
    """Two-bone IK in armature space (chest at rest): wrist on wrist_target, elbow bent towards pole."""
    up, lo, ha, u0, l0, h0 = _arm_rest(side)
    S0 = up.head_local
    L1, L2 = (up.tail_local - up.head_local).length, (lo.tail_local - lo.head_local).length
    T = Vector(wrist_target) - S0
    d = min(T.length, L1 + L2 - 1e-4)
    Tn = T.normalized()
    cos_a = (L1 * L1 + d * d - L2 * L2) / (2 * L1 * d)
    a = math.acos(max(-1, min(1, cos_a)))
    pn = (Vector(pole) - Tn * Vector(pole).dot(Tn)).normalized()
    u = (Tn * math.cos(a) + pn * math.sin(a)).normalized()
    E = S0 + u * L1
    l = (Vector(wrist_target) - E).normalized()
    swing = u0.rotation_difference(u)
    h_have = (swing @ u0.cross(FWD_DIR)).normalized()
    h_want = u.cross(l).normalized()                       # the hinge that bends u into l positively
    tw = math.atan2(h_have.cross(h_want).dot(u), h_have.dot(h_want))
    R_up = Quaternion(u, tw) @ swing
    flex = math.degrees(math.acos(max(-1, min(1, u.dot(l)))))
    return _arm_chain(side, R_up, flex, wrist)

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
IDLE_ARM = {'fwd': 10.0, 'abd': 49.0, 'flex': 62.0}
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
        'Head': ((0.8 * br_late, 1.4 * shift_late, 0), (0, 0, 0)),   # rocks on its base: small, or the rim lifts
        'FlapFront': ((-1.2 * br_late, 0, -1.5 * shift_late), (0, 0, 0)),
        'FlapBack': ((1.8 * br_late, 0, -2 * shift_late), (0, 0, 0)),
        'Thigh.L': ((0, -1.6 * shift, 0), (0, 0, 0)), 'Thigh.R': ((-3 * max(0.0, shift), -1.6 * shift, 0), (0, 0, 0)),
        'Shin.R': ((5 * max(0.0, shift), 0, 0), (0, 0, 0)),                        # the unloaded knee softens
        'Foot.R': ((-2 * max(0.0, shift), 0, 0), (0, 0, 0)),
    }
    # arms like the game's idles (Eugenie: out ~60 deg, elbows ~100 deg; the robe-wearers swing 4-10 deg): held away
    # from the robe with soft elbows, rising a little with the breath; the forearms follow ~5 frames late
    for s_, sg in (('L', 1), ('R', -1)):
        lean = shift * sg                                  # the arm on the loaded side settles a touch closer
        p.update(arm_fk(s_, fwd=IDLE_ARM['fwd'] + 3 * br_late, abd=IDLE_ARM['abd'] + 2.5 * br - 1.5 * lean,
                        flex=IDLE_ARM['flex'] + 6 * S(TAU * (t - 0.12)), wrist=8 + 4 * S(TAU * (t - 0.16)), loc=(0, 0, 0.005 * br)))
    return p

# ---------- gameplay Run: 16 frames (0.533 s), feet down at 12.5 % and 62.5 % like Eugenie's Move (footstep events).
# A real run, exaggerated like the game's (Eugenie's pelvis bobs 24 cm, knees come up to the hip, chest twists +-19):
# per step contact -> down (lowest, knee absorbs) -> passing -> up (push-off, flight) -> next contact. The pelvis bobs
# twice per cycle, shifts over the planted foot, turns towards the forward leg and drops on the swing side; the chest
# counter-twists; arms swing against the legs with bent elbows, a frame behind the shoulders, the mitts a frame behind
# that. The heavy glass lags the bob by 2-3 frames, settles into the collar on landing and sways late with the hips.
CONTACT = (0.125, 0.625)  # left foot, right foot
RUN_ARM = {'fwd': 12.0, 'arc': 64.0, 'abd': 47.0, 'flex': 55.0, 'fold': 30.0}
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
        # upright like Eugenie's Move (her torso pitch stays within a few degrees of her idle): a slight lean that grows a
        # little at push-off, chest up, glass upright over the pelvis. The spine straightens out the pelvis roll a frame late and the upper body
        # then sways over the planted foot 2 frames after the hips
        'Spine': ((3 + 2 * push, 5 * C(TAU * (uL - 0.08 - F)) + 3 * C(TAU * (uL - 0.08 - 2 * F)), 5 * C(TAU * (uL - F))), (0, 0, 0)),
        'Chest': ((-2 + 1 * push, 1.5 * C(TAU * (uL - 0.08 - 3 * F)), 8 * C(TAU * (uL - 2 * F))), (0, 0, 0)),   # counter-twist
        'Neck': ((-1.5 - 1.5 * push, -2 * C(TAU * (uL - 3 * F)), -6 * C(TAU * (uL - 3 * F))), (0, 0, 0)),     # head keeps facing ahead
        'Head': ((0.8 * S(TAU * (s_ - 0.35)), 1.6 * C(TAU * (uL - 0.08 - 3 * F)), 0),
                 (0, 0, 0)),   # its late bob is keyed by ground_lock from the real pelvis motion
        'FlapFront': ((-10 - 10 * C(TAU * (s_ - 0.5 - 2 * F)), 0, 5 * C(TAU * (uL - 2 * F))), (0, 0, 0)),
        'FlapBack': ((26 + 12 * C(TAU * (s_ - 0.55 - 2 * F)), 0, -6 * C(TAU * (uL - 2 * F))), (0, 0, 0)),
    }
    for s2, sg, ph in (('L', 1, CONTACT[0]), ('R', -1, CONTACT[1])):
        u = (t - ph) % 1.0
        p[f'Thigh.{s2}'] = ((curve(THIGH, u), 0, 0), (0, 0, 0))
        p[f'Shin.{s2}'] = ((curve(SHIN, u), 0, 0), (0, 0, 0))
        p[f'Foot.{s2}'] = ((curve(FOOT, u), 0, 0), (0, 0, 0))
        # arms against the legs (forward with the opposite leg), the upper arm 1 frame behind the shoulders, the
        # forearm 2 more (it folds on the forward swing and opens on the way back), the mitt 1 more. Ranges from the
        # game's runs (upper-arm arc: Knelly 34, the coat wizard 38-49, Eugenie 95 deg; elbows 55-75 deg), held out
        # wide enough to swing clear of the robe
        ua = u - F
        # +1 = arm furthest forward, at the moment the OPPOSITE knee is driven furthest forward (u = 0.35 for this
        # side's leg, its opposite at ~0.85), one frame late: in phase with the opposite leg like Eugenie's Move
        swing = C(TAU * (ua - 0.35))
        fold = 0.5 + 0.5 * C(TAU * (ua - 0.35 - 2 * F))   # elbow folds most just after the forward peak
        p.update(arm_fk(s2, fwd=RUN_ARM['fwd'] + RUN_ARM['arc'] / 2 * swing,
                        abd=RUN_ARM['abd'] + 8 * max(0.0, swing) + 4 * max(0.0, -swing),
                        flex=RUN_ARM['flex'] + RUN_ARM['fold'] * fold, wrist=10 + 12 * C(TAU * (ua - 3 * F))))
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
    p['_free_head'] = True   # the twirl lifts and spins the glass about its own centre
    # Euler XYZ = Rz(spin) Ry Rx(wobble): the tilt is in the glass's own frame and turns with it, like a spinning coin
    p['Head'] = ((wobble, 0, spin), (0, 0, lift - 0.015 * land))
    return p

FLIP_FRAMES = 24
def flip(t):
    f = t * (FLIP_FRAMES - 1)
    p = flip_pose(idle(0), f)
    crouch, lift, spin, wobble, land, hop = turn_glass(f)
    for s_, sg in (('L', 1), ('R', -1)):
        p.update(arm_fk(s_, fwd=IDLE_ARM['fwd'] + 8 * crouch, abd=IDLE_ARM['abd'] + 22 * hop,
                        flex=IDLE_ARM['flex'] - 25 * hop + 15 * crouch + 10 * land))   # arms flick out on the hop
        p[f'Thigh.{s_}'] = ((-14 * hop - 8 * crouch - 5 * land, 0, 0), (0, 0, 0))
        p[f'Shin.{s_}'] = ((26 * hop + 16 * crouch + 10 * land, 0, 0), (0, 0, 0))
        p[f'Foot.{s_}'] = ((-10 * hop - 8 * crouch - 5 * land, 0, 0), (0, 0, 0))
    return p

# ---------- select screen ----------
# Ticking clock (two hands): both arms together go round the whole dial, clockwise as seen from the front, one hour
# per tick (14 frames, 0.47 s; 2-frame snap, overshoot, settle; the body bobs and the glass jiggles on every tick).
# The LEFT arm (viewer's right) ticks 12 -> 6 down its own side while the right mitt rests on the hip; the right arm has
# come down to hang at 6 and takes over (both at 6 for a beat), ticking 6 -> 12 up its own side while the left mitt
# goes back to the hip. The left arm swings up its side to meet 12 (both up, the hands overlapping at 12), then the
# right arm sweeps down its side to the hip and the left ticks on. Relays move smoothly; only the ticks snap.
TICK = 14
MENU_FRAMES = 12 * TICK
ARM_REST_ANGLE = 0.0               # clock angles of the arms at rest (measured below)
ARM_REST = {}
def shoulder_out(a, side='L'):
    """The shoulder pops out (and up) as the arm rises, so the hand at 12 o'clock clears the glass."""
    k = max(0.0, C(math.radians(a)))
    return ((1 if side == 'L' else -1) * (0.01 + 0.03 * k), 0, 0.01 + 0.02 * k)   # small: the coat ball doesn't follow it

def tick_to(hour, u):
    """Clock angle (degrees) u frames after the tick that brings the hand to `hour`: snap, overshoot, settle."""
    if u == 0: return 30 * (hour - 1) + 30 * 0.55
    if u == 1: return 30 * hour + 6
    return 30 * hour + 6 * math.exp(-(u - 1) * 0.9) * C((u - 1) * 1.9)

def disp(a):
    """Dial angle -> arm angle on screen: 12 is pulled 10 degrees out to each side (clear of the glass) and 6 is
    30 degrees out (a straight arm hanging lower would go into the robe)."""
    return 10 + a * 140 / 180 if a <= 180 else 210 + (a - 180) * 140 / 180

def dispL(a): return 10 + a * 140 / 180          # left arm: always its own side (an overshoot past 6 stays there)
def dispR(a): return 210 + (a - 180) * 140 / 180   # right arm
SIX_R = 210.0   # 6 o'clock for the right arm: out on its own side
def ramp(f, f0, f1): return smooth((f - f0) / (f1 - f0))

def arm_states(f):
    """(left, right): each (hip weight 0..1, arm angle on screen in degrees)."""
    T = TICK
    # left: ticks 12 -> 6, to the hip, back out at 6, winds up its side to 12
    if f < T: L = (0.0, dispL(0))
    elif f < 6 * T + 4: L = (0.0, dispL(tick_to(min(6, f // T), f - min(6, f // T) * T)))
    elif f < 10 * T: L = (ramp(f, 6 * T + 4, 6 * T + 16), dispL(180))
    elif f < 10 * T + 7: L = (1 - ramp(f, 10 * T, 10 * T + 7), dispL(180))
    else: L = (0.0, dispL(180) + (dispL(0) - dispL(180)) * ramp(f, 10 * T + 7, 11 * T + 8))
    # right: arrives at 12, sweeps down its side to the hip, comes out to hang at 6, ticks 6 -> 12
    if f < 6: R = (0.0, dispR(tick_to(12, f)))
    elif f < 20: R = (0.0, dispR(360) + (SIX_R - dispR(360)) * ramp(f, 6, 20))
    elif f < 4 * T: R = (ramp(f, 20, 27), SIX_R)
    elif f < 7 * T: R = (1 - ramp(f, 4 * T, 4 * T + 7), SIX_R)
    else:
        k = f // T
        R = (0.0, dispR(tick_to(k, f - k * T)))
    return L, R

# mitt on the OUTSIDE of the hip, knuckles down; elbow out and a little back (hands-on-hips, like Eugenie's idle)
HIP_WRIST = (0.40, 0.02, 0.84)     # left side; mirrored for the right
HIP_POLE = (1.0, 0.45, 0.15)
def hip_pose(side):
    sx = 1 if side == 'L' else -1
    w = Vector((sx * HIP_WRIST[0], HIP_WRIST[1], HIP_WRIST[2]))
    pole = Vector((sx * HIP_POLE[0], HIP_POLE[1], HIP_POLE[2]))
    return arm_ik(side, w, pole, wrist=-35)

def arm_pose(side, w_hip, a):
    """The arm as a straight clock hand at screen angle a, slerped towards the mitt-on-hip pose by w_hip."""
    up, lo, ha = f'UpperArm.{side}', f'LowerArm.{side}', f'Hand.{side}'
    ar = math.radians(a)
    clock = arm_fk(side, 0, 0, 0, direction=Vector((math.sin(ar), 0, math.cos(ar))), loc=shoulder_out(a, side))
    hip = hip_pose(side)
    out = {}
    for n in (up, lo, ha):
        (qc, lc), (qh, lh) = clock[n], hip[n]
        out[n] = (qc.slerp(qh, w_hip), tuple(x * (1 - w_hip) for x in lc))
    return out

def menu_idle(t):
    f = round(t * MENU_FRAMES) % MENU_FRAMES
    (wl, al), (wr, ar) = arm_states(f)
    u = f % TICK
    imp = math.exp(-u * 0.55)
    lean = -3 * max(0.0, C(math.radians(al))) * (1 - wl) + 3 * max(0.0, C(math.radians(ar))) * (1 - wr)
    p = {
        'Pelvis': ((0, 0, 0), (0, 0, -0.012 * imp)),
        'Spine': ((0, -1 + lean, 0), (0, 0, 0)),                      # leans away from a raised arm
        'Chest': ((0, -1.5 * imp, 0), (0, 0, 0)),
        'Neck': ((0, 0, 0), (0, 0, 0)),
        'Head': ((0, -1.5 * imp * C(u * 1.6), 0), (0, 0, 0)),         # the glass jiggles on each tick
        'Thigh.L': ((0, 3, 0), (0, 0, 0)), 'Thigh.R': ((0, -3, 0), (0, 0, 0)),
        'FlapFront': ((-2 * imp, 0, 0), (0, 0, 0)), 'FlapBack': ((2 * imp, 0, 0), (0, 0, 0)),
    }
    p.update(arm_pose('L', wl, al))
    p.update(arm_pose('R', wr, ar))
    return p

SELECT_FRAMES = 24
def select(t):
    """Picked in character select (0.5.5): from the clock pose, a small crouch and hop while the glass twirls (the same
    twirl as the gameplay Flip); the clock arm ticks one hour forward on take-off and back to 12 after the landing."""
    f = t * (SELECT_FRAMES - 1)
    base = dict(menu_idle(0))
    base.update(arm_pose('R', 1.0, disp(180)))     # in the select reaction the right mitt stays on the hip
    p = flip_pose(base, f)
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
    p.update(arm_pose('L', 0.0, disp(30 * hour)))
    return p

# each arm's clock angle at rest (shoulder -> elbow, frontal plane, 0 = up, clockwise from the front = toward +X)
for _s in ('L', 'R'):
    _b = rig.data.bones[f'UpperArm.{_s}']
    ARM_REST[_s] = math.degrees(math.atan2(_b.tail_local.x - _b.head_local.x, _b.tail_local.z - _b.head_local.z)) % 360
ARM_REST_ANGLE = ARM_REST['L']
print('ARM rest clock angles', {k: round(v, 1) for k, v in ARM_REST.items()})
# rotations (armature-axis Euler degrees, as qlocal takes them) that bring the forearm and the mitt in line with the
# upper arm, so the whole arm is one straight hand
from mathutils import Euler
def _align(child, ref):
    bones = rig.data.bones
    d_ref = (bones[ref].tail_local - bones[ref].head_local).normalized()
    d_ch = (bones[child].tail_local - bones[child].head_local).normalized()
    return d_ch.rotation_difference(d_ref)
HAND_ROLL = float(__import__('os').environ.get('HAND_ROLL', '0'))    # mitt roll about the arm; 0 = narrowest tip (90 shows the palm: reads as waving)
STRAIGHT = {}
for _s in ('L', 'R'):
    _q_low = _align(f'LowerArm.{_s}', f'UpperArm.{_s}')
    _d_up = (rig.data.bones[f'UpperArm.{_s}'].tail_local - rig.data.bones[f'UpperArm.{_s}'].head_local).normalized()
    _q_hand = Quaternion(_d_up, math.radians(HAND_ROLL if _s == 'L' else -HAND_ROLL)) @ _align(f'Hand.{_s}', f'UpperArm.{_s}')
    # the hand is a child of the forearm: do not count the forearm's correction twice
    STRAIGHT[_s] = (tuple(math.degrees(x) for x in _q_low.to_matrix().to_euler('XYZ')),
                    tuple(math.degrees(x) for x in (_q_low.inverted() @ _q_hand).to_matrix().to_euler('XYZ')))
STRAIGHT_LOWER_L, STRAIGHT_HAND_L = STRAIGHT['L']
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
        off = 0.0   # 0.6.4: the glass stays seated on the body (its lag shows as the late rock of the run instead)
        offs.append(round(off, 3))
        hb.location = hbase[f % n] + vlocal('Head', (0, 0, off)); hb.keyframe_insert('location', frame=f)
    nb = rig.pose.bones['Neck']
    nbase = []
    for f in range(n):
        bpy.context.scene.frame_set(f); nbase.append(nb.location.copy())
    for f in range(n + 1):
        off = 0.0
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
    bones = rig.data.bones
    rest = math.degrees(math.atan2(-(bones['Head'].head_local.y - bones['Pelvis'].head_local.y), bones['Head'].head_local.z - bones['Pelvis'].head_local.z))
    print('LEAN rest stance (glass sits behind the pelvis)', round(rest, 1), 'deg; values below are relative to it')
    for f in (0, 2, 6, 10):
        sc.frame_set(f); pb = rig.pose.bones
        pel = rig.matrix_world @ pb['Pelvis'].head; hd = rig.matrix_world @ pb['Head'].head; hdt = rig.matrix_world @ pb['Head'].tail
        lean = math.degrees(math.atan2(-(hd.y - pel.y), hd.z - pel.z))          # + = top ahead of the pelvis (facing -Y)
        tilt = math.degrees(math.atan2(-(hdt.y - hd.y), hdt.z - hd.z))
        print('LEAN frame', f, 'body lean fwd %.1f deg' % (lean - rest), 'glass tilt fwd %.1f deg' % tilt)
lean_report()
rig.animation_data.action = bpy.data.actions['Idle']
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('SAVED', OUT)
