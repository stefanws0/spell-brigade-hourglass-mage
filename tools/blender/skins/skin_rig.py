# Any Horatio skin, step 3: fit a baked low-poly (object PW_low from skin_pocket_watch/pw_1+pw_2) to Horatio's own
# 20-bone v6 rig and weight it. The same method as skin_pocket_watch/pw_3_rig.py, with the landmarks read from a
# per-skin json instead of being found by colour:
#   blender -b HourglassMage_rigged_v6_0711.blend -P skin_rig.py -- <baked.blend> <out.blend> <skin.json>
# json (Blender coordinates, character faces -Y, +X is its left; the left side is given, the right is its mirror):
#   shoulder, wrist, tip: the left arm's shoulder joint, wrist (start of the glove) and finger tip
#   cuff_t: distance from the shoulder along the arm where the wide part (cuff / glove gauntlet) starts
#   head_bottom: z where the rigid head starts; head_pivot: [x, y, z] of the Head bone (the Flip twirl spins about it)
#   leg_top: [z0, z1] where the leg tubes fade into the pelvis; flap: share of the lower coat on the flap bones
#   arm_only_x (optional): |x| past the body's side from where every vertex near the arm is wholly arm
#   coat_z: [z0, z1] the lower coat that may follow the flaps; inward: distance towards the body past which a vertex
#   beside the sleeve is coat, not arm
# The skeleton is Horatio's scaled by shoulder height / 1.04 (location keys with it), Neck/Head moved to the head,
# the arms to the new shoulders; the mesh's arms are turned onto Horatio's arm direction first.
import bpy, sys, os, math, json, numpy as np
from mathutils import Vector, Quaternion

argv = sys.argv[sys.argv.index('--') + 1:]
SRC, OUT, CFG = argv[0], argv[1], json.load(open(argv[2]))
NAME = CFG.get('object_name', 'SkinBody')
X0 = -0.022                     # Horatio's rig centre line
H_SHOULDER = 1.04

for n in ('HourglassMage', 'Icosphere'):
    if n in bpy.data.objects: bpy.data.objects.remove(bpy.data.objects[n])
with bpy.data.libraries.load(SRC) as (src, dst):
    dst.objects = ['PW_low']
ob = dst.objects[0]; bpy.context.scene.collection.objects.link(ob); ob.name = NAME
rig = bpy.data.objects['HourglassRig']
me = ob.data
P = np.array([v.co[:] for v in me.vertices])
img = next(nd.image for nd in me.materials[0].node_tree.nodes if nd.type == 'TEX_IMAGE')
_w, _h = img.size; _px = np.array(img.pixels[:]).reshape(_h, _w, 4)
_uv = np.zeros((len(P), 2)); _uvl = me.uv_layers.active.data
for l in me.loops: _uv[l.vertex_index] = _uvl[l.index].uv
COL = _px[np.clip((_uv[:, 1] * _h).astype(int), 0, _h - 1), np.clip((_uv[:, 0] * _w).astype(int), 0, _w - 1), :3]
_r, _g, _b = COL.T
BRIGHT = ((_r > 0.45) & (_g > 0.3) & (_b < 0.25) & (_r > _b * 2.5)) | (COL.min(1) > 0.55) | ((_r > 0.45) & (_g < 0.3))  # gold, cream, red


def smooth(v, a, b_):
    t = np.clip((v - a) / (b_ - a), 0, 1)
    return t * t * (3 - 2 * t)


SL = np.array(CFG['shoulder'], float); WL = np.array(CFG['wrist'], float); TL = np.array(CFG['tip'], float)
MIR = np.array([-1, 1, 1.0])
L = {'L': dict(S=SL, W=WL, tip=TL), 'R': dict(S=SL * MIR, W=WL * MIR, tip=TL * MIR)}
HB = float(CFG['head_bottom']); HP = Vector(CFG['head_pivot'])
BODY = float(CFG.get('body_scale', SL[2] / H_SHOULDER))
CUFF_T = float(CFG['cuff_t']); INWARD = float(CFG.get('inward', 0.10)); INWARD_HAND = float(CFG.get('inward_hand', 0.16)); TUBE = float(CFG.get('tube_radius', 0.15))
ARM_ONLY_X = CFG.get('arm_only_x')       # |x| past which whatever is near the arm is all arm (wide sleeve hems)
LEG0, LEG1 = CFG.get('leg_top', [0.30, 0.42]); FLAP = float(CFG.get('flap', 0.6)); CZ0, CZ1 = CFG.get('coat_z', [0.30, 0.50])
print('CFG body scale', round(BODY, 3), 'head bottom', HB, 'pivot', tuple(HP))


