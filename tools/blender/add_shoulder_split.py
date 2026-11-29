# 0.7.9: separate arms and coat with CLOSED surfaces (the lesson of 0.7.2, whose rip left 410 open edges).
#   blender -b HourglassMage_rigged_v6_077.blend -P add_shoulder_split.py -- <out.blend>
# Stefan's 0.7.8 screenshots: with an arm raised (the 12 o'clock pose) the coat's side panel stretched from the waist to
# the cuff like a bat wing, because coat vertices carried part of the arm's weight. Here:
#  1. every loose patch goes whole to one shell: arm L, arm R or body. A patch is an arm patch when most of its weight
#     is on that arm (mean > 0.5), so long coat panels with a little arm weight near the armpit stay with the body;
#  2. weights are made pure: body vertices lose every arm weight (renormalised onto their body bones, Chest if
#     nothing is left), arm vertices lose every body weight (UpperArm if nothing is left). Nothing bridges torso and
#     arm any more;
#  3. where an arm shell and the body shell used to meet, both sides are now open. Each opening is closed with a fan
#     from its centre: the sleeve gets an end cap on the arm bones (it sinks into the coat), the coat's armhole gets a
#     lid on the Chest in the coat's colour, so the torso is a closed shell. Fans follow the winding of the faces they
#     close, so they face outwards and survive backface culling.
import bpy, bmesh, sys
import numpy as np
from mathutils import Vector

OUT = sys.argv[sys.argv.index('--') + 1]
body = bpy.data.objects['HourglassMage']
rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
Minv = body.matrix_world.inverted()
me = body.data
gn = [g.name for g in body.vertex_groups]; gi = {n: i for i, n in enumerate(gn)}
ARM = {s: {gi[f'UpperArm.{s}'], gi[f'LowerArm.{s}'], gi[f'Hand.{s}']} for s in ('L', 'R')}
ALLARM = ARM['L'] | ARM['R']

bm = bmesh.new(); bm.from_mesh(me)
bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
dl = bm.verts.layers.deform.verify()
uvl = bm.loops.layers.uv.active


def armw(v, s):
    return sum(w for g, w in v[dl].items() if g in ARM[s])


# ---- 1. patches -> shells ----
from mathutils.geometry import intersect_point_line
M = body.matrix_world
SEGS = {s: [(rig.matrix_world @ rig.data.bones[n].head_local, rig.matrix_world @ rig.data.bones[n].tail_local)
            for n in (f'UpperArm.{s}', f'LowerArm.{s}', f'Hand.{s}')] for s in ('L', 'R')}
def chain_dist(p, s):
    best = 1e9
    for a, b in SEGS[s]:
        _, t = intersect_point_line(p, a, b); t = max(0.0, min(1.0, t))
        best = min(best, (p - (a + (b - a) * t)).length)
    return best
wings = 0
seen = set(); cls = {}
counts = {'B': 0, 'L': 0, 'R': 0}
for v0 in bm.verts:
    if v0.index in seen: continue
    st = [v0]; seen.add(v0.index); part = []
    while st:
        a = st.pop(); part.append(a)
        for e in a.link_edges:
            b = e.other_vert(a)
            if b.index not in seen: seen.add(b.index); st.append(b)
    mL = sum(armw(v, 'L') for v in part) / len(part)
    mR = sum(armw(v, 'R') for v in part) / len(part)
    c = 'L' if mL > 0.5 and mL >= mR else 'R' if mR > 0.5 else 'B'
    # ...and it must lie along the arm: every vertex within 20 cm of the arm's bones (sleeves and mitts are; the long
    # coat panels and shoulder trims that carry arm weight reach 21-39 cm and would swing out like wings)
    if c != 'B' and max(chain_dist(M @ v.co, c) for v in part) >= 0.20:
        c = 'B'; wings += 1
    counts[c] += 1
    for v in part: cls[v.index] = c
print('SPLIT patches: body', counts['B'], 'arm L', counts['L'], 'arm R', counts['R'], '| arm-weighted patches kept on the body (too far from the arm):', wings)

# ---- 2. pure weights ----
changed = 0
for v in bm.verts:
    d = v[dl]; c = cls[v.index]
    keep = (lambda g: g not in ALLARM) if c == 'B' else (lambda g: g in ARM[c])
    items = [(g, w) for g, w in d.items() if w > 1e-6]
    kept = [(g, w) for g, w in items if keep(g)]
    if len(kept) == len(items): continue
    changed += 1
    for g, _ in items: del d[g]
    tot = sum(w for _, w in kept)
    if tot < 1e-6:
        kept = [(gi['Chest'] if c == 'B' else gi[f'UpperArm.{c}'], 1.0)]; tot = 1.0
    for g, w in kept: d[g] = w / tot
print('SPLIT reweighted vertices:', changed)

