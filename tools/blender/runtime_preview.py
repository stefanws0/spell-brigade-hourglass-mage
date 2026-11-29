# Renders the EXPORTED model the way the game draws it: reads an .hgm and an .hga, skins the mesh in numpy with the
# runtime's maths (Unity space, at most 4 weights per vertex as written in the file, world = parent chain of local
# TRS, skin = world @ bindpose), and renders it with backface culling ON (the game culls back faces; Blender's
# default review renders don't, which is how open seams and tucked faces hid in 0.7.1/0.7.2).
#   blender -b -P runtime_preview.py -- <model.hgm> <anim.hga> <texture.png> <out_dir> <Clip:f,f;Clip:f> [views]
# views: front, back, threequarter, threequarter_back, low (low 3/4 from just under the glass's base ring)
# Also prints the mesh's topology: vertices, triangles, open boundary edges and non-manifold edges.
import bpy, sys, os, math, struct
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index('--') + 1:]
HGM, HGA, TEX, OUT, JOBS = [os.path.abspath(x) for x in argv[:4]] + [argv[4]]
VIEWS = argv[5].split(',') if len(argv) > 5 else ['front', 'back', 'threequarter', 'low']
os.makedirs(OUT, exist_ok=True)

# ---------- read HGM (Blender space) ----------
d = open(HGM, 'rb').read()
assert d[:4] == b'HGM1'
_, nv, ni, nb = struct.unpack_from('<4i', d, 4); o = 20
names = []
for _ in range(nb):
    l = struct.unpack_from('<i', d, o)[0]; names.append(d[o + 4:o + 4 + l].decode()); o += 4 + l
V = np.frombuffer(d, dtype=np.dtype([('p', '<f4', 3), ('n', '<f4', 3), ('uv', '<f4', 2), ('b', '<i4', 4), ('w', '<f4', 4)]), count=nv, offset=o)
IDX = np.frombuffer(d, '<i4', ni, o + nv * 64).reshape(-1, 3)

# ---------- read HGA (Unity space) ----------
a = open(HGA, 'rb').read(); assert a[:4] == b'HGA1'
_, bc = struct.unpack_from('<ii', a, 4); o = 12
bones = []
for _ in range(bc):
    l = struct.unpack_from('<i', a, o)[0]; name = a[o + 4:o + 4 + l].decode(); o += 4 + l
    parent = struct.unpack_from('<i', a, o)[0]; o += 4
    rp = struct.unpack_from('<3f', a, o); o += 12
    rr = struct.unpack_from('<4f', a, o); o += 16
    bp = np.array(struct.unpack_from('<16f', a, o)).reshape(4, 4); o += 64
    bones.append((name, parent, rp, rr, bp))
cc = struct.unpack_from('<i', a, o)[0]; o += 4
clips = {}
for _ in range(cc):
    l = struct.unpack_from('<i', a, o)[0]; name = a[o + 4:o + 4 + l].decode(); o += 4 + l
    fps, frames = struct.unpack_from('<fi', a, o); o += 8
    loop = a[o]; o += 1
    data = np.frombuffer(a, '<f4', frames * bc * 7, o).reshape(frames, bc, 7); o += frames * bc * 7 * 4
    clips[name] = data


