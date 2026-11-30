# Pocket Watch skin, step 3: fit the baked low-poly to Horatio's own 20-bone v6 rig and weight it.
#   blender -b HourglassMage_rigged_v6_0711.blend -P pw_3_rig.py -- <pw_2_baked.blend> <out.blend>
# The rig and its five clips (Idle, Run, Flip, MenuIdle, Select) come from Horatio's file with the same bone names,
# hierarchy and bone orientations, so export_hga.py writes the same clips for the new proportions:
#   * the whole skeleton is scaled by BODY (the pocket watch's body is shorter: shoulders at ~0.86 m against 1.04 m)
#     and every location key with it, so the motion is Horatio's motion scaled (the feet still meet the ground);
#   * Neck/Head move to the watch (Head pivot = centre of watch + ball, so the Flip twirl spins it in place);
#   * the arms move out to the new, wider shoulders. The mesh's arms reach forward, so they are first turned (rigidly,
#     with a soft shoulder) onto Horatio's arm direction: the clips' arm poses (MenuIdle's clock-hand arm) then read
#     the same as on Horatio.
# Weights are computed here (no bone heat): watch + ball + chain top 100 % Head; collar Neck; torso Pelvis/Spine/Chest
# by height; arms only inside a tube round each arm, blended into the Chest in a narrow band at the shoulder; boots and
# trousers Thigh/Shin/Foot; lower coat and cape tails mostly Pelvis with a share of FlapFront/FlapBack.
import bpy, sys, math, numpy as np
from mathutils import Vector, Quaternion

argv = sys.argv[sys.argv.index('--') + 1:]
SRC, OUT = argv[0], argv[1]
BODY = float(argv[2]) if len(argv) > 2 else 0.83
LIDS = False                    # cut the cuff/coat contact and close it with lids (off: tried, left open edges)
FLAP = 0.6                      # share of the lower coat that follows the flap bones
X0 = -0.022                     # Horatio's rig centre line

for n in ('HourglassMage', 'Icosphere'):
    if n in bpy.data.objects: bpy.data.objects.remove(bpy.data.objects[n])
with bpy.data.libraries.load(SRC) as (src, dst):
    dst.objects = ['PW_low']
pw = dst.objects[0]; bpy.context.scene.collection.objects.link(pw); pw.name = 'PocketWatch'
rig = bpy.data.objects['HourglassRig']
me = pw.data
img = next(n.image for n in me.materials[0].node_tree.nodes if n.type == 'TEX_IMAGE')
Wd, Hd = img.size
px = np.array(img.pixels[:]).reshape(Hd, Wd, 4)


def read_mesh():
    """Vertex positions and each vertex's colour in the baked map, with the colour classes used below."""
    P = np.array([v.co[:] for v in me.vertices])
    uv = np.zeros((len(P), 2)); uvl = me.uv_layers.active.data
    for l in me.loops: uv[l.vertex_index] = uvl[l.index].uv
    C = px[np.clip((uv[:, 1] * Hd).astype(int), 0, Hd - 1), np.clip((uv[:, 0] * Wd).astype(int), 0, Wd - 1), :3]
    r, g, b = C.T
    gold = (r > 0.45) & (g > 0.3) & (b < 0.25) & (r > b * 2.5)
    brown = (r > b * 1.3) & (r < 0.35) & (g < 0.25) & ~gold
    navy = b > r * 1.15
    return P, C, gold, brown, navy


P, COL, GOLD, BROWN, NAVY = read_mesh()


def smooth(v, a, b_):
    t = np.clip((v - a) / (b_ - a), 0, 1)
    return t * t * (3 - 2 * t)


