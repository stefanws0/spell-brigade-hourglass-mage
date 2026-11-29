# Per-frame body-mechanics check for the v6 clips (0.6.1).
#   CLIPS=MenuIdle,Run blender -b HourglassMage_rigged_v6.blend -P arm_check.py -- <out.json>
# For every frame of every clip:
#   penetration  deepest arm/mitt vertex inside the robe (convex hull of the torso, robe and collar, per 2 cm height
#                slice), in metres; the 16 cm round each shoulder joint, where the sleeve is sewn on, is not counted
#   elbow        signed elbow flex per arm in degrees: 0 = straight, + = bending the natural way, - = hyperextended
#   twist        upper-arm twist about its own axis against the rest pose (degrees), and whether the elbow is behind
#                the back plane of the torso
#   stretch      min / max edge length against rest over the sleeves, shoulders, collar and robe, with the worst edges
import bpy, sys, os, json, math
import numpy as np
from mathutils import Vector

OUT = sys.argv[sys.argv.index('--') + 1]
sc = bpy.context.scene
rig = bpy.data.objects['HourglassRig']
body = bpy.data.objects['HourglassMage']
gi = {g.index: g.name for g in body.vertex_groups}
V = body.data.vertices
DOM = [gi[max(v.groups, key=lambda g: g.weight).group] if len(v.groups) else '' for v in V]
ARM = {s: np.array([i for i, d in enumerate(DOM) if d in (f'UpperArm.{s}', f'LowerArm.{s}', f'Hand.{s}')]) for s in ('L', 'R')}
TORSO = np.array([i for i, d in enumerate(DOM) if d in ('Pelvis', 'Spine', 'Chest', 'FlapFront', 'FlapBack', 'Neck')])
CLOTH = {'UpperArm.L', 'LowerArm.L', 'UpperArm.R', 'LowerArm.R', 'Chest', 'Spine', 'Pelvis', 'FlapFront', 'FlapBack', 'Neck'}
EDGES = np.array([tuple(e.vertices) for e in body.data.edges if DOM[e.vertices[0]] in CLOTH and DOM[e.vertices[1]] in CLOTH])
REST = np.array([v.co[:] for v in V])
REST_LEN = np.linalg.norm(REST[EDGES[:, 0]] - REST[EDGES[:, 1]], axis=1)
OK = REST_LEN > 0.004  # skip degenerate slivers of the remesh
EDGES, REST_LEN = EDGES[OK], REST_LEN[OK]
FWD = Vector((0, -1, 0))
_ARMG = {'UpperArm.L', 'LowerArm.L', 'UpperArm.R', 'LowerArm.R'}
_ea, _eb = np.array([DOM[a] in _ARMG for a in EDGES[:, 0]]), np.array([DOM[b] in _ARMG for b in EDGES[:, 1]])
REGIONS = {'sleeves': _ea & _eb, 'shoulders': _ea ^ _eb, 'robe': ~_ea & ~_eb}


def hull2d(pts):
    pts = sorted(set(map(tuple, np.round(pts, 4))))
    if len(pts) < 3: return pts
    def cross(o, a, b): return (a[0] - o[0]) * (b[1] - o[1]) - (a[1] - o[1]) * (b[0] - o[0])
    lo, up = [], []
    for p in pts:
        while len(lo) >= 2 and cross(lo[-2], lo[-1], p) <= 0: lo.pop()
        lo.append(p)
    for p in reversed(pts):
        while len(up) >= 2 and cross(up[-2], up[-1], p) <= 0: up.pop()
        up.append(p)
    return lo[:-1] + up[:-1]


def inside_depth(poly, p):
    """Distance from p to the polygon boundary if p is inside (convex, counter-clockwise), else 0."""
    if len(poly) < 3: return 0.0
    best = 1e9
    for i in range(len(poly)):
        a, b = np.array(poly[i]), np.array(poly[(i + 1) % len(poly)])
        e = b - a; n = np.array([e[1], -e[0]]) / (np.linalg.norm(e) + 1e-9)   # outward normal for CCW
        d = -float(np.dot(p - a, n))
        if d < 0: return 0.0
        best = min(best, d)
    return best


def evaluated():
    dg = bpy.context.evaluated_depsgraph_get()
    ev = body.evaluated_get(dg); me = ev.to_mesh()
    co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('co', co)
    ev.to_mesh_clear()
    co = co.reshape(-1, 3)
    M = np.array(body.matrix_world)
    return co @ M[:3, :3].T + M[:3, 3]