def arm_member(P, S, Wr, tip, sg, band=True):
    """A tube round shoulder->wrist, wide from the cuff on (gauntlets and open fingers reach far from the axis), a narrow
    band at the shoulder; before the wrist, whatever lies more than INWARD towards the body is coat beside the sleeve."""
    a = (Wr - S) / np.linalg.norm(Wr - S)
    d = P - S; t = d @ a; perp = np.linalg.norm(d - np.outer(t, a), axis=1)
    tw = np.linalg.norm(Wr - S); reach = np.linalg.norm(tip - S) + 0.10
    x, z = P[:, 0], P[:, 2]
    keep = (t < reach) * (x * sg > 0.12) * (z < HB - 0.02)
    rad = TUBE + 0.12 * smooth(t, CUFF_T - 0.04, CUFF_T + 0.02)
    tube = (1 - smooth(perp, rad, rad + 0.05)) * keep
    if band: tube = tube * smooth(t, -0.01, 0.06)
    nin = np.array([-sg, 0.0, -0.3]); nin = nin - (nin @ a) * a; nin /= np.linalg.norm(nin)
    inward = (d - np.outer(t, a)) @ nin
    # past the wrist the glove's fingers may curl a little inwards, so the limit is wider there (pouches, bells and
    # belts hanging beside the glove are still body)
    lim = INWARD + (INWARD_HAND - INWARD) * smooth(t, tw - 0.02, tw + 0.03)
    m = tube * (1 - smooth(inward - lim, 0.0, 0.03) * smooth(t, CUFF_T - 0.06, CUFF_T - 0.02))
    if ARM_ONLY_X is not None:
        # out past the body's side everything near the arm is sleeve: a wide hem's edge would otherwise fall in the
        # tube's soft rim and stay partly on the body, a spike when the arm rises
        out_ = smooth(x * sg, ARM_ONLY_X - 0.02, ARM_ONLY_X + 0.04) * (t < reach) * (t > 0) * (perp < rad + 0.15) * (z < HB - 0.02)
        m = np.maximum(m, out_)
    return m, t, a


# ---------------- skeleton ----------------
bpy.context.view_layer.objects.active = rig
old = {bn.name: (bn.head_local.copy(), bn.tail_local.copy()) for bn in rig.data.bones}


def scl(p): return Vector(((p.x - X0) * BODY, p.y * BODY, p.z * BODY))


new = {n: (scl(h), scl(t)) for n, (h, t) in old.items()}
chest_top = new['Chest'][1]
new['Neck'] = (Vector((0, chest_top.y, chest_top.z)), Vector((0, chest_top.y, max(HB, chest_top.z + 0.05))))
new['Head'] = (HP.copy(), HP + Vector((0, 0, 0.3)))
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
bpy.ops.object.mode_set(mode='EDIT')
for eb in rig.data.edit_bones:
    roll = eb.roll
    eb.head, eb.tail = new[eb.name]
    eb.roll = roll
bpy.ops.object.mode_set(mode='OBJECT')
for act in bpy.data.actions:
    for layer in act.layers:
        for strip in layer.strips:
            for cb in strip.channelbags:
                for fc in cb.fcurves:
                    if fc.data_path.endswith('location'):
                        for kp in fc.keyframe_points:
                            kp.co[1] *= BODY; kp.handle_left[1] *= BODY; kp.handle_right[1] *= BODY

# ---------------- repose the arms ----------------
for side, sg in (('L', 1), ('R', -1)):
    S, Wm, tip = L[side]['S'], L[side]['W'], L[side]['tip']
    m, t, a = arm_member(P, S, Wm, tip, sg, band=False)
    q = Vector(a).rotation_difference(ARM_DIR[side])
    d = P - S
    w = smooth(t, 0.0, 0.12) * m
    for i in np.where(w > 0)[0]:
        P[i] = np.array(Quaternion().slerp(q, float(w[i])).to_matrix()) @ d[i] + S
    L[side]['tip'] = np.array(q.to_matrix()) @ (tip - S) + S
    print('REPOSE', side, 'angle', round(math.degrees(q.angle), 1), 'vertices', int((w > 0).sum()))
me.vertices.foreach_set('co', P.ravel()); me.update()

# ---------------- weights ----------------
B = {bn.name: (np.array(bn.head_local), np.array(bn.tail_local)) for bn in rig.data.bones}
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
headw = smooth(z, HB - 0.03, HB + 0.01)
if 'head_bright_only_below' in CFG:
    # a hood or collar reaching up round the head's base stays on the body; only the head's own bright parts (gold
    # dish, wax) below that height are head
    core = np.hypot(x - HP.x, y - HP.y) < float(CFG.get('head_core_radius', 0.0))
    headw = headw * np.where(BRIGHT | core | (z >= float(CFG['head_bright_only_below'])), 1.0, 0.0)