def arm_member(P, gold, navy, brown, S, Wr, tip, sg, band=True):
    """How much each vertex belongs to one arm: a tube round shoulder->wrist, widening past the wrist (the open
    glove's fingers spread well away from the axis), with a narrow band at the shoulder. Past the gold cuff, navy away
    from the axis is the coat hanging beside the glove, never the sleeve. Returns (member, t along the arm, axis, cuff start)."""
    a = (Wr - S) / np.linalg.norm(Wr - S)
    d = P - S; t = d @ a; perp = np.linalg.norm(d - np.outer(t, a), axis=1)
    tw = np.linalg.norm(Wr - S); reach = np.linalg.norm(tip - S) + 0.10
    x, z = P[:, 0], P[:, 2]
    keep = (t < reach) * (x * sg > 0.15) * (z < 0.96)
    thin = (1 - smooth(perp, 0.15, 0.20)) * keep
    chain = gold & (P[:, 1] < -0.12) & (z > 0.78) if sg < 0 else np.zeros(len(P), bool)
    tcuff = float(np.percentile(t[gold & ~chain & (thin > 0.5) & (t > 0.12)], 5))
    # from the cuff on, the tube is wide: the bell-shaped gold cuff and the open glove reach far from the axis
    rad = 0.15 + 0.12 * smooth(t, tcuff - 0.04, tcuff + 0.02)
    tube = (1 - smooth(perp, rad, rad + 0.05)) * keep
    if band: tube = tube * smooth(t, -0.01, 0.06)
    m = tube * ~(navy & (t > tcuff + 0.03) & (perp > 0.09))     # (the sleeve's navy lining inside the cuff is close to the axis)
    # the coat's side panel touches the cuff from the body side: past the cuff's start, whatever lies more than
    # ~11 cm towards the body (inwards and down) from the arm's axis is coat, however close it is
    nin = np.array([-sg, 0.0, -0.3]); nin = nin - (nin @ a) * a; nin /= np.linalg.norm(nin)
    inward = (d - np.outer(t, a)) @ nin
    m = m * (1 - smooth(inward, 0.10, 0.13) * smooth(t, tcuff - 0.06, tcuff - 0.02) * ~brown)     # the glove's own fingers stay
    if sg < 0:      # the watch chain lies across the front of the right shoulder: it stays on the body
        m = m * ~(gold & (t < tcuff - 0.02) & (P[:, 1] < -0.12) & (z > 0.78))
    return m, t, a, tcuff


# ---------------- landmarks of the new mesh ----------------
L = {}
for side, sg in (('L', 1), ('R', -1)):
    X = P[:, 0] * sg
    sleeve = P[NAVY & (X > 0.25) & (P[:, 2] > 0.6) & (P[:, 2] < 0.95) & (P[:, 1] < 0.15)].mean(0)
    cuff = P[GOLD & (X > 0.38) & (P[:, 2] > 0.45) & (P[:, 2] < 0.9)].mean(0)
    G = P[BROWN & (X > 0.45) & (P[:, 2] > 0.35) & (P[:, 2] < 0.9)]
    glove = G.mean(0)
    tip = G[np.argmax(G[:, 0] * sg)]
    S = sleeve + 0.45 * (sleeve - cuff)            # shoulder joint: the sleeve's axis continued inwards
    Wr = cuff + 0.45 * (glove - cuff)               # wrist: just past the gold cuff
    L[side] = dict(S=S, W=Wr, tip=tip)
    print('ARM', side, 'shoulder', S.round(3), 'wrist', Wr.round(3), 'tip', tip.round(3))
# the body is symmetric: average each landmark with its mirror image (the chain biases the right side)
for k in ('S', 'W', 'tip'):
    m = 0.5 * (L['L'][k] + L['R'][k] * np.array([-1, 1, 1]))
    L['L'][k] = m.copy(); L['R'][k] = m * np.array([-1, 1, 1])