def arm_state(s):
    pb = rig.pose.bones
    up, lo = pb[f'UpperArm.{s}'], pb[f'LowerArm.{s}']
    W = rig.matrix_world
    u = (W.to_3x3() @ (up.tail - up.head)).normalized()
    l = (W.to_3x3() @ (lo.tail - lo.head)).normalized()
    bu = rig.data.bones[f'UpperArm.{s}']
    u0 = (bu.tail_local - bu.head_local).normalized()
    h0 = u0.cross(FWD).normalized()                     # elbow hinge at rest: flexing brings the forearm forward
    R = (W.to_3x3() @ up.matrix.to_3x3()) @ bu.matrix_local.to_3x3().inverted()   # upper arm rotation from rest
    h = (R @ h0).normalized()
    flex = math.degrees(math.atan2(u.cross(l).dot(h), u.dot(l)))
    # twist: compare the posed side axis with the rest one carried over by the shortest swing
    x0 = bu.matrix_local.to_3x3().col[0]
    swing = u0.rotation_difference(u)
    xs = (swing @ x0).normalized(); xp = (R @ x0).normalized()
    twist = math.degrees(math.atan2(xs.cross(xp).dot(u), xs.dot(xp)))
    elbow = W @ lo.head
    return flex, twist, elbow


CLIPS = os.environ.get('CLIPS', 'MenuIdle,Select,Idle,Run,Flip').split(',')
report = {}
for name in CLIPS:
    act = bpy.data.actions[name]
    rig.animation_data.action = act
    if hasattr(rig.animation_data, 'action_slot') and act.slots: rig.animation_data.action_slot = act.slots[0]
    n = int(act.get('frames', 16))
    frames = []
    for f in range(n):
        sc.frame_set(f)
        co = evaluated()
        # robe hull slices
        tz = co[TORSO]
        pen = {'L': 0.0, 'R': 0.0}; pen_at = {}
        shoulder = {s: np.array(rig.matrix_world @ rig.pose.bones[f'UpperArm.{s}'].head) for s in ('L', 'R')}
        slices = {}
        for s in ('L', 'R'):
            for i in ARM[s]:
                p = co[i]
                if np.linalg.norm(p - shoulder[s]) < 0.16: continue
                k = int(math.floor(p[2] / 0.02))
                if k not in slices:
                    sl = tz[np.abs(tz[:, 2] - (k + 0.5) * 0.02) < 0.015][:, :2]
                    slices[k] = hull2d(sl) if len(sl) >= 3 else []
                d = inside_depth(slices[k], p[:2])
                if d > pen[s]: pen[s] = d; pen_at[s] = DOM[i]
        st = {}
        torso_back = float(np.percentile(co[TORSO][:, 1], 95))
        for s in ('L', 'R'):
            flex, twist, elbow = arm_state(s)
            st[s] = {'flex': round(flex, 1), 'twist': round(twist, 1), 'elbow_behind_back': bool(elbow.y > torso_back)}
        ln = np.linalg.norm(co[EDGES[:, 0]] - co[EDGES[:, 1]], axis=1) / REST_LEN
        reg = {}
        for rname, mask in REGIONS.items():
            if mask.any(): reg[rname] = [round(float(ln[mask].min()), 3), round(float(ln[mask].max()), 3)]
        worst = np.argsort(np.abs(np.log(ln)))[-3:][::-1]
        frames.append({'f': f, 'pen': {k: round(v, 4) for k, v in pen.items()}, 'pen_part': pen_at, 'arms': st, 'regions': reg,
                       'stretch_min': round(float(ln.min()), 3), 'stretch_max': round(float(ln.max()), 3),
                       'worst': [(DOM[EDGES[w, 0]], DOM[EDGES[w, 1]], round(float(ln[w]), 2),
                                  [round(x, 3) for x in REST[EDGES[w, 0]]]) for w in worst]})
    flexes = [a['flex'] for fr in frames for a in fr['arms'].values()]
    twists = [abs(a['twist']) for fr in frames for a in fr['arms'].values()]
    summ = {'frames': n,
            'max_penetration': max(max(fr['pen'].values()) for fr in frames),
            'elbow_min': min(flexes), 'elbow_max': max(flexes), 'twist_max': max(twists),
            'elbow_behind_back_frames': sum(1 for fr in frames if any(a['elbow_behind_back'] for a in fr['arms'].values())),
            'stretch_min': min(fr['stretch_min'] for fr in frames), 'stretch_max': max(fr['stretch_max'] for fr in frames),
            'frames_out_of_0.7_1.3': sum(1 for fr in frames if fr['stretch_min'] < 0.7 or fr['stretch_max'] > 1.3)}
    for rname in REGIONS:
        vals = [fr['regions'][rname] for fr in frames if rname in fr['regions']]
        if vals: summ['stretch_' + rname] = [min(v[0] for v in vals), max(v[1] for v in vals)]
    report[name] = {'summary': summ, 'frames': frames}
    print('ARMCHECK', name, json.dumps(summ))
json.dump(report, open(OUT, 'w'), indent=1)