for n in ('Pelvis', 'Spine', 'Chest'): Wt[n] *= (1 - neck_band)
Wt['Neck'] = neck_band * (1 - headw)
Wt['Head'] = neck_band * headw
legw = np.zeros(len(P))
for side, sg in (('L', 1), ('R', -1)):
    tube = np.minimum(np.minimum(seg_dist(f'Thigh.{side}'), seg_dist(f'Shin.{side}')), seg_dist(f'Foot.{side}') + 0.03)
    m = (1 - smooth(tube, 0.13, 0.17)) * (1 - smooth(z, LEG0, LEG1)) * (x * sg > 0.02)
    boot = (z < 0.25) & (x * sg > 0.02) & (x * sg < 0.40) & (y < 0.12)
    m = np.maximum(m, boot.astype(float))
    foot = 1 - smooth(z, 0.05, 0.10)
    knee = B[f'Shin.{side}'][0][2]
    thigh = smooth(z, knee - 0.03, knee + 0.05) * (1 - foot)
    shin = 1 - foot - thigh
    Wt[f'Foot.{side}'] += m * foot; Wt[f'Shin.{side}'] += m * shin; Wt[f'Thigh.{side}'] += m * thigh
    legw += m
for n in ('Pelvis', 'Spine', 'Chest', 'Neck', 'Head'): Wt[n] *= (1 - legw)
coat = (1 - legw) * (1 - smooth(z, CZ0, CZ1))
for n, m in (('FlapBack', smooth(y, 0.05, 0.15)), ('FlapFront', 1 - smooth(y, -0.15, -0.05))):
    take = np.minimum(FLAP * coat * m, Wt['Pelvis'])
    Wt[n] += take; Wt['Pelvis'] -= take
ARMS = {f'{p}.{s}' for p in ('UpperArm', 'LowerArm', 'Hand') for s in 'LR'}
for side, sg in (('L', 1), ('R', -1)):
    S = B[f'UpperArm.{side}'][0]; E = B[f'LowerArm.{side}'][0]; Wr = B[f'Hand.{side}'][0]
    member, t, a = arm_member(P, S, Wr, L[side]['tip'], sg)
    te, tw = (E - S) @ a, (Wr - S) @ a
    print('ARM', side, 'members', int((member > 0.5).sum()))
    if os.environ.get('ARM_DEBUG') and side == 'L':
        nin = np.array([-1.0, 0.0, -0.3]); nin = nin - (nin @ a) * a; nin /= np.linalg.norm(nin)
        inw = (P - S - np.outer(t, a)) @ nin
        q = (member > 0.2) & (z < float(os.environ['ARM_DEBUG']))
        for i in np.where(q)[0][:40]: print('  dbg', P[i].round(2), 't', round(t[i], 2), 'in', round(inw[i], 2), 'm', round(member[i], 2), COL[i].round(2))
    lower = smooth(t, te - 0.03, te + 0.03); hand = smooth(t, tw - 0.02, tw + 0.02)
    for n in Wt:
        if n not in ARMS: Wt[n] *= (1 - member)
    Wt[f'UpperArm.{side}'] += member * (1 - lower)
    Wt[f'LowerArm.{side}'] += member * (lower - hand)
    Wt[f'Hand.{side}'] += member * hand
M = np.clip(np.stack([Wt[n] for n in names], 1), 0, None)
o = np.argsort(-M, 1); M2 = np.zeros_like(M); rows = np.arange(len(P))
for j in range(4): M2[rows, o[:, j]] = M[rows, o[:, j]]
M2 /= np.maximum(M2.sum(1, keepdims=True), 1e-9)
print('UNWEIGHTED', int((M.sum(1) < 1e-6).sum()))
ob.vertex_groups.clear()
for k, n in enumerate(names):
    vg = ob.vertex_groups.new(name=n)
    for i in np.where(M2[:, k] > 1e-4)[0]: vg.add([int(i)], float(M2[i, k]), 'REPLACE')
print('DOMINANT', {n: int((M2.argmax(1) == k).sum()) for k, n in enumerate(names)})
ob.parent = rig
ob.modifiers.new('Armature', 'ARMATURE').object = rig
for mat in me.materials:
    for nd in mat.node_tree.nodes:
        if nd.type == 'TEX_IMAGE' and nd.image: nd.image.pack()
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('RIG saved', OUT, 'BODY', round(BODY, 3))
