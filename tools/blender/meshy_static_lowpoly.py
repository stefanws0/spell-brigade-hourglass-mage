# Low-poly pass for Borrowed Time's Meshy props (pocket-watch case, cog), the same way the hourglass got its own:
# weld, collapse-decimate, smart-UV, bake the Meshy colour onto the low-poly mesh, fill bake misses, then write the
# mod's runtime static mesh (HGM1 with one bone, all weights 1) + its colour PNG.
#   blender -b -P meshy_static_lowpoly.py -- <in.obj> <out_dir> <name> <target_tris> [axis_fix]
# axis_fix: how to turn the model so its flat face looks along Blender +Y (Unity -Z, the camera side of the mod's
#   billboards): one of none, x90, x-90, y90, y-90, z90, z-90, x180, z180. Use 'probe' to only print the bounds.
# Writes <out_dir>/<name>.hgm, <name>.png and <name>_lowpoly.glb (preview). Coordinates stay in Blender space
# (Z up); the mod converts them (Core/HgmMesh.cs) and centres/scales the frame itself.
import bpy, bmesh, sys, os, math, struct
import numpy as np
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index('--') + 1:]
SRC, OUT, NAME, TRIS = argv[0], argv[1], argv[2], int(argv[3])
FIX = argv[4] if len(argv) > 4 else 'none'
TEX = 1024
os.makedirs(OUT, exist_ok=True)


def log(*a): print('MESHY', *a, flush=True)


def tri_count(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.wm.obj_import(filepath=SRC)
meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
if len(meshes) > 1:
    bpy.ops.object.select_all(action='DESELECT')
    for o in meshes: o.select_set(True)
    bpy.context.view_layer.objects.active = meshes[0]
    bpy.ops.object.join()
hp = bpy.context.view_layer.objects.active or meshes[0]
hp.name = 'HP'
mw = hp.matrix_world.copy(); hp.data.transform(mw); hp.matrix_world.identity()
rot = {'none': None, 'x90': ('X', 90), 'x-90': ('X', -90), 'y90': ('Y', 90), 'y-90': ('Y', -90), 'z90': ('Z', 90),
       'z-90': ('Z', -90), 'x180': ('X', 180), 'z180': ('Z', 180), 'probe': None}[FIX]
if rot: hp.data.transform(Matrix.Rotation(math.radians(rot[1]), 4, rot[0]))
vs = [v.co for v in hp.data.vertices]
mn = Vector((min(p.x for p in vs), min(p.y for p in vs), min(p.z for p in vs)))
mx = Vector((max(p.x for p in vs), max(p.y for p in vs), max(p.z for p in vs)))
hp.data.transform(Matrix.Translation(-(mn + mx) / 2))
log('bounds', tuple(round(x, 3) for x in (mx - mn)), 'tris', tri_count(hp))
if FIX == 'probe':
    # where does the open face look? count big flat polygons facing each way
    acc = {}
    for p in hp.data.polygons:
        n = p.normal
        k = max(((abs(n.x), 'x' if n.x > 0 else '-x'), (abs(n.y), 'y' if n.y > 0 else '-y'), (abs(n.z), 'z' if n.z > 0 else '-z')))[1]
        acc[k] = acc.get(k, 0) + p.area
    log('area by facing', {k: round(v, 3) for k, v in sorted(acc.items())})
    sys.exit(0)

lp = hp.copy(); lp.data = hp.data.copy(); lp.name = 'LP'
bpy.context.scene.collection.objects.link(lp)
bpy.context.view_layer.objects.active = lp
size = max(mx - mn)
bm = bmesh.new(); bm.from_mesh(lp.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=size * 1e-4)
bm.to_mesh(lp.data); bm.free()
m = lp.modifiers.new('dec', 'DECIMATE'); m.decimate_type = 'COLLAPSE'
m.ratio = TRIS / max(1, tri_count(lp)); m.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier=m.name)
bm = bmesh.new(); bm.from_mesh(lp.data); bmesh.ops.triangulate(bm, faces=bm.faces[:]); bm.to_mesh(lp.data); bm.free()
log('lowpoly tris', tri_count(lp))