# ---- 3. close each shell where it met another ----
KEY = lambda co: tuple(np.round(np.array(co) / 1e-4).astype(np.int64))
# welded edge -> list of (shell, face, a, b) with a->b in the face's winding
uses = {}
for f in bm.faces:
    c = cls[f.verts[0].index]
    ls = f.loops
    for i in range(len(ls)):
        a, b = ls[i].vert, ls[(i + 1) % len(ls)].vert
        ka, kb = KEY(a.co), KEY(b.co)
        if ka == kb: continue
        uses.setdefault(frozenset((ka, kb)), []).append((c, f, a, b))
img = next(n.image for n in body.data.materials[0].node_tree.nodes if n.type == 'TEX_IMAGE' and n.image)
W_, H_ = img.size
px = np.array(img.pixels[:], dtype=np.float32).reshape(H_, W_, 4)
def texel(uv):
    return px[min(H_ - 1, max(0, int(uv[1] * H_))), min(W_ - 1, max(0, int(uv[0] * W_)))][:3]

new_faces = 0; caps_report = []
for shell in ('B', 'L', 'R'):
    # seam edges of this shell: used exactly once inside the shell, and also used by another shell
    seam = []
    for k, us in uses.items():
        mine = [u for u in us if u[0] == shell]
        if len(mine) == 1 and len(us) > 1 and any(u[0] != shell for u in us):
            seam.append(mine[0])
    if not seam: continue
    # connected components (by welded position)
    adj = {}
    for i, (_, _, a, b) in enumerate(seam):
        for kk in (KEY(a.co), KEY(b.co)): adj.setdefault(kk, []).append(i)
    done = set()
    for i0 in range(len(seam)):
        if i0 in done: continue
        comp = []; st = [i0]; done.add(i0)
        while st:
            i = st.pop(); comp.append(i)
            _, _, a, b = seam[i]
            for kk in (KEY(a.co), KEY(b.co)):
                for j in adj[kk]:
                    if j not in done: done.add(j); st.append(j)
        es = [seam[i] for i in comp]
        pts = {}
        for _, f, a, b in es:
            pts[KEY(a.co)] = a; pts[KEY(b.co)] = b
        ctr = sum((v.co for v in pts.values()), Vector()) / len(pts)
        # The rim is a ragged 3D ring (over the shoulder and down under the arm); a fan to its middle bulged out of the
        # surface. Fan to a point deep inside the shell instead: on the Chest bone for the body, on the UpperArm bone
        # (a little towards the elbow) for a sleeve. The lid is then a funnel that stays inside its shell.
        bn = 'Chest' if shell == 'B' else f'UpperArm.{shell}'
        bb = rig.data.bones[bn]
        h0 = Minv @ (rig.matrix_world @ bb.head_local); h1 = Minv @ (rig.matrix_world @ bb.tail_local)
        ax = h1 - h0; t = max(0.0, min(1.0, (ctr - h0).dot(ax) / ax.length_squared))
        inner = h0 + ax * min(1.0, t + (0.0 if shell == 'B' else 0.25))
        ctr = inner if shell != 'B' else ctr.lerp(inner, 0.85)
        # the lid's colour: the most common texel colour (coarse bins) among the faces being closed
        uvs = []
        for _, f, a, b in es:
            for l in f.loops:
                if l.vert in (a, b): uvs.append(tuple(l[uvl].uv))
        bins = {}
        for uv in uvs:
            k = tuple((texel(uv) * 6).astype(int)); bins.setdefault(k, []).append(uv)
        uv0 = max(bins.values(), key=len)[0]
        if shell == 'B':      # the coat's purple, never the gold trim
            def purple(uv):
                r, g, b_ = texel(uv); return (b_ - g) + (r - g) - abs(r - b_) - 0.6 * max(0, r + g + b_ - 1.2)
            uv0 = max(uvs, key=purple)
        cv = bm.verts.new(ctr)
        # centre weights: the mean of the rim's (already pure) weights
        acc = {}
        for v in pts.values():
            for g, w in v[dl].items(): acc[g] = acc.get(g, 0.0) + w / len(pts)
        tot = sum(acc.values()) or 1.0
        for g, w in acc.items(): cv[dl][g] = w / tot
        cls[cv.index] = shell
        for _, f, a, b in es:
            try:
                nf = bm.faces.new((cv, b, a))                 # reverse of the face's own a->b: outward, manifold
            except ValueError:
                continue
            nf.smooth = False; nf.material_index = f.material_index
            for l in nf.loops: l[uvl].uv = uv0
            new_faces += 1
        caps_report.append((shell, len(es), tuple(round(c, 3) for c in ctr), tuple(round(float(c), 2) for c in texel(uv0))))
for r in caps_report:
    print('CAP shell', r[0], 'rim edges', r[1], 'centre', r[2], 'colour', r[3])
print('SPLIT caps:', len(caps_report), 'lids,', new_faces, 'faces')
bm.to_mesh(me); bm.free(); me.update()
bpy.ops.wm.save_as_mainfile(filepath=OUT)
