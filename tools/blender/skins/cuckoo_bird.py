# The Cuckoo skin's little bird: chunky, low-poly, matte, painted yellow/orange like the game's props.
#   blender -b <cuckoo rigged.blend> -P cuckoo_bird.py -- <assets_dir>
# Writes <assets>/CuckooBird.hgm (one vertex group "Bird", modelled round its own origin, beak towards -Y = out of the
# door), CuckooBird.png (a 4-colour palette strip) and CuckooBird.json (where it hides inside the house and how far it
# slides out, Unity model space).
import bpy, bmesh, sys, os, json, math
from mathutils import Vector, Matrix
argv = sys.argv[sys.argv.index('--') + 1:]
ASSETS = argv[0]
TMP = argv[1] if len(argv) > 1 else None
EXPORT = os.path.join(os.path.dirname(__file__), '..', 'export_hgm.py')

# palette columns (u centre of each colour in the strip)
PAL = {'yellow': (0.95, 0.76, 0.19), 'orange': (0.91, 0.47, 0.16), 'cream': (0.99, 0.90, 0.66), 'eye': (0.16, 0.10, 0.07)}
ORDER = list(PAL)
U = {k: (i + 0.5) / len(ORDER) for i, k in enumerate(ORDER)}

bm = bmesh.new()
uvl = bm.loops.layers.uv.new('UV')


def part(kind, colour, mat, smooth=True, **kw):
    geom = getattr(bmesh.ops, kind)(bm, matrix=mat, calc_uvs=False, **kw)
    faces = {f for v in geom['verts'] for f in v.link_faces}
    for f in faces:
        f.smooth = smooth
        for lp in f.loops: lp[uvl].uv = (U[colour], 0.5)


def ell(rx, ry, rz, at): return Matrix.Translation(at) @ Matrix.Diagonal((rx, ry, rz, 1))


part('create_uvsphere', 'yellow', ell(0.034, 0.042, 0.031, (0, 0, 0)), u_segments=10, v_segments=7, radius=1)          # body
part('create_uvsphere', 'cream', ell(0.024, 0.026, 0.020, (0, -0.016, -0.010)), u_segments=8, v_segments=6, radius=1)   # belly
part('create_uvsphere', 'yellow', ell(0.026, 0.026, 0.025, (0, -0.036, 0.030)), u_segments=10, v_segments=7, radius=1)  # head
for s in (-1, 1):
    part('create_uvsphere', 'orange', ell(0.010, 0.030, 0.020, (s * 0.031, 0.006, 0.004)), u_segments=8, v_segments=5, radius=1)  # wings
    part('create_uvsphere', 'eye', ell(0.006, 0.005, 0.007, (s * 0.017, -0.055, 0.036)), u_segments=6, v_segments=4, radius=1, smooth=False)  # eyes
# beak: a 4-sided cone pointing -Y
part('create_cone', 'orange', Matrix.Translation((0, -0.066, 0.026)) @ Matrix.Rotation(math.radians(90), 4, 'X'),
     cap_ends=True, segments=4, radius1=0.012, radius2=0.0, depth=0.026, smooth=False)
# tail: a flattened cone pointing +Y and up
part('create_cone', 'orange', Matrix.Translation((0, 0.052, 0.016)) @ Matrix.Rotation(math.radians(-110), 4, 'X') @ Matrix.Diagonal((1.0, 0.35, 1.0, 1)),
     cap_ends=True, segments=6, radius1=0.022, radius2=0.004, depth=0.040, smooth=False)
bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
me = bpy.data.meshes.new('CuckooBird'); bm.to_mesh(me); bm.free()
ob = bpy.data.objects.new('CuckooBird', me); bpy.context.scene.collection.objects.link(ob)
ob.vertex_groups.new(name='Bird').add(list(range(len(me.vertices))), 1.0, 'REPLACE')
img = bpy.data.images.new('CuckooBird', 64, 4, alpha=False)
px = []
for y in range(4):
    for x in range(64):
        px += [*PAL[ORDER[min(len(ORDER) - 1, x * len(ORDER) // 64)]], 1.0]
img.pixels = px
mat = bpy.data.materials.new('CuckooBird'); mat.use_nodes = True
tn = mat.node_tree.nodes.new('ShaderNodeTexImage'); tn.image = img; tn.interpolation = 'Closest'
mat.node_tree.links.new(tn.outputs['Color'], mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
me.materials.append(mat)
img.filepath_raw = os.path.join(ASSETS, 'CuckooBird.png'); img.file_format = 'PNG'; img.save(); img.pack()
# hidden inside the house just behind the arched door (Blender (0, -0.10, 1.69)); out: 21 cm forwards
hidden_b = Vector((0.0, -0.10, 1.69)); out_b = Vector((0.0, -0.21, 0.0))
json.dump({'hidden': [-hidden_b.x, hidden_b.z, -hidden_b.y], 'out': [-out_b.x, out_b.z, -out_b.y],
           'note': 'Unity model space of the skin mesh; the bird mesh is modelled round its own origin, beak to +Z (out of the door)'},
          open(os.path.join(ASSETS, 'CuckooBird.json'), 'w'), indent=1)
print('BIRD tris', sum(len(p.vertices) - 2 for p in me.polygons))
if TMP: bpy.ops.wm.save_as_mainfile(filepath=TMP)
