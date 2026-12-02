# Pocket Watch skin, step 2: new UVs on the low-poly and its base colour baked from the Meshy high-poly (2048 PNG).
#   blender -b pw_1_low.blend -P pw_2_bake.py -- <out.blend> <out_color.png> [size]
import bpy, sys, math
argv = sys.argv[sys.argv.index('--') + 1:]
OUT, PNG = argv[0], argv[1]
SIZE = int(argv[2]) if len(argv) > 2 else 2048
sc = bpy.context.scene
hi, lo = bpy.data.objects['PW_high'], bpy.data.objects['PW_low']
# UVs: fresh smart projection (the Meshy atlas is meaningless after the collapse)
for o in bpy.context.view_layer.objects: o.select_set(False)
bpy.context.view_layer.objects.active = lo; lo.select_set(True)
while lo.data.uv_layers: lo.data.uv_layers.remove(lo.data.uv_layers[0])
lo.data.uv_layers.new(name='UV')
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=0.006, area_weight=0.0, scale_to_bounds=False)
bpy.ops.uv.pack_islands(margin=0.004, rotate=True)
bpy.ops.object.mode_set(mode='OBJECT')
# target image + material on the low-poly
img = bpy.data.images.new('PocketWatch_color', SIZE, SIZE, alpha=False)
mat = bpy.data.materials.new('PocketWatchBaked'); mat.use_nodes = True
nt = mat.node_tree; tex = nt.nodes.new('ShaderNodeTexImage'); tex.image = img
nt.links.new(tex.outputs['Color'], nt.nodes['Principled BSDF'].inputs['Base Color'])
nt.nodes.active = tex
lo.data.materials.clear(); lo.data.materials.append(mat)
# bake
sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 4
bk = sc.render.bake
bk.use_selected_to_active = True; bk.use_cage = False; bk.cage_extrusion = 0.02; bk.max_ray_distance = 0.06
bk.margin = 12; bk.use_pass_direct = False; bk.use_pass_indirect = False; bk.use_pass_color = True
hi.hide_render = False; hi.select_set(True); lo.select_set(True); bpy.context.view_layer.objects.active = lo
bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}, use_selected_to_active=True, cage_extrusion=0.02, max_ray_distance=0.06, margin=12)
img.filepath_raw = PNG; img.file_format = 'PNG'; img.save()
img.filepath = PNG
print('BAKED', PNG, 'tris', len(lo.data.polygons))
bpy.ops.wm.save_as_mainfile(filepath=OUT)