def trs(p, q):
    x, y, z, w = q
    R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                  [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                  [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
    M = np.eye(4); M[:3, :3] = R; M[:3, 3] = p
    return M


# mesh in Unity space, as Core/HgmMesh does: U = (-bx, bz, -by)
P_u = np.stack([-V['p'][:, 0], V['p'][:, 2], -V['p'][:, 1]], 1).astype(float)
_hga_names = [b[0] for b in bones]
remap = np.array([_hga_names.index(n) if n in _hga_names else -1 for n in names])   # HGM bone index -> HGA bone index
print('BONES missing from the HGA:', [n for n in names if n not in _hga_names])
B = np.where(V['b'] >= 0, remap[np.maximum(V['b'], 0)], 0); W = V['w'].astype(float)
# Unity's SkinnedMeshRenderer uses QualitySettings.skinWeights (Auto): SKIN_BONES=1/2 mimics a game set to fewer
# bones per vertex (keeps the heaviest N weights, renormalised), 4 = the file as written
_N = int(os.environ.get('SKIN_BONES', '4'))
if _N < 4:
    _o = np.argsort(-W, axis=1); W = np.take_along_axis(W, _o, 1); B = np.take_along_axis(B, _o, 1)
    W[:, _N:] = 0; W /= np.maximum(W.sum(1, keepdims=True), 1e-9)


def skin(pose):
    world = []
    for k, (name, parent, rp, rr, bp) in enumerate(bones):
        L = trs(pose[k, :3], pose[k, 3:])
        world.append(L if parent < 0 else world[parent] @ L)
    S = np.array([world[k] @ bones[k][4] for k in range(bc)])
    h = np.c_[P_u, np.ones(len(P_u))]
    out = np.zeros_like(P_u)
    for j in range(4):
        out += W[:, j:j + 1] * np.einsum('nij,nj->ni', S[B[:, j]], h)[:, :3]
    return out


# ---------- topology ----------
edges = {}
for t in IDX:
    for e in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
        k = tuple(sorted(e)); edges[k] = edges.get(k, 0) + 1
print('TOPOLOGY (as stored, split at UV/normal seams)', os.path.basename(HGM), 'vertices', nv, 'triangles', len(IDX), 'open boundary edges',
      sum(1 for c in edges.values() if c == 1), 'non-manifold edges', sum(1 for c in edges.values() if c > 2))
# welded by position (0.1 mm): the real surface topology, seams closed
_key = np.round(V['p'] / 1e-4).astype(np.int64)
_, weld = np.unique(_key, axis=0, return_inverse=True); weld = weld.ravel()
wedges = {}
for t in weld[IDX]:
    if len(set(t)) < 3: continue
    for e in ((t[0], t[1]), (t[1], t[2]), (t[2], t[0])):
        k = tuple(sorted(e)); wedges[k] = wedges.get(k, 0) + 1
print('TOPOLOGY (welded)', os.path.basename(HGM), 'vertices', int(weld.max()) + 1, 'open boundary edges',
      sum(1 for c in wedges.values() if c == 1), 'non-manifold edges', sum(1 for c in wedges.values() if c > 2))
# faces whose stored normals disagree with their winding (they render inside out once culled)
_fn = np.cross(V['p'][IDX[:, 1]] - V['p'][IDX[:, 0]], V['p'][IDX[:, 2]] - V['p'][IDX[:, 0]])
_vn = V['n'][IDX].sum(1)
print('WINDING faces facing against their stored normals:', int(np.sum((_fn * _vn).sum(1) < 0)), 'of', len(IDX))

# ---------- shells: arm L / arm R / body, by where each vertex's weight is ----------
ARMB = {'L': {n for n in names if n.endswith('.L') and n.split('.')[0] in ('UpperArm', 'LowerArm', 'Hand')},
        'R': {n for n in names if n.endswith('.R') and n.split('.')[0] in ('UpperArm', 'LowerArm', 'Hand')}}
def _armw(k, side):
    return sum(float(V['w'][k][j]) for j in range(4) if V['b'][k][j] >= 0 and names[V['b'][k][j]] in ARMB[side])
_aw = np.array([[_armw(k, 'L'), _armw(k, 'R')] for k in range(nv)])
CLS = np.where(_aw[:, 0] > 0.5, 1, np.where(_aw[:, 1] > 0.5, 2, 0))       # 0 body, 1 arm L, 2 arm R
MIXED = int(np.sum((_aw.sum(1) > 1e-4) & (_aw.sum(1) < 1 - 1e-4)))
print('SHELLS vertices body', int(np.sum(CLS == 0)), 'arm L', int(np.sum(CLS == 1)), 'arm R', int(np.sum(CLS == 2)),
      '| vertices with mixed body+arm weight:', MIXED)
for c, nm in ((0, 'body'), (1, 'arm L'), (2, 'arm R')):
    se = {}
    for t in IDX:
        if not all(CLS[t] == c): continue
        w3 = weld[t]
        if len(set(w3)) < 3: continue
        for e in ((w3[0], w3[1]), (w3[1], w3[2]), (w3[2], w3[0])):
            k = tuple(sorted(e)); se[k] = se.get(k, 0) + 1
    print('SHELL', nm, 'open boundary edges', sum(1 for v in se.values() if v == 1), 'non-manifold', sum(1 for v in se.values() if v > 2))
# webbing: triangles of the body shell (no arm weight at all on any corner) whose area grows > 1.5x, and any
# triangle touching both shells (a bridge)
BODY_T = np.array([all(_aw[t].sum(1) < 1e-4) for t in IDX])
BRIDGE_T = np.array([len(set(CLS[t])) > 1 for t in IDX])
print('BRIDGES triangles spanning body and an arm:', int(BRIDGE_T.sum()))
def _areas(X):
    return 0.5 * np.linalg.norm(np.cross(X[IDX[:, 1]] - X[IDX[:, 0]], X[IDX[:, 2]] - X[IDX[:, 0]]), axis=1)
A0 = _areas(V['p'].astype(float))
UPPER_T = V['p'][IDX][:, :, 2].min(1) > 0.80     # above the belt: where arm webbing shows (legs stretch on their own)

# ---------- scene ----------
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
eng = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items]
sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in eng else 'BLENDER_EEVEE_NEXT'
sc.view_settings.view_transform = 'Standard'
world = bpy.data.worlds.new('W'); sc.world = world; world.use_nodes = True
world.node_tree.nodes['Background'].inputs[0].default_value = (0.25, 0.32, 0.22, 1)   # dark ground green: holes show
sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); sc.collection.objects.link(sun)
sun.data.energy = 3; sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'
sc.render.resolution_x = sc.render.resolution_y = 360
mat = bpy.data.materials.new('M'); mat.use_nodes = True; mat.use_backface_culling = True
if hasattr(mat, 'use_backface_culling_shadow'): mat.use_backface_culling_shadow = True
nt = mat.node_tree; tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = bpy.data.images.load(TEX)
nt.links.new(tex.outputs['Color'], nt.nodes['Principled BSDF'].inputs['Base Color'])
me = bpy.data.meshes.new('Runtime')
# Unity winding is reversed against Blender's; back in Blender space the original winding applies
me.from_pydata([tuple(p) for p in V['p']], [], [tuple(t) for t in IDX])
me.update()
uvl = me.uv_layers.new()
for poly in me.polygons:
    for li in poly.loop_indices:
        u, v = V['uv'][me.loops[li].vertex_index]; uvl.data[li].uv = (u, v)
