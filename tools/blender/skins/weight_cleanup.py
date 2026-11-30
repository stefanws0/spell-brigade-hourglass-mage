# Any Horatio skin, after rigging (skin_rig.py or skin_pocket_watch/pw_3_rig.py): two weight fixes found on the select
# screen, where the arms move most.
#   blender -b <rigged.blend> -P weight_cleanup.py -- <out.blend> <object_name> [tube=0.13] [glove_from=0.5] [rules]
# rules (comma list, optional): green = green-textured vertices (a vest) are never arm; side=<x> = below the wrist and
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
if 'green' in RULES:
    img = next(nd.image for nd in me.materials[0].node_tree.nodes if nd.type == 'TEX_IMAGE'); w_, h_ = img.size
    px = np.array(img.pixels[:]).reshape(h_, w_, 4); uv = np.zeros((nv, 2)); ul = me.uv_layers.active.data
    for l in me.loops: uv[l.vertex_index] = ul[l.index].uv
    COL = px[np.clip((uv[:, 1] * h_).astype(int), 0, h_ - 1), np.clip((uv[:, 0] * w_).astype(int), 0, w_ - 1), :3]
    GREEN = (COL[:, 1] > COL[:, 0] * 1.15) & (COL[:, 1] > COL[:, 2] * 1.4) & (COL.max(1) < 0.5)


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
    # 1. gloves
    g = W[:, ha] >= GLOVE
    moved['glove'] += int((g & (W[:, ha] < 0.999)).sum())
    W[g] = 0; W[g, ha] = 1
    fa = ~g & ((W[:, la] + W[:, ha]) > 0.5) & (arm < 0.999)
    for j in range(len(names)):
        if j not in (ua, la, ha): W[fa, j] = 0
    moved['forearm'] += int(fa.sum())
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
print('CLEANUP', moved, 'tube', TUBE)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
