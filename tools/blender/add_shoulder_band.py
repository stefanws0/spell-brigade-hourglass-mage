# 0.7.11: the middle ground between 0.6.3 (coat panels down to the waist ride with the arm: "bat wing") and 0.7.9
# (arms and coat cut apart: "the arms are detached and he has holes in the armpits"). Stefan: the coat may stretch
# with the arm, but only high up at the shoulder / armpit.
#   blender -b HourglassMage_rigged_v6_077.blend -P add_shoulder_band.py -- <out.blend>
# Keeps the 0.6.3 topology exactly (no rip, no lids) and only changes weights:
#  1. weights become a function of position: vertices on the same spot (the model is ~1700 loose patches whose borders
#     sit on top of each other) get the same, averaged weights, so no seam can open and no hole appears;
#  2. arm weight survives only on the arm itself (within R_IN of the upper/lower arm bones) and in a band around the
#     shoulder joint (within J_IN of it), each with a smooth falloff to zero (by R_OUT / J_OUT). Everything else (the
#     long side panels down to the belt included) gets no arm weight at all; what it loses goes to its body bones
#     (Chest if it had none). Mitts keep theirs.
import bpy, bmesh, sys
import numpy as np
from mathutils.geometry import intersect_point_line

OUT = sys.argv[sys.argv.index('--') + 1]
R_IN, R_OUT = 0.11, 0.16      # metres from the upper/lower arm bones: full arm weight inside, none beyond
J_IN, J_OUT = 0.07, 0.11      # metres from the shoulder joint: the armpit / shoulder-cap band on the coat
SEAM_IN, SEAM_OUT = 0.12, 0.30   # where a sleeve meets the coat: full arm weight near the joint, none deep under the arm
RELAX, SLEEVE_FIXED, RELAX_ITERS = 0.32, 0.26, 120   # armpit membrane: relaxed region, sleeve kept beyond, iterations
SLEEVE_REACH = 0.20           # a sleeve patch lies wholly within this of the arm bones (0.7.9)

body = bpy.data.objects['HourglassMage']
rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
M = body.matrix_world
gn = [g.name for g in body.vertex_groups]; gi = {n: i for i, n in enumerate(gn)}
ARM = {s: {gi[f'UpperArm.{s}'], gi[f'LowerArm.{s}'], gi[f'Hand.{s}']} for s in ('L', 'R')}
HAND = {s: gi[f'Hand.{s}'] for s in ('L', 'R')}
ALLARM = ARM['L'] | ARM['R']
SEG = {s: [(rig.matrix_world @ rig.data.bones[n].head_local, rig.matrix_world @ rig.data.bones[n].tail_local)
           for n in (f'UpperArm.{s}', f'LowerArm.{s}')] for s in ('L', 'R')}
JOINT = {s: SEG[s][0][0] for s in ('L', 'R')}


def smooth_out(x, a, b):          # 1 below a, 0 above b, smoothstep between
    if x <= a: return 1.0
    if x >= b: return 0.0
    t = (x - a) / (b - a); return 1.0 - t * t * (3 - 2 * t)


def arm_dist(p, s):
    best = 1e9
    for a, b in SEG[s]:
        _, t = intersect_point_line(p, a, b); t = max(0.0, min(1.0, t))
        best = min(best, (p - (a + (b - a) * t)).length)
    return best


bm = bmesh.new(); bm.from_mesh(body.data)
dl = bm.verts.layers.deform.verify(); bm.verts.ensure_lookup_table()

# 1. patches: sleeve (mostly arm weight and lying along the arm, as in 0.7.9) or coat
seen = set(); cls = {}
for v0 in bm.verts:
    if v0.index in seen: continue
    st = [v0]; seen.add(v0.index); part = []
    while st:
        a = st.pop(); part.append(a)
        for e in a.link_edges:
            b = e.other_vert(a)
            if b.index not in seen: seen.add(b.index); st.append(b)
    c = 'B'
    for s in ('L', 'R'):
        mean = sum(sum(w for g, w in v[dl].items() if g in ARM[s]) for v in part) / len(part)
        if mean > 0.5 and max(arm_dist(M @ v.co, s) for v in part) < SLEEVE_REACH: c = s
    for v in part: cls[v.index] = c


def set_weights(v, wd):
    for g in list(v[dl].keys()): del v[dl][g]
    for g, w in wd.items():
        if w > 1e-5: v[dl][g] = w