bpy.ops.object.select_all(action='DESELECT'); lp.select_set(True); bpy.context.view_layer.objects.active = lp
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
while lp.data.uv_layers: lp.data.uv_layers.remove(lp.data.uv_layers[0])
lp.data.uv_layers.new(name='UV')
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.004, area_weight=0.0)
bpy.ops.uv.pack_islands(margin=0.004, rotate=True)
bpy.ops.object.mode_set(mode='OBJECT')

sc = bpy.context.scene
sc.render.engine = 'CYCLES'; sc.cycles.samples = 4; sc.cycles.device = 'CPU'
img = bpy.data.images.new(NAME, TEX, TEX, alpha=False); img.colorspace_settings.name = 'sRGB'
mat = bpy.data.materials.new(NAME + '_mat'); mat.use_nodes = True
nt = mat.node_tree; bsdf = nt.nodes['Principled BSDF']
tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = img
nt.links.new(tex.outputs['Color'], bsdf.inputs['Base Color'])
lp.data.materials.clear(); lp.data.materials.append(mat)
nt.nodes.active = tex
bpy.ops.object.select_all(action='DESELECT'); hp.select_set(True); lp.select_set(True); bpy.context.view_layer.objects.active = lp
bk = sc.render.bake
bk.use_selected_to_active = True; bk.use_cage = False
bk.cage_extrusion = 0.02 * size; bk.max_ray_distance = 0.06 * size
bk.margin = 16; bk.margin_type = 'EXTEND'
bk.use_pass_direct = False; bk.use_pass_indirect = False; bk.use_pass_color = True
bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}, use_clear=True)

# fill bake misses (pure black) by growing the neighbours in
px = np.array(img.pixels[:], dtype=np.float32).reshape(TEX, TEX, 4)
hole = px[..., :3].max(-1) < 0.03
ok = ~hole
for _ in range(60):
    if not hole.any(): break
    acc = np.zeros((TEX, TEX, 3), np.float32); cnt = np.zeros((TEX, TEX), np.float32)
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        acc += np.roll(np.roll(px[..., :3], dy, 0), dx, 1) * np.roll(np.roll(ok, dy, 0), dx, 1)[..., None]
        cnt += np.roll(np.roll(ok, dy, 0), dx, 1)
    fill = hole & (cnt > 0)
    px[fill, :3] = acc[fill] / cnt[fill][:, None]
    ok |= fill; hole &= ~fill
img.pixels = px.ravel()
img.filepath_raw = os.path.join(OUT, NAME + '.png'); img.file_format = 'PNG'; img.save()

# HGM1: Blender coordinates, one bone, loops split by uv/normal
me = lp.data
me.calc_loop_triangles()
uvl = me.uv_layers.active.data
cn = me.corner_normals
verts, index, idx = [], {}, []
for tri in me.loop_triangles:
    for li in tri.loops:
        vi = me.loops[li].vertex_index
        co = me.vertices[vi].co
        n = cn[li].vector
        uv = uvl[li].uv
        key = (vi, round(uv[0], 6), round(uv[1], 6), round(n.x, 4), round(n.y, 4), round(n.z, 4))
        if key not in index:
            index[key] = len(verts)
            verts.append((co.x, co.y, co.z, n.x, n.y, n.z, uv[0], uv[1]))
        idx.append(index[key])
with open(os.path.join(OUT, NAME + '.hgm'), 'wb') as f:
    f.write(b'HGM1'); f.write(struct.pack('<iiii', 1, len(verts), len(idx), 1))
    f.write(struct.pack('<i', 4)); f.write(b'Root')
    for v in verts:
        f.write(struct.pack('<8f', *v)); f.write(struct.pack('<4i', 0, -1, -1, -1)); f.write(struct.pack('<4f', 1, 0, 0, 0))
    f.write(struct.pack('<%di' % len(idx), *idx))
log('wrote', NAME, len(verts), 'verts', len(idx) // 3, 'tris')
bpy.data.objects.remove(hp)
bpy.ops.object.select_all(action='DESELECT'); lp.select_set(True); bpy.context.view_layer.objects.active = lp
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, NAME + '_lowpoly.glb'), export_format='GLB', use_selection=True)
