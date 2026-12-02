# Pocket Watch, after weight_cleanup.py (0.8.16): the watch chain follows the head through the Flip.
#   blender -b <s3c_clean.blend> -P chain_follow.py -- <out.blend> [watch_radius=0.42] [rip_from_z=1.05]
# The chain hangs from the crown down the watch's side (fused into the side by Meshy from about z 1.2 up), then free
# past the collar onto the right shoulder, where it lies across the chest. The Flip turns the head 180 deg against the
# chest; with the chain's watch part rigid on the Head and its shoulder end on the Chest, the 25 cm between them
# stretched into a gold shard across the collar (stretch_check: 26.8x on Head/Neck).
# Here the strand from the crown to the shoulder (about 1.2 m) is freed from the watch's side and its weight runs
# smoothly from the Head at the crown to the Chest at the shoulder, so the Flip's turn is spread over its whole length
# (each edge at most 1.92x) and in the other clips (head within 9 deg of the chest) it hangs as before:
#   1. the strand: vertices outside the watch's disc (radius <watch_radius> round the Head pivot, x/z), right of
#      x -0.1, between the shoulder (z 0.93) and the crown, connected to a seed on the free part;
#   2. rip: the strand's border to the watch (above <rip_from_z>) gets its own copies of the vertices for the watch's
#      faces, so the strand and the watch no longer share a vertex; the hole each side is left with is closed with a
#      lid in one flat texel (the watch's navy and all Head, the strand's gold on the strand's weights), hidden where
#      they touch at rest;
#   3. weights: Head = 1 - smoothstep(s), Chest = smoothstep(s), s = geodesic position on the strand (0 crown, 1 shoulder);
#   4. the collar band (pw_3_rig.py gave every vertex at the collar's height a Head share) loses its Head share round
#      the chain's foot on the right shoulder (none within R0 of it, fading back by R1), so the coat the foot rests on
#      no longer turns with the head in the Flip; the collar seam under the ball is left as it was.
import bpy, bmesh, sys, heapq
from collections import Counter
import numpy as np

argv = sys.argv[sys.argv.index('--') + 1:]
OUT = argv[0]
RW = float(argv[1]) if len(argv) > 1 else 0.42
ZRIP = float(argv[2]) if len(argv) > 2 else 1.05
Z_SHOULDER, Z_CROWN, X_IN = 0.93, 1.80, -0.1
R0, R1 = 0.06, 0.12            # round the chain's foot: no Head share within R0, the old share past R1

ob = bpy.data.objects['PocketWatch']; rig = bpy.data.objects['HourglassRig']; me = ob.data
hp = rig.data.bones['Head'].head_local
CX, CY, CZ = hp.x, hp.y, hp.z
names = [g.name for g in ob.vertex_groups]; gi = {n: i for i, n in enumerate(names)}
HEAD, CHEST = gi['Head'], gi['Chest']


def sm(x):
    x = np.clip(x, 0, 1); return x * x * (3 - 2 * x)


bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table()
dl = bm.verts.layers.deform.verify(); uvl = bm.loops.layers.uv.active
VS = list(bm.verts); P = np.array([v.co[:] for v in VS]); n = len(P)
rr = np.hypot(P[:, 0] - CX, P[:, 2] - CZ)
allow = (rr > RW) & (P[:, 2] > Z_SHOULDER) & (P[:, 0] < X_IN) & (P[:, 2] < 1.95)
seed = int(np.argmin(np.where(allow, np.abs(P[:, 2] - 1.15) + np.abs(P[:, 0] + 0.40), 9)))
S = np.zeros(n, bool); S[seed] = True; st = [seed]
while st:
    v = VS[st.pop()]
    for e in v.link_edges:
        w = e.other_vert(v).index
        if allow[w] and not S[w]: S[w] = True; st.append(w)


def geodesic(src):
    d = np.full(n, np.inf); h = [(0.0, int(s)) for s in src]
    for _, s in h: d[s] = 0
    heapq.heapify(h)
    while h:
        dd, v = heapq.heappop(h)
        if dd > d[v]: continue
        for e in VS[v].link_edges:
            w = e.other_vert(VS[v]).index
            if S[w]:
                nd = dd + e.calc_length()
                if nd < d[w]: d[w] = nd; heapq.heappush(h, (nd, w))
    return d


d0 = geodesic(np.where(S & (P[:, 2] > Z_CROWN))[0]); d1 = geodesic(np.where(S & (P[:, 2] < Z_SHOULDER + 0.05))[0])
s = np.zeros(n); s[S] = d0[S] / np.maximum(d0[S] + d1[S], 1e-9)
unreached = int((S & ~np.isfinite(d0 + d1)).sum())
print('CHAIN strand', int(S.sum()), 'vertices, length', round(float(np.nanmax(np.where(S, d0 + d1, np.nan))), 3), 'unreached', unreached)
assert unreached == 0 and S.sum() > 150


def set_w(v, pairs):
    v[dl].clear()
    for g, w in pairs:
        if w > 1e-4: v[dl][g] = float(w)


# 3. strand weights; 4. no Head share in the coat round the chain's foot
for i in np.where(S)[0]:
    u = float(sm(s[i])); set_w(VS[i], [(HEAD, 1 - u), (CHEST, u)])
