# Pocket Watch skin, step 1: Meshy OBJ -> normalised, decimated low-poly (no UVs yet).
#   blender -b -P pw_1_decimate.py -- <meshy.obj> <out.blend> <target_tris>
# Normalises to Horatio's frame: Z up, faces -Y, feet at z = 0, legs centred on x = 0, total height 2.084 (Horatio's,
# ring included). The high-poly copy stays in the file (object "PW_high") as the bake source.
# Decimation is a collapse with a protect group: the watch face (dots, eyes, mouth), the crown ring, the chain and the
# gloves' fingers collapse last, so they keep their outline at ~6k triangles.
import bpy, sys, numpy as np, bmesh
argv = sys.argv[sys.argv.index('--') + 1:]
OBJ, OUT, TARGET = argv[0], argv[1], int(argv[2])
HEIGHT = 2.084
PROTECT = float(argv[3]) if len(argv) > 3 else 0.8
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.obj_import(filepath=OBJ)
hi = bpy.context.selected_objects[0]
hi.name = 'PW_high'
bpy.context.view_layer.objects.active = hi
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = hi.data
co = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('co', co); P = co.reshape(-1, 3)
s = HEIGHT / (P[:, 2].max() - P[:, 2].min())
feet = P[P[:, 2] < P[:, 2].min() + 0.1]
cx = 0.5 * (feet[:, 0].min() + feet[:, 0].max())
torso = P[(P[:, 2] - P[:, 2].min() > 0.35 / s) & (P[:, 2] - P[:, 2].min() < 0.6 / s)]
cy = 0.5 * (torso[:, 1].min() + torso[:, 1].max())
P = (P - np.array([cx, cy, P[:, 2].min()])) * s
me.vertices.foreach_set('co', P.ravel()); me.update()
print('NORMALISED scale', s, 'shift', cx, cy, 'bbox', P.min(0).round(3), P.max(0).round(3))

lo = hi.copy(); lo.data = hi.data.copy(); lo.name = 'PW_low'
bpy.context.collection.objects.link(lo)
# protect group
z, x, y = P[:, 2], P[:, 0], P[:, 1]
wf = np.zeros(len(P))
front = (z > 1.0) & (y < -0.12)              # watch face + bezel
# the flat cream face itself needs few triangles: protect only what leaves its plane (eye/mouth dents, bezel)
core = (z > 1.2) & (z < 1.6) & (np.abs(x) < 0.12) & (y < -0.12)
yface = float(np.median(y[core]))
front &= np.abs(y - yface) > 0.006
print('FACE plane y', round(yface, 4))
ring = z > 1.78                              # crown + ring
chain = (x < -0.2) & (z > 0.85) & (z < 1.9) & (y < 0.05)   # chain down the character's right side
gloves = np.abs(x) > 0.55
wf[front] = 1.0; wf[ring] = 1.0; wf[chain] = 0.8; wf[gloves] = 0.6
# the modifier collapses where the group weight is high: protected areas get a low weight
vg = lo.vertex_groups.new(name='protect')
wd = 1.0 - PROTECT * wf
for val in np.unique(wd):
    vg.add(np.where(wd == val)[0].tolist(), float(val), 'REPLACE')
m = lo.modifiers.new('dec', 'DECIMATE'); m.decimate_type = 'COLLAPSE'
m.ratio = TARGET / len(me.polygons) / 1.0
m.vertex_group = 'protect'; m.vertex_group_factor = 1.0
m.use_collapse_triangulate = True
bpy.context.view_layer.objects.active = lo
bpy.ops.object.modifier_apply(modifier='dec')
lo.vertex_groups.clear()
print('LOW tris', len(lo.data.polygons), 'verts', len(lo.data.vertices))
# loose parts and open edges
bm = bmesh.new(); bm.from_mesh(lo.data)
print('OPEN edges', sum(1 for e in bm.edges if e.is_boundary), 'NONMANIFOLD', sum(1 for e in bm.edges if not e.is_manifold and not e.is_boundary))
seen = set(); parts = []
for v in bm.verts:
    if v.index in seen: continue
    st = [v]; seen.add(v.index); n = 0; zs = []
    while st:
        a = st.pop(); n += 1; zs.append(a.co.z)
        for e in a.link_edges:
            b = e.other_vert(a)
            if b.index not in seen: seen.add(b.index); st.append(b)
    parts.append((n, round(min(zs), 2), round(max(zs), 2)))
print('PARTS', len(parts), sorted(parts, reverse=True)[:20])
bm.free()
bpy.ops.wm.save_as_mainfile(filepath=OUT)
