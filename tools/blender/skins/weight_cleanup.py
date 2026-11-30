# Any Horatio skin, after rigging (skin_rig.py or skin_pocket_watch/pw_3_rig.py): two weight fixes found on the select
# screen, where the arms move most.
#   blender -b <rigged.blend> -P weight_cleanup.py -- <out.blend> <object_name> [tube=0.13] [glove_from=0.5] [rules]
# rules (comma list, optional): green = green-textured vertices (a vest) are never arm; cuff[=<r>] = gold-textured arm
# vertices within <r> (0.16) of the wrist (a cuff ring) ride wholly on the forearm, never split with the hand,
# and gold on the upper arm (a watch chain over the shoulder) stays on the body;
# shoulder[=<r>] = smooth the weights within <r> (0.14) of each shoulder joint over the mesh (a hard chest/upper-arm
# seam there tears into a shard when the arm rises); bridge[=<x>] = delete the hidden faces beside the body (|x| > <x>, 0.3)
# that weld a cuff or glove to the coat it rests against (torso on one side, forearm/hand on the other);
# boots=<z> = each boot is rigid on its foot bone up to <z> - 5 cm, then blends into the shin by <z> (a boot split
# between the foot and the shin bends and swells when the ankle turns);
# fringe[=<w>] = below the armpit, a vertex with less than <w> (0.3) arm weight is all body (coat trim that a small arm
# share drags into a long stripe when the arm rises); side=<x> = below the wrist and
# inside |x| < <x> only the glove is arm (a chain, pouch or vest hem hanging beside the hand at rest)
# 1. Rigid gloves: a vertex that is mostly hand (Hand >= glove_from) goes wholly onto its Hand bone, and anything past
#    the elbow that is mostly arm loses its torso share. Mixed hand/forearm/body weights in a glove's cuff or fingers
#    pull single vertices out into spikes when the wrist bends.
# 2. Narrow armpit: beside the upper arm, upper-arm weight is kept only within <tube> (Blender m) of the bone's axis.
#    Further out, on the body side and below the shoulder, it goes to the vertex's own torso bone, so the habit's or
#    vest's side no longer bulges out under a raised arm.
import bpy, sys
import numpy as np

argv = sys.argv[sys.argv.index('--') + 1:]
OUT, NAME = argv[0], argv[1]
TUBE = float(argv[2]) if len(argv) > 2 else 0.13
GLOVE = float(argv[3]) if len(argv) > 3 else 0.5
RULES = dict((r.split('=') + [''])[:2] for r in argv[4].split(',')) if len(argv) > 4 and argv[4] else {}

rig = bpy.data.objects['HourglassRig']; ob = bpy.data.objects[NAME]; me = ob.data
names = [g.name for g in ob.vertex_groups]; idx = {n: i for i, n in enumerate(names)}
nv = len(me.vertices)
W = np.zeros((nv, len(names)))
for v in me.vertices:
    for g in v.groups: W[v.index, g.group] = g.weight
P = np.array([v.co[:] for v in me.vertices])
TORSO = [idx[n] for n in ('Pelvis', 'Spine', 'Chest', 'Neck') if n in idx]
moved = {'glove': 0, 'forearm': 0, 'armpit': 0, 'green': 0, 'side': 0}
if 'green' in RULES or 'cuff' in RULES:
    img = next(nd.image for nd in me.materials[0].node_tree.nodes if nd.type == 'TEX_IMAGE'); w_, h_ = img.size
    px = np.array(img.pixels[:]).reshape(h_, w_, 4); uv = np.zeros((nv, 2)); ul = me.uv_layers.active.data
    for l in me.loops: uv[l.vertex_index] = ul[l.index].uv
    COL = px[np.clip((uv[:, 1] * h_).astype(int), 0, h_ - 1), np.clip((uv[:, 0] * w_).astype(int), 0, w_ - 1), :3]
    GREEN = (COL[:, 1] > COL[:, 0] * 1.15) & (COL[:, 1] > COL[:, 2] * 1.4) & (COL.max(1) < 0.5)
    FUV = np.zeros((len(me.polygons), 2))
    for f in me.polygons: FUV[f.index] = np.mean([ul[li].uv[:] for li in f.loop_indices], axis=0)
    FC = px[np.clip((FUV[:, 1] * h_).astype(int), 0, h_ - 1), np.clip((FUV[:, 0] * w_).astype(int), 0, w_ - 1), :3]
    FGOLD = (FC[:, 0] > 0.45) & (FC[:, 1] > 0.3) & (FC[:, 2] < 0.3) & (FC[:, 0] > FC[:, 2] * 2.2)
    GOLD = (COL[:, 0] > 0.45) & (COL[:, 1] > 0.3) & (COL[:, 2] < 0.3) & (COL[:, 0] > COL[:, 2] * 2.2)


