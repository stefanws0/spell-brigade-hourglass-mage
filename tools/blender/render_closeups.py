# Close-up review renders (0.6.4): select-screen camera, 3/4 shoulders, neck/base.
#   blender -b <v6.blend> -P render_closeups.py -- <out_dir> <Clip:f,f,f;Clip:f,...> [views=select,shoulder,neck,neckside]
# Writes <out_dir>/<view>_<clip>_<frame>.png at 320 px.
import bpy, sys, os, math
from mathutils import Vector

argv = sys.argv[sys.argv.index('--') + 1:]
OUT = argv[0]; os.makedirs(OUT, exist_ok=True)
JOBS = [(c.split(':')[0], [int(x) for x in c.split(':')[1].split(',')]) for c in argv[1].split(';')]
VIEWS = argv[2].split(',') if len(argv) > 2 else ['select', 'shoulder', 'neck', 'neckside']
sc = bpy.context.scene
rig = bpy.data.objects['HourglassRig']
for o in list(bpy.data.objects):
    if o.type == 'MESH' and o.name != 'HourglassMage': bpy.data.objects.remove(o)
eng = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items]
sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in eng else 'BLENDER_EEVEE_NEXT'
sc.view_settings.view_transform = 'Standard'
sc.world = sc.world or bpy.data.worlds.new('W'); sc.world.use_nodes = True
sc.world.node_tree.nodes['Background'].inputs[0].default_value = (0.78, 0.78, 0.8, 1)
sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); sc.collection.objects.link(sun)
sun.data.energy = 3; sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'
sc.render.resolution_x = sc.render.resolution_y = 320
# view: (yaw, pitch, target, ortho scale)
PRESET = {'select': (0, 10, (0, 0, 1.0), 2.5), 'shoulder': (-35, 15, (0, 0.05, 1.02), 1.25),
          'neck': (0, 8, (0, 0.12, 1.15), 0.95), 'neckside': (90, 8, (0, 0.12, 1.15), 0.95)}
for clip, frames in JOBS:
    act = bpy.data.actions[clip]; rig.animation_data.action = act
    if hasattr(rig.animation_data, 'action_slot') and act.slots: rig.animation_data.action_slot = act.slots[0]
    for view in VIEWS:
        yaw, pitch, tgt, ortho = PRESET[view]
        yw, pt = math.radians(yaw), math.radians(pitch); c = Vector(tgt); d = 8
        cam.location = c + Vector((math.sin(yw) * math.cos(pt) * d, -math.cos(yw) * math.cos(pt) * d, math.sin(pt) * d))
        cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
        cam.data.ortho_scale = ortho
        for f in frames:
            sc.frame_set(f); sc.render.filepath = os.path.join(OUT, f'{view}_{clip}_{f:03d}.png'); bpy.ops.render.render(write_still=True)
print('CLOSEUPS done')