me.materials.append(mat)
if os.environ.get('COLOR_SHELLS'):
    # debug: body grey, arm L red, arm R blue, flat-coloured lids/plug (all three UVs equal) green
    cols = [(0.6, 0.6, 0.6), (0.9, 0.15, 0.1), (0.1, 0.3, 0.9), (0.1, 0.9, 0.2)]
    me.materials.clear()
    for c in cols:
        m = bpy.data.materials.new('S'); m.use_nodes = True; m.use_backface_culling = True
        m.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (*c, 1); me.materials.append(m)
    uvs = V['uv'][IDX]
    flat = np.all(np.abs(uvs - uvs[:, :1]) < 1e-6, axis=(1, 2))
    for k, poly in enumerate(me.polygons):
        poly.material_index = 3 if flat[k] else int(np.bincount(CLS[IDX[k]], minlength=3).argmax())
obj = bpy.data.objects.new('Runtime', me); sc.collection.objects.link(obj)
PRESET = {'front': (0, 8, (0, 0, 1.0), 2.6), 'back': (180, 8, (0, 0, 1.0), 2.6), 'threequarter': (-35, 15, (0, 0, 1.0), 2.6),
          'threequarter_back': (145, 15, (0, 0, 1.0), 2.6), 'low': (-30, -8, (0, 0.1, 1.12), 1.1),
          'select': (0, 10, (0, 0, 1.0), 2.5), 'side': (90, 8, (0, 0, 1.0), 2.6), 'sideL': (-90, 8, (0, 0, 1.0), 2.6), 'neck': (-30, -14, (0, -0.05, 1.12), 0.6), 'neckfront': (0, -14, (0, -0.05, 1.12), 0.6), 'shoulder': (-35, 15, (0, 0.05, 1.02), 1.25)}
for job in JOBS.split(';'):
    clip, frs = job.split(':')
    for f in (int(x) for x in frs.split(',')):
        pose = clips[clip][f % len(clips[clip])]
        U = skin(pose)
        Bp = np.stack([-U[:, 0], -U[:, 2], U[:, 1]], 1)          # back to Blender space for viewing
        _r = _areas(Bp) / np.maximum(A0, 1e-9); _ok = A0 > 1e-7
        _web = _ok & ~BRIDGE_T & (_r > float(os.environ.get('WEB_T', '1.5')))
        if os.environ.get('WEB_DUMP'):
            for k in np.argsort(-np.where(_ok & UPPER_T, _r, 0))[:int(os.environ['WEB_DUMP'])]:
                t = IDX[k]
                print(f'  tri {k} x{_r[k]:.1f} rest {V["p"][t].mean(0).round(2)} cls {CLS[t]} armw {_aw[t].sum(1).round(2)} area {A0[k]*1e4:.1f}cm2')
        print(f'WEB {clip}:{f} stretched >{os.environ.get('WEB_T', '1.5')}x: body {int(np.sum(_web & BODY_T))} (max {(_r[_ok & BODY_T].max() if np.any(_ok & BODY_T) else 0):.2f}x), '
              f'upper body only {int(np.sum(_web & UPPER_T & BODY_T))} (max {(_r[_ok & UPPER_T & BODY_T].max() if np.any(_ok & UPPER_T & BODY_T) else 0):.2f}x), upper body+arms {int(np.sum(_web & UPPER_T))} (max {_r[_ok & ~BRIDGE_T & UPPER_T].max():.2f}x), bridges max {(_r[_ok & BRIDGE_T].max() if np.any(_ok & BRIDGE_T) else 0):.2f}x')
        for k, v in enumerate(me.vertices): v.co = Bp[k]
        me.update()
        for view in ([] if VIEWS == ['none'] else VIEWS):
            yaw, pitch, tgt, ortho = PRESET[view]
            yw, pt = math.radians(yaw), math.radians(pitch); c = Vector(tgt); dist = 8
            cam.location = c + Vector((math.sin(yw) * math.cos(pt) * dist, -math.cos(yw) * math.cos(pt) * dist, math.sin(pt) * dist))
            cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler(); cam.data.ortho_scale = ortho
            sc.render.filepath = os.path.join(OUT, f'{view}_{clip}_{f:03d}.png'); bpy.ops.render.render(write_still=True)
print('RUNTIME PREVIEW done', OUT)