foot = P[S & (s > 0.9)]
near = np.min(np.linalg.norm(P[:, None, :] - foot[None, :, :], axis=2), axis=1)
keep = sm((near - R0) / (R1 - R0))
moved = 0
for i in np.where((keep < 1) & (P[:, 2] < 1.05) & ~S)[0]:
    v = VS[i]; w = dict(v[dl].items()); h = w.get(HEAD, 0.0)
    if h <= 0 or h >= 0.999: continue
    give = h * (1 - keep[i]); w[HEAD] = h * keep[i]; w[CHEST] = w.get(CHEST, 0.0) + give
    set_w(v, w.items()); moved += give > 0.01

# 2. rip the strand off the watch
rip = {i for i in np.where(S & (P[:, 2] > ZRIP))[0] if any(not all(S[x.index] for x in f.verts) for f in VS[i].link_faces)}
dup = {}
for i in sorted(rip):
    v = bm.verts.new(VS[i].co); set_w(v, [(HEAD, 1.0)]); dup[i] = v
redo = sorted({f for i in rip for f in VS[i].link_faces if not all(S[x.index] for x in f.verts)}, key=lambda f: f.index)   # in a fixed order: the export stays byte-identical
for f in redo:
    vs = [dup.get(lp.vert.index, lp.vert) for lp in f.loops]; uvs = [lp[uvl].uv.copy() for lp in f.loops]
    mat, smooth_ = f.material_index, f.smooth
    bm.faces.remove(f)
    nf = bm.faces.new(vs); nf.material_index = mat; nf.smooth = smooth_
    for lp, uv in zip(nf.loops, uvs): lp[uvl].uv = uv
bm.verts.ensure_lookup_table()
print('CHAIN ripped', len(rip), 'border vertices,', len(redo), 'watch faces moved onto the copies')


def loops_of(edges):
    """Border edges -> closed vertex loops, walked face by face (a vertex the border passes twice is handled)."""
    done = set(); out = []
    for e0 in edges:
        if e0 in done: continue
        done.add(e0); l0 = e0.link_loops[0]; loop = [l0.vert]; lp = l0
        while True:
            nx = lp.link_loop_next
            while not nx.edge.is_boundary: nx = nx.link_loop_radial_next.link_loop_next
            if nx is l0: break
            loop.append(nx.vert); done.add(nx.edge); lp = nx
        out.append(loop[::-1])          # reversed: the lid's winding runs against the open faces' own
    return out


def lid(edges, label, uv):
    """Close each loop of these border edges with triangles in one flat texel."""
    made = []
    print('CHAIN', label, 'border vertex degrees', Counter(Counter(v for e in edges for v in e.verts).values()), 'loops', [len(l) for l in loops_of(edges)])
    for loop in loops_of(edges):
        if len(set(loop)) < len(loop) or bm.faces.get(loop):   # passes a vertex twice, or a face has these corners: fan
            c = bm.verts.new(sum((v.co for v in loop), loop[0].co * 0) / len(loop))
            for g, w in loop[0][dl].items(): c[dl][g] = w
            for a_, b_ in zip(loop, loop[1:] + loop[:1]): made.append(bm.faces.new((a_, b_, c)))
            continue
        f = bm.faces.new(loop)
        made += bmesh.ops.triangulate(bm, faces=[f])['faces']
    for f in made:
        for lp in f.loops: lp[uvl].uv = uv
    print('CHAIN lid', label, len(made), 'triangles')
    return made


# the lids' colours: the watch's is the case's dark navy (the side the strand covered), the strand's its own gold,
# each the texel of a corner next to the rip that is most that colour
img = next(nd.image for nd in me.materials[0].node_tree.nodes if nd.type == 'TEX_IMAGE'); IW, IH = img.size
PX = np.array(img.pixels[:]).reshape(IH, IW, 4)


def texel(uv): return PX[min(int(uv[1] * IH), IH - 1), min(int(uv[0] * IW), IW - 1), :3]


def pick_uv(loops, score):
    return max((lp[uvl].uv.copy() for lp in loops), key=lambda uv: score(texel(uv)))


NAVY_UV = pick_uv([lp for v in dup.values() for lp in v.link_loops], lambda c: c[2] - c[0] - abs(c.sum() - 0.45))
GOLD_UV = pick_uv([lp for i in rip for lp in VS[i].link_loops], lambda c: c[0] + c[1] - 2 * c[2])
print('CHAIN lid colours: watch', texel(NAVY_UV).round(2), 'strand', texel(GOLD_UV).round(2))
border = [e for e in bm.edges if e.is_boundary]
copies = set(dup.values())
watch_side = [e for e in border if all(v in copies for v in e.verts)]
strand_side = [e for e in border if all(v not in copies and S[v.index] for v in e.verts)]
other = len(border) - len(watch_side) - len(strand_side)
print('CHAIN open edges', len(border), 'watch side', len(watch_side), 'strand side', len(strand_side), 'other', other)
assert other == 0
lw = lid(watch_side, 'watch', NAVY_UV); ls = lid(strand_side, 'strand', GOLD_UV)
left = [e for e in bm.edges if e.is_boundary]
if left:
    deg = Counter(v for e in left for v in e.verts)
    print('CHAIN left', len(left), 'degree', Counter(deg.values()), 'z', sorted(round(v.co.z, 2) for v in deg)[:40])
assert not left, 'open edges left after the lids'
bm.normal_update(); bm.to_mesh(me); bm.free(); me.update()
print('CHAIN collar band: Head share moved to the Chest on', int(moved), 'vertices; mesh', len(me.vertices), 'verts', len(me.polygons), 'faces')
bpy.ops.wm.save_as_mainfile(filepath=OUT)
