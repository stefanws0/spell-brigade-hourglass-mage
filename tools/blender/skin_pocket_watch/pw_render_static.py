# Quick static renders of one mesh object (textured, back faces culled) from a few views; optional wire overlay.
#   blender -b <file.blend> -P pw_render_static.py -- <object> <out_dir> <prefix> [views] [wire]
import bpy, sys, os, math
from mathutils import Vector
argv = sys.argv[sys.argv.index('--') + 1:]
NAME, OUT, PRE = argv[:3]
VIEWS = argv[3].split(',') if len(argv) > 3 else ['front', 'back', 'side', 'face']
WIRE = len(argv) > 4 and argv[4] == 'wire'
os.makedirs(OUT, exist_ok=True)
sc = bpy.context.scene
for o in bpy.data.objects:
    o.hide_render = o.name != NAME
ob = bpy.data.objects[NAME]
for m in ob.data.materials:
    if m: m.use_backface_culling = True
sc.render.engine = 'BLENDER_EEVEE'
sc.view_settings.view_transform = 'Standard'
w = bpy.data.worlds.new('W'); sc.world = w; w.use_nodes = True
w.node_tree.nodes['Background'].inputs[0].default_value = (0.25, 0.32, 0.22, 1)
sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); sc.collection.objects.link(sun)
sun.data.energy = 3; sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; sc.render.resolution_x = sc.render.resolution_y = 600
if WIRE:
    wm = bpy.data.materials.new('wire'); wm.use_nodes = True
    wm.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0, 0, 0, 1)
    wo = ob.copy(); wo.data = ob.data.copy(); sc.collection.objects.link(wo); wo.hide_render = False
    wo.data.materials.clear(); wo.data.materials.append(wm)
    mod = wo.modifiers.new('w', 'WIREFRAME'); mod.thickness = 0.0015; mod.use_replace = True
PRESET = {'front': (0, 5, (0, 0, 1.04), 2.3), 'back': (180, 5, (0, 0, 1.04), 2.3), 'side': (90, 5, (0, 0, 1.04), 2.3),
          'sideL': (-90, 5, (0, 0, 1.04), 2.3), 'face': (0, 0, (0, -0.2, 1.42), 0.95), 'top55': (-20, 55, (0, 0, 1.0), 2.5),
          'threequarter': (-35, 15, (0, 0, 1.04), 2.3), 'hands': (-30, 20, (0.55, -0.2, 0.55), 0.7)}
for v in VIEWS:
    yaw, pitch, tgt, ortho = PRESET[v]
    yw, pt = math.radians(yaw), math.radians(pitch); c = Vector(tgt); dist = 8
    cam.location = c + Vector((math.sin(yw) * math.cos(pt) * dist, -math.cos(yw) * math.cos(pt) * dist, math.sin(pt) * dist))
    cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler(); cam.data.ortho_scale = ortho
    sc.render.filepath = os.path.join(OUT, f'{PRE}_{v}.png'); bpy.ops.render.render(write_still=True)