def limit_arm(wd, s, m):
    """Scales side s's arm weight by m; what it loses goes to the body bones already there (Chest if none)."""
    aw = sum(w for g, w in wd.items() if g in ARM[s])
    if aw < 1e-6 or m >= 1.0: return wd, 0.0
    lost = aw * (1.0 - m)
    out = {g: (w * m if g in ARM[s] else w) for g, w in wd.items()}
    body_w = {g: w for g, w in out.items() if g not in ALLARM and w > 1e-6}
    tot = sum(body_w.values())
    if tot < 1e-6: out[gi['Chest']] = out.get(gi['Chest'], 0.0) + lost
    else:
        for g, w in body_w.items(): out[g] = w + lost * w / tot
    return out, lost


# 2. one weight set per spot, so no seam opens: coat-only spots keep arm weight only in the shoulder band; spots where
#    a sleeve meets the coat take the sleeve's weights, fading out the deeper under the arm they are (the armpit
#    stretches, nothing below it); sleeve-only spots keep theirs
spots = {}
for v in bm.verts:
    spots.setdefault(tuple(np.round(np.array(M @ v.co) / 1e-4).astype(np.int64)), []).append(v)
n_seam = n_cut = 0; cut_w = 0.0
for vs in spots.values():
    if not any(g in ALLARM for v in vs for g in v[dl].keys()): continue
    kinds = {cls[v.index] for v in vs}
    p = M @ vs[0].co
    src = [v for v in vs if cls[v.index] != 'B'] or vs
    wd = {}
    for v in src:
        for g, w in v[dl].items(): wd[g] = wd.get(g, 0.0) + w / len(src)
    for s in ('L', 'R'):
        if wd.get(HAND[s], 0.0) >= 0.5: continue
        dj = (p - JOINT[s]).length
        if kinds == {s}: continue
        if s in kinds:
            m = smooth_out(dj, SEAM_IN, SEAM_OUT); n_seam += 1
        else:
            m = smooth_out(dj, J_IN, J_OUT)
        wd, lost = limit_arm(wd, s, m)
        if lost > 0: n_cut += 1; cut_w += lost
    for v in vs: set_weights(v, wd)
# 3. spread the change: the sleeve-to-coat transition was one row of faces deep, so raising the arm pulled single
#    slivers. Relax the arm weight over the armpit (a membrane, like a real armpit): Jacobi smoothing on the spot graph
#    within RELAX of the joint; sleeve spots further out along the arm, hand spots and coat spots beyond RELAX stay fixed.
key = lambda v: tuple(np.round(np.array(M @ v.co) / 1e-4).astype(np.int64))
nbr = {}
for e in bm.edges:
    a_, b_ = key(e.verts[0]), key(e.verts[1])
    if a_ != b_: nbr.setdefault(a_, set()).add(b_); nbr.setdefault(b_, set()).add(a_)
relaxed = 0
for s_ in ('L', 'R'):
    A = {}; free = set()
    for k, vs in spots.items():
        d = vs[0][dl]
        A[k] = sum(w for g, w in d.items() if g in ARM[s_])
        if d.get(HAND[s_], 0.0) >= 0.5: continue
        dj = ((M @ vs[0].co) - JOINT[s_]).length
        kinds = {cls[v.index] for v in vs}
        if dj < RELAX and not (kinds == {s_} and dj >= SLEEVE_FIXED):
            free.add(k)
    for _ in range(RELAX_ITERS):
        newA = {}
        for k in free:
            ns = nbr.get(k)
            if ns: newA[k] = 0.5 * A[k] + 0.5 * sum(A[n] for n in ns) / len(ns)
        A.update(newA)
    for k in free:
        vs = spots[k]; d = dict(vs[0][dl].items())
        cur = sum(w for g, w in d.items() if g in ARM[s_])
        tgt = min(1.0, max(0.0, A[k]))
        if abs(tgt - cur) < 1e-4: continue
        arm_part = {g: w for g, w in d.items() if g in ARM[s_]}
        rest = {g: w for g, w in d.items() if g not in ARM[s_]}
        if cur > 1e-6: arm_new = {g: w / cur * tgt for g, w in arm_part.items()}
        else: arm_new = {gi[f'UpperArm.{s_}']: tgt}
        rt = sum(rest.values())
        if rt > 1e-6: rest_new = {g: w / rt * (1 - tgt) for g, w in rest.items()}
        else: rest_new = {gi['Chest']: 1 - tgt}
        wd = {**rest_new, **arm_new}
        for v in vs: set_weights(v, wd)
        relaxed += 1
print('BAND relaxed', relaxed, 'armpit spots')
bm.to_mesh(body.data); bm.free(); body.data.update()
print(f'BAND sleeve/coat seam spots {n_seam}; spots that lost arm weight {n_cut} (total {cut_w:.1f}); sleeve patches L', sum(1 for c in cls.values() if c == 'L'), 'R', sum(1 for c in cls.values() if c == 'R'), 'vertices')
bpy.ops.wm.save_as_mainfile(filepath=OUT)
