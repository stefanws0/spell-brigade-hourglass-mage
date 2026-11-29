# Compares, per vertex, the EXPORTED model skinned with the runtime's maths (HGM + HGA, at most 4 weights, Unity
# space, bind poses from the HGA) against Blender's own deformation of the .blend it was exported from.
#   blender -b <rig.blend> -P runtime_compare.py -- <model.hgm> <anim.hga> <Clip:f,f;Clip:f> [mesh_object_name]
# Prints per frame: max / mean distance and how many vertices are off by more than 1 cm, plus the worst vertices
# (with their vertex groups) so a mismatch can be traced to weights (>4 influences), bind poses or the clip data.
import bpy, sys, os, struct
import numpy as np
from mathutils import Vector, kdtree

argv = sys.argv[sys.argv.index('--') + 1:]
HGM, HGA, JOBS = os.path.abspath(argv[0]), os.path.abspath(argv[1]), argv[2]
NAME = argv[3] if len(argv) > 3 else 'HourglassMage'

d = open(HGM, 'rb').read(); assert d[:4] == b'HGM1'
_, nv, ni, nb = struct.unpack_from('<4i', d, 4); o = 20
names = []
for _ in range(nb):
    l = struct.unpack_from('<i', d, o)[0]; names.append(d[o + 4:o + 4 + l].decode()); o += 4 + l
V = np.frombuffer(d, dtype=np.dtype([('p', '<f4', 3), ('n', '<f4', 3), ('uv', '<f4', 2), ('b', '<i4', 4), ('w', '<f4', 4)]), count=nv, offset=o)

a = open(HGA, 'rb').read(); assert a[:4] == b'HGA1'
_, bc = struct.unpack_from('<ii', a, 4); o = 12
bones = []
for _ in range(bc):
    l = struct.unpack_from('<i', a, o)[0]; name = a[o + 4:o + 4 + l].decode(); o += 4 + l
    parent = struct.unpack_from('<i', a, o)[0]; o += 4 + 12 + 16
    bp = np.array(struct.unpack_from('<16f', a, o)).reshape(4, 4); o += 64
    bones.append((name, parent, bp))
cc = struct.unpack_from('<i', a, o)[0]; o += 4
clips = {}
for _ in range(cc):
    l = struct.unpack_from('<i', a, o)[0]; name = a[o + 4:o + 4 + l].decode(); o += 4 + l
    fps, frames = struct.unpack_from('<fi', a, o); o += 9
    clips[name] = np.frombuffer(a, '<f4', frames * bc * 7, o).reshape(frames, bc, 7); o += frames * bc * 7 * 4


