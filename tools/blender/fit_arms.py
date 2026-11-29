# Fit the model's arms onto Eugenie's (IllusionMage's) arm bones, so they bend where her elbows/wrists are.
#   blender -b HourglassMage_rigged.blend -P fit_arms.py -- <IllusionMage_rig.json> <out.blend> [mitt_scale]
# Why: the model's sleeves are ~1.8x as long as Eugenie's upper/lower arm and its mitts hang ~20 cm past her wrist.
# The game drives her skeleton, so long arms swing wide and the mitts orbit far from the joint ("arms too long").
# Per arm: measure the model's own shoulder→elbow→wrist line from the skin weights, then move every arm-weighted vertex
# with a weighted blend of three segment transforms that map that line onto Eugenie's bind-pose arm (compressing
# along each segment, keeping the sleeve's thickness), and carry the mitt to her wrist (optionally scaled).
import bpy, sys, json, numpy as np
argv = sys.argv[sys.argv.index('--') + 1:]
RIG, OUT = argv[0], argv[1]; MITT = float(argv[2]) if len(argv) > 2 else 0.85
rig = json.load(open(RIG))
def eug(name):
    for k, ni in enumerate(rig['skin_bones']):
        if rig['nodes'][ni]['name'] == name: return np.linalg.inv(np.array(rig['bindposes'][k]).reshape(4, 4))[:3, 3]
body = bpy.data.objects['HourglassMage']; me = body.data
gi = {g.index: g.name for g in body.vertex_groups}
# Blender <-> Unity (the mod's mapping): U = (-bx, bz, -by); B = (-ux, -uz, uy)
P = np.array([v.co[:] for v in me.vertices]); U = np.stack([-P[:, 0], P[:, 2], -P[:, 1]], 1)
W = {}
for v in me.vertices:
    for g in v.groups:
        W.setdefault(gi[g.group], np.zeros(len(me.vertices)))[v.index] = g.weight
tot = sum(W.values()); tot[tot == 0] = 1
for k in W: W[k] = W[k] / tot
def rot(a, b):
    a = a / np.linalg.norm(a); b = b / np.linalg.norm(b); v = np.cross(a, b); c = a @ b
    if np.linalg.norm(v) < 1e-8: return np.eye(3)
    K = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]]); return np.eye(3) + K + K @ K * (1 / (1 + c))
def stretch(axis, k):
    a = axis / np.linalg.norm(axis); return np.eye(3) + (k - 1) * np.outer(a, a)
NU = U.copy(); report = {}
dominant = {}
names = list(W.keys()); Wm = np.stack([W[n] for n in names], 1); dom = np.array(names)[Wm.argmax(1)]
for side in ('L', 'R'):
    up, lo, ha = f'ArmUpper.{side}', f'ArmLower.{side}', f'Hand.{side}'
    S, E, Wt = eug(up), eug(lo), eug(ha)
    mitt = dom == ha
    d = np.linalg.norm(U[mitt] - S, axis=1); cuff = U[mitt][d <= np.quantile(d, 0.12)]
    W1 = cuff.mean(0)                                   # the model's wrist: the mitt's cuff
    E1 = S + (W1 - S) * (np.linalg.norm(E - S) / (np.linalg.norm(E - S) + np.linalg.norm(Wt - E)))  # same split as hers
    if (dom == lo).sum() > 20:                          # bend toward where the forearm geometry actually is
        E1 = 0.5 * E1 + 0.5 * U[dom == lo].mean(0)
    R1 = rot(E1 - S, E - S); K1 = stretch(E1 - S, np.linalg.norm(E - S) / np.linalg.norm(E1 - S))
    R2 = rot(W1 - E1, Wt - E); K2 = stretch(W1 - E1, np.linalg.norm(Wt - E) / np.linalg.norm(W1 - E1))
    T_up = S + (U - S) @ (R1 @ K1).T
    T_lo = E + (U - E1) @ (R2 @ K2).T
    T_ha = Wt + MITT * (U - W1) @ R2.T
    wu, wl, wh = W.get(up, 0 * U[:, 0]), W.get(lo, 0 * U[:, 0]), W.get(ha, 0 * U[:, 0])
    wsum = wu + wl + wh
    blend = wu[:, None] * T_up + wl[:, None] * T_lo + wh[:, None] * T_ha + (1 - wsum)[:, None] * U
    NU = np.where((wsum > 0)[:, None], blend - U + NU, NU)
    report[side] = dict(upper_ratio=float(np.linalg.norm(E - S) / np.linalg.norm(E1 - S)),
                        lower_ratio=float(np.linalg.norm(Wt - E) / np.linalg.norm(W1 - E1)),
                        mitt_to_wrist_before=float(np.linalg.norm(U[mitt].mean(0) - Wt)),
                        mitt_to_wrist_after=float(np.linalg.norm(NU[mitt].mean(0) - Wt)))
NB = np.stack([-NU[:, 0], -NU[:, 2], NU[:, 1]], 1)
for v, p in zip(me.vertices, NB): v.co = p
me.update()
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('FIT', json.dumps(report))