print('ARM symmetric shoulder', L['L']['S'].round(3), 'wrist', L['L']['W'].round(3))
# watch: the gold bezel in front, without the chain side
Bz = P[GOLD & (P[:, 1] < -0.15) & (P[:, 2] > 0.95) & (P[:, 2] < 1.85) & (P[:, 0] > -0.36)]
wz0, wz1 = Bz[:, 2].min(), Bz[:, 2].max()
wr = 0.5 * (wz1 - wz0); wcz = 0.5 * (wz0 + wz1); wcx = Bz[:, 0].max() - wr
hd = P[(P[:, 2] > wcz - 0.1) & (P[:, 2] < wcz + 0.1) & (np.abs(P[:, 0] - wcx) < 0.15)]
wcy = 0.5 * (hd[:, 1].min() + hd[:, 1].max())
print('WATCH centre', round(wcx, 3), round(wcy, 3), round(wcz, 3), 'radius', round(wr, 3), 'bottom', round(wz0, 3),
      'y span', hd[:, 1].min().round(3), hd[:, 1].max().round(3))

# ---------------- skeleton ----------------
bpy.context.view_layer.objects.active = rig
old = {bn.name: (bn.head_local.copy(), bn.tail_local.copy()) for bn in rig.data.bones}


def scl(p): return Vector(((p.x - X0) * BODY, p.y * BODY, p.z * BODY))


new = {n: (scl(h), scl(t)) for n, (h, t) in old.items()}
chest_top = new['Chest'][1]
new['Neck'] = (Vector((0, chest_top.y, chest_top.z)), Vector((0, chest_top.y, wz0)))
new['Head'] = (Vector((wcx, wcy, wcz)), Vector((wcx, wcy, wcz + 0.3)))
ARM_DIR = {}
for side in ('L', 'R'):
    hs, he = new[f'UpperArm.{side}']; _, hw = new[f'LowerArm.{side}']; _, ht = new[f'Hand.{side}']
    du, dl, dh = (he - hs).normalized(), (hw - he).normalized(), (ht - hw).normalized()
    lu, ll = (he - hs).length, (hw - he).length
    S, Wr = Vector(L[side]['S']), Vector(L[side]['W'])
    k = (Wr - S).length / (du * lu + dl * ll).length
    E = S + du * lu * k; W2 = E + dl * ll * k
    new[f'UpperArm.{side}'] = (S, E); new[f'LowerArm.{side}'] = (E, W2)
    new[f'Hand.{side}'] = (W2, W2 + dh * (Vector(L[side]['tip']) - Wr).length * 0.55)
    ARM_DIR[side] = (W2 - S).normalized()
    print('ARM bones', side, 'k', round(k, 3), 'S', tuple(round(c, 3) for c in S), 'E', tuple(round(c, 3) for c in E),
          'W', tuple(round(c, 3) for c in W2))
bpy.ops.object.mode_set(mode='EDIT')
for eb in rig.data.edit_bones:
    roll = eb.roll
    eb.head, eb.tail = new[eb.name]
    eb.roll = roll
bpy.ops.object.mode_set(mode='OBJECT')
for act in bpy.data.actions:            # location keys scale with the body
    for layer in act.layers:
        for strip in layer.strips:
            for cb in strip.channelbags:
                for fc in cb.fcurves:
                    if fc.data_path.endswith('location'):
                        for kp in fc.keyframe_points:
                            kp.co[1] *= BODY; kp.handle_left[1] *= BODY; kp.handle_right[1] *= BODY

# ---------------- repose the arms onto Horatio's arm direction ----------------
for side, sg in (('L', 1), ('R', -1)):
    S, Wm, tip = L[side]['S'], L[side]['W'], L[side]['tip']
    m, t, a, _ = arm_member(P, GOLD, NAVY, BROWN, S, Wm, tip, sg, band=False)
    q = Vector(a).rotation_difference(ARM_DIR[side])
    d = P - S
    w = smooth(t, 0.0, 0.12) * m
    for i in np.where(w > 0)[0]:
        P[i] = np.array(Quaternion().slerp(q, float(w[i])).to_matrix()) @ d[i] + S
    L[side]['tip'] = np.array(q.to_matrix()) @ (tip - S) + S
    print('REPOSE', side, 'angle', round(math.degrees(q.angle), 1), 'vertices', int((w > 0).sum()))