def to_torso(mask, bones_):
    give = W[:, bones_].sum(1) * mask
    W[:, bones_] *= (1 - mask)[:, None]
    tor = np.array(TORSO)[np.argmax(W[:, TORSO], axis=1)]
    tor[W[:, TORSO].sum(1) < 1e-6] = idx['Chest']
    np.add.at(W, (np.arange(nv), tor), give)
    return int((give > 0.02).sum())



def smooth(v, a, b):
    t = np.clip((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


for s, sg in (('L', 1), ('R', -1)):
    ua, la, ha = idx[f'UpperArm.{s}'], idx[f'LowerArm.{s}'], idx[f'Hand.{s}']
    arm = W[:, ua] + W[:, la] + W[:, ha]
    if 'green' in RULES: moved['green'] += to_torso(GREEN.astype(float), [ua, la, ha])
    if 'side' in RULES:
        wz = (rig.matrix_world @ rig.data.bones[f'Hand.{s}'].head_local).z
        lb = rig.data.bones[f'LowerArm.{s}']
        h0, h1 = np.array(rig.matrix_world @ lb.head_local), np.array(rig.matrix_world @ lb.tail_local)
        u = (h1 - h0) / np.linalg.norm(h1 - h0); tt = np.clip((P - h0) @ u, 0, np.linalg.norm(h1 - h0))
        near = np.linalg.norm(P - h0 - np.outer(tt, u), axis=1) < TUBE + 0.03      # the forearm's own sleeve or cuff
        m_ = (P[:, 2] < wz - 0.06) & (np.abs(P[:, 0]) < float(RULES['side'])) & (W[:, ha] < GLOVE) & ~near
        moved['side'] += to_torso(m_.astype(float), [ua, la])
    arm = W[:, ua] + W[:, la] + W[:, ha]
    if 'fringe' in RULES:
        sz = (rig.matrix_world @ rig.data.bones[f'UpperArm.{s}'].head_local).z
        m_ = (arm > 0) & (arm < float(RULES['fringe'] or 0.3)) & (P[:, 2] < sz - 0.12) & (P[:, 0] * sg > 0)
        moved['fringe'] = moved.get('fringe', 0) + to_torso(m_.astype(float), [ua, la, ha])
        arm = W[:, ua] + W[:, la] + W[:, ha]
    # 1. gloves
    g = W[:, ha] >= GLOVE
    moved['glove'] += int((g & (W[:, ha] < 0.999)).sum())
    W[g] = 0; W[g, ha] = 1
    fa = ~g & ((W[:, la] + W[:, ha]) > 0.5) & (arm < 0.999)
    for j in range(len(names)):
        if j not in (ua, la, ha): W[fa, j] = 0
    moved['forearm'] += int(fa.sum())
    if 'cuff' in RULES:
        # a rigid ring that is half on the hand and half on the forearm stretches into a long stripe when the wrist
        # bends; it belongs to the sleeve, so the forearm carries all of it
        wr = np.array(rig.matrix_world @ rig.data.bones[f'Hand.{s}'].head_local)
        c = GOLD & (P[:, 0] * sg > 0.25) & (np.linalg.norm(P - wr, axis=1) < float(RULES["cuff"] or 0.16))
        W[c] = 0; W[c, la] = 1
        moved['cuff'] = moved.get('cuff', 0) + int(c.sum())
        # the ring's inner rim lies against the coat, and the first rig put some of it on the body: a gold face that
        # touches the forearm is cuff, all of its corners go onto the forearm (twice, to take the whole rim)
        for _ in range(2):
            fa_ = (W[:, la] + W[:, ha]) > 0.5
            grow = np.zeros(nv, bool)
            for f, g in zip(me.polygons, FGOLD):
                vs = list(f.vertices)
                if g and fa_[vs].any() and (P[vs, 0] * sg > 0.25).all(): grow[vs] = True
            grow &= ~fa_
            W[grow] = 0; W[grow, la] = 1
            moved['cuff'] += int(grow.sum())
        # and the chain over the shoulder's front: a gold face there that touches the body is all body
        sz = (rig.matrix_world @ rig.data.bones[f'UpperArm.{s}'].head_local).z
        bodyv = W[:, TORSO].sum(1) > 0.5
        ch = np.zeros(nv, bool)
        for f, g in zip(me.polygons, FGOLD):
            vs = list(f.vertices)
            if g and bodyv[vs].any() and (P[vs, 1] < -0.1).all() and (P[vs, 2] > sz - 0.2).all(): ch[vs] = True
        moved['cuff'] += to_torso((ch & ~bodyv).astype(float), [ua, la, ha])
        # gold on the upper arm is the watch chain lying over the shoulder, never the sleeve: it stays on the body
        moved['cuff'] += to_torso((GOLD & (W[:, ua] > 0) & ((W[:, la] + W[:, ha]) < 0.5)).astype(float), [ua, la, ha])
    # 2. armpit: distance from the posed-rest upper arm axis
    b = rig.data.bones[f'UpperArm.{s}']
    S, E = np.array(rig.matrix_world @ b.head_local), np.array(rig.matrix_world @ b.tail_local)
    a = (E - S) / np.linalg.norm(E - S); d = P - S; t = d @ a
    off = d - np.outer(t, a); perp = np.linalg.norm(off, axis=1)
    # body side: towards the centre line and/or below the axis
    inward = off @ np.array([-sg, 0, -0.5]) / np.linalg.norm([-sg, 0, -0.5])
    side = (inward > 0) & (t > -0.05) & (t < np.linalg.norm(E - S) + 0.02)
    k = smooth(perp, TUBE, TUBE + 0.04) * side * (W[:, ua] > 0) * ((W[:, la] + W[:, ha]) < 0.5)
    give = W[:, ua] * k
    tor = np.argmax(W[:, TORSO], axis=1)
    tor_idx = np.array(TORSO)[tor]
    no_torso = W[:, TORSO].sum(1) < 1e-6
    tor_idx[no_torso] = idx['Chest']
    W[:, ua] -= give
    np.add.at(W, (np.arange(nv), tor_idx), give)
    moved['armpit'] += int((give > 0.02).sum())

if 'shoulder' in RULES:
    r_ = float(RULES['shoulder'] or 0.14)
    nb = [[] for _ in range(nv)]
    for e in me.edges:
        a_, b_ = e.vertices; nb[a_].append(b_); nb[b_].append(a_)
    for s in 'LR':
        sh = np.array(rig.matrix_world @ rig.data.bones[f'UpperArm.{s}'].head_local)
        zone = np.where(np.linalg.norm(P - sh, axis=1) < r_)[0]
        for _ in range(8):
            Wn = W.copy()
            for i in zone:
                if nb[i]: Wn[i] = 0.5 * W[i] + 0.5 * W[nb[i]].mean(0)
            W = Wn
        moved['shoulder_' + s] = len(zone)
if 'boots' in RULES:
    zt = float(RULES['boots'])
    for s, sg in (('L', 1), ('R', -1)):
        fo, sh = idx[f'Foot.{s}'], idx[f'Shin.{s}']
        leg = (P[:, 0] * sg > 0.02) & (P[:, 2] < zt) & ((W[:, fo] + W[:, sh]) > 0.5)
        k = np.clip((zt - P[:, 2]) / 0.05, 0, 1)            # 1 below zt - 5 cm (rigid on the foot), 0 at zt
        k = k * k * (3 - 2 * k)
        W[leg] = 0                                            # nothing else (a heel half on the pelvis swells in a run)
        W[leg, fo] = k[leg]
        W[leg, sh] = 1 - k[leg]
        moved['boots_' + s] = int(leg.sum())
W = np.clip(W, 0, None); W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
# keep 4 influences
o = np.argsort(-W, 1); W2 = np.zeros_like(W); r = np.arange(nv)
for j in range(4): W2[r, o[:, j]] = W[r, o[:, j]]
W2 /= np.maximum(W2.sum(1, keepdims=True), 1e-9)
for j, n in enumerate(names):
    vg = ob.vertex_groups[n]
    vg.remove(list(range(nv)))
    nz = np.where(W2[:, j] > 1e-4)[0]
    for i in nz: vg.add([int(i)], float(W2[i, j]), 'REPLACE')
if 'bridge' in RULES:
    import bmesh
    dom = np.argmax(W2, 1)
    body = np.isin(dom, TORSO)
    far = np.isin(dom, [idx[f'{b}.{s}'] for b in ('LowerArm', 'Hand') for s in 'LR'])
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    side_ = np.abs(P[:, 0]) > float(RULES['bridge'] or 0.3)     # beside the body, where the hands rest on the coat
    kill = [f for f in bm.faces if any(body[v.index] for v in f.verts) and any(far[v.index] for v in f.verts)
            and all(side_[v.index] for v in f.verts)]
    moved['bridge_faces'] = len(kill)
    bmesh.ops.delete(bm, geom=kill, context='FACES_ONLY'); bm.to_mesh(me); bm.free(); me.update()
print('CLEANUP', moved, 'tube', TUBE)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