def trs(p, q):
    x, y, z, w = q
    R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                  [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                  [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
    M = np.eye(4); M[:3, :3] = R; M[:3, 3] = p
    return M


hn = [b[0] for b in bones]
remap = np.array([hn.index(n) if n in hn else -1 for n in names])
B = np.where(V['b'] >= 0, remap[np.maximum(V['b'], 0)], 0); W = V['w'].astype(float)
# Unity's SkinnedMeshRenderer uses QualitySettings.skinWeights (Auto): SKIN_BONES=1/2 mimics a game set to fewer
# bones per vertex (keeps the heaviest N weights, renormalised), 4 = the file as written
_N = int(os.environ.get('SKIN_BONES', '4'))
if _N < 4:
    _o = np.argsort(-W, axis=1); W = np.take_along_axis(W, _o, 1); B = np.take_along_axis(B, _o, 1)
    W[:, _N:] = 0; W /= np.maximum(W.sum(1, keepdims=True), 1e-9)
P_u = np.stack([-V['p'][:, 0], V['p'][:, 2], -V['p'][:, 1]], 1).astype(float)


def skin(pose):
    world = []
    for k, (name, parent, bp) in enumerate(bones):
        L = trs(pose[k, :3], pose[k, 3:])
        world.append(L if parent < 0 else world[parent] @ L)
    S = np.array([world[k] @ bones[k][2] for k in range(bc)])
    h = np.c_[P_u, np.ones(len(P_u))]
    out = np.zeros_like(P_u)
    for j in range(4):
        out += W[:, j:j + 1] * np.einsum('nij,nj->ni', S[B[:, j]], h)[:, :3]
    return np.stack([-out[:, 0], -out[:, 2], out[:, 1]], 1)        # back to Blender space


sc = bpy.context.scene
rig = next(ob for ob in bpy.data.objects if ob.type == 'ARMATURE')
body = bpy.data.objects[NAME]
M = body.matrix_world
rig.data.pose_position = 'REST'; sc.frame_set(0)
rest = [M @ v.co for v in body.data.vertices]
kd = kdtree.KDTree(len(rest))
for i, c in enumerate(rest): kd.insert(c, i)
kd.balance()
# several blend vertices can sit on the same spot (the model is many loose patches); pick the twin whose weights
# match the exported ones, not just the nearest
gnames_ = {g.index: g.name for g in body.vertex_groups}
def wvec(i):
    return {gnames_[g.group]: g.weight for g in body.data.vertices[i].groups if g.weight > 1e-5}
match, miss, ambiguous = np.zeros(nv, int), 0, 0
for k in range(nv):
    cands = kd.find_range(Vector(V['p'][k].tolist()), 1e-4)
    if not cands:
        c, i, dist = kd.find(Vector(V['p'][k].tolist())); match[k] = i; miss += 1; continue
    ew = {names[V['b'][k][j]]: V['w'][k][j] for j in range(4) if V['b'][k][j] >= 0}
    def err(i):
        bw = wvec(i); top = dict(sorted(bw.items(), key=lambda t: -t[1])[:4]); s_ = sum(top.values()) or 1
        return sum(abs(ew.get(n, 0) - top.get(n, 0) / s_) for n in set(ew) | set(top))
    if len(cands) > 1: ambiguous += 1
    match[k] = min((c[1] for c in cands), key=err)
print('AMBIGUOUS exported vertices with several coincident blend twins:', ambiguous)
print('MATCH', nv, 'exported vertices ->', len(rest), 'blend vertices;', miss, 'without an exact rest-position twin')
gi = {g.index: g.name for g in body.vertex_groups}
ninf = np.array([sum(1 for g in body.data.vertices[i].groups if g.weight > 1e-5) for i in match])
print('INFLUENCES exported vertices with more than 4 weights in the blend:', int(np.sum(ninf > 4)))
rig.data.pose_position = 'POSE'
for job in JOBS.split(';'):
    clip, frs = job.split(':')
    act = bpy.data.actions[clip]; rig.animation_data.action = act
    if hasattr(rig.animation_data, 'action_slot') and act.slots: rig.animation_data.action_slot = act.slots[0]
    for f in (int(x) for x in frs.split(',')):
        sc.frame_set(f)
        dg = bpy.context.evaluated_depsgraph_get(); ev = body.evaluated_get(dg); me = ev.to_mesh()
        bl = np.array([tuple(M @ me.vertices[i].co) for i in match]); ev.to_mesh_clear()
        rt = skin(clips[clip][f % len(clips[clip])])
        dd = np.linalg.norm(rt - bl, axis=1)
        print(f'DIFF {clip}:{f} max {dd.max() * 100:.2f} cm  mean {dd.mean() * 100:.3f} cm  >1cm {int(np.sum(dd > 0.01))}  '
              f'>1cm with >4 weights {int(np.sum((dd > 0.01) & (ninf > 4)))}')
        for k in np.argsort(-dd)[:3]:
            v = body.data.vertices[match[k]]
            gs = sorted(((gi[g.group], round(g.weight, 2)) for g in v.groups if g.weight > 1e-5), key=lambda t: -t[1])
            print(f'   v{match[k]} at {tuple(round(c, 2) for c in rest[match[k]])} off {dd[k] * 100:.1f} cm groups {gs}')