me.vertices.foreach_set('co', P.ravel()); me.update()
B = {bn.name: (np.array(bn.head_local), np.array(bn.tail_local)) for bn in rig.data.bones}

# ---------------- free the cuffs from the coat ----------------
# Meshy fused each gold cuff to the coat's side panel where they touch. With the arm raised those few triangles
# stretch into a gold-and-navy web. Below the shoulder (past the sleeve) the triangles that join arm and coat are
# removed and both openings closed with a lid, so arm and coat stay closed surfaces; the shoulder itself stays one
# connected surface (lesson of 0.7.9).
import bmesh
cls = np.zeros(len(P), int)
far = np.zeros(len(P), bool)
for side, sg in (('L', 1), ('R', -1)):
    m, t, a, tcuff = arm_member(P, GOLD, NAVY, BROWN, B[f'UpperArm.{side}'][0], B[f'Hand.{side}'][0], L[side]['tip'], sg)
    cls[m >= 0.5] = 1 if sg > 0 else 2
    far |= (t > tcuff - 0.04) & (P[:, 0] * sg > 0.15)
bm = bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table()
bridge = [f for f in bm.faces if LIDS and len({cls[v.index] for v in f.verts}) > 1 and all(far[v.index] for v in f.verts)]
print('CUFF bridges removed', len(bridge))
uvlay = bm.loops.layers.uv.active
vuv = {}
for f in bm.faces:
    if f in bridge: continue
    for lp in f.loops: vuv.setdefault(lp.vert.index, lp[uvlay].uv.copy())
bmesh.ops.delete(bm, geom=bridge, context='FACES_ONLY')
wire = [e for e in bm.edges if not e.link_faces]
bmesh.ops.delete(bm, geom=wire, context='EDGES')
loops_before = len(bm.faces)
res = bmesh.ops.holes_fill(bm, edges=[e for e in bm.edges if e.is_boundary], sides=0)
new_faces = res['faces']
mixed = [f for f in new_faces if len({cls[v.index] for v in f.verts if v.index < len(cls)}) > 1]
print('CUFF lids', len(new_faces), 'mixed lids (should be 0)', len(mixed))
tri = bmesh.ops.triangulate(bm, faces=new_faces)['faces']
for f in tri:
    for lp in f.loops: lp[uvlay].uv = vuv.get(lp.vert.index, lp[uvlay].uv)
loose = [v for v in bm.verts if not v.link_faces]
bmesh.ops.delete(bm, geom=loose, context='VERTS')
bm.normal_update(); bm.to_mesh(me); bm.free(); me.update()
P, COL, GOLD, BROWN, NAVY = read_mesh()
print('MESH after lids: tris', len(me.polygons), 'loose verts removed', len(loose))

# ---------------- weights ----------------
names = [bn.name for bn in rig.data.bones]
Wt = {n: np.zeros(len(P)) for n in names}
z, x, y = P[:, 2], P[:, 0], P[:, 1]


def seg_dist(n):
    h, t = B[n]; v = t - h; ln = np.linalg.norm(v); u = v / ln
    s = np.clip((P - h) @ u, 0, ln)
    return np.linalg.norm(P - h - np.outer(s, u), axis=1)


spi, che = B['Chest'][0][2], B['Chest'][1][2]
pel = B['Pelvis'][0][2]
Wt['Pelvis'] = 1 - smooth(z, pel - 0.02, pel + 0.10)
Wt['Chest'] = smooth(z, spi - 0.04, spi + 0.06)
Wt['Spine'] = 1 - Wt['Pelvis'] - Wt['Chest']
neck_band = smooth(z, che - 0.04, che + 0.02)
headw = smooth(z, wz0 - 0.03, wz0 + 0.01)
for n in ('Pelvis', 'Spine', 'Chest'): Wt[n] *= (1 - neck_band)
Wt['Neck'] = neck_band * (1 - headw)
Wt['Head'] = neck_band * headw
# legs: a tube round each leg, fading into the pelvis at the top
legw = np.zeros(len(P))
for side, sg in (('L', 1), ('R', -1)):
    tube = np.minimum(np.minimum(seg_dist(f'Thigh.{side}'), seg_dist(f'Shin.{side}')), seg_dist(f'Foot.{side}') + 0.03)
    m = (1 - smooth(tube, 0.13, 0.17)) * (1 - smooth(z, 0.30, 0.42)) * (x * sg > 0.02)
    # the boots belong to the leg whole (their toes reach past the tube); the coat's hem corners and cape are outside
    boot = (z < 0.25) & (x * sg > 0.02) & (x * sg < 0.38) & (y < 0.09)
    m = np.maximum(m, boot.astype(float))
    foot = 1 - smooth(z, 0.05, 0.10)
    knee = B[f'Shin.{side}'][0][2]
    thigh = smooth(z, knee - 0.03, knee + 0.05) * (1 - foot)
    shin = 1 - foot - thigh
    Wt[f'Foot.{side}'] += m * foot; Wt[f'Shin.{side}'] += m * shin; Wt[f'Thigh.{side}'] += m * thigh
    legw += m
for n in ('Pelvis', 'Spine', 'Chest', 'Neck', 'Head'): Wt[n] *= (1 - legw)
# lower coat and cape tails: a share of the pelvis weight goes to the flaps
coat = (1 - legw) * (1 - smooth(z, 0.30, 0.50))
for n, m in (('FlapBack', smooth(y, 0.05, 0.15)), ('FlapFront', 1 - smooth(y, -0.15, -0.05))):
    take = np.minimum(FLAP * coat * m, Wt['Pelvis'])
    Wt[n] += take; Wt['Pelvis'] -= take
# arms: a tube round each arm, with a narrow band at the shoulder
ARMS = {f'{p}.{s}' for p in ('UpperArm', 'LowerArm', 'Hand') for s in 'LR'}
for side, sg in (('L', 1), ('R', -1)):
    S = B[f'UpperArm.{side}'][0]; E = B[f'LowerArm.{side}'][0]; Wr = B[f'Hand.{side}'][0]
    member, t, a, tcuff = arm_member(P, GOLD, NAVY, BROWN, S, Wr, L[side]['tip'], sg)
    te, tw = (E - S) @ a, (Wr - S) @ a
    print('ARM', side, 'cuff starts at t', round(tcuff, 3), 'members', int((member > 0.5).sum()))
    lower = smooth(t, te - 0.03, te + 0.03); hand = smooth(t, tw - 0.02, tw + 0.02)
    for n in Wt:
        if n not in ARMS: Wt[n] *= (1 - member)
    Wt[f'UpperArm.{side}'] += member * (1 - lower)
    Wt[f'LowerArm.{side}'] += member * (lower - hand)
    Wt[f'Hand.{side}'] += member * hand
# normalise, at most 4 bones per vertex
M = np.clip(np.stack([Wt[n] for n in names], 1), 0, None)
o = np.argsort(-M, 1); M2 = np.zeros_like(M); rows = np.arange(len(P))
for j in range(4): M2[rows, o[:, j]] = M[rows, o[:, j]]
M2 /= np.maximum(M2.sum(1, keepdims=True), 1e-9)
print('UNWEIGHTED', int((M.sum(1) < 1e-6).sum()))
pw.vertex_groups.clear()
for k, n in enumerate(names):
    vg = pw.vertex_groups.new(name=n)
    for i in np.where(M2[:, k] > 1e-4)[0]: vg.add([int(i)], float(M2[i, k]), 'REPLACE')
print('DOMINANT', {n: int((M2.argmax(1) == k).sum()) for k, n in enumerate(names)})
pw.parent = rig
pw.modifiers.new('Armature', 'ARMATURE').object = rig
img.pack()
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('RIG saved', OUT, 'BODY', BODY)
