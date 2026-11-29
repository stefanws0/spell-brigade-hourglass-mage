# Run comparison renders: Horatio's Run (open the v6 blend) or Eugenie's Move (pass --eugenie <Eugenie_rigged.glb>),
# 16 evenly spaced phases of one cycle, from the side and from the game's camera (58 degrees down, character running
# to screen right), 256 px. Only for local review sheets: Eugenie's model is the game's and is never published.
#   blender -b HourglassMage_rigged_v6.blend -P render_compare.py -- <out_dir>
#   blender -b -P render_compare.py -- <out_dir> --eugenie <Eugenie_rigged.glb>
import bpy, sys, os, math
from mathutils import Vector

argv = sys.argv[sys.argv.index('--') + 1:]
OUT = argv[0]
EUG = argv[argv.index('--eugenie') + 1] if '--eugenie' in argv else None
if EUG:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=EUG)
    rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    want = __import__('os').environ.get('CLIP', 'Move')
    act = next(a for a in bpy.data.actions if a.name.split('|')[-1].lower().startswith(want.lower()))
    root = rig
    while root.parent: root = root.parent
else:
    rig = bpy.data.objects['HourglassRig']
    for o in list(bpy.data.objects):
        if o.type == 'MESH' and o.name != 'HourglassMage': bpy.data.objects.remove(o)
    act = bpy.data.actions[__import__('os').environ.get('CLIP', 'Run')]
    root = rig
sc = bpy.context.scene
rig.animation_data_create(); rig.animation_data.action = act
if hasattr(rig.animation_data, 'action_slot') and act.slots: rig.animation_data.action_slot = act.slots[0]
f0, f1 = act.frame_range
n_src = (f1 - f0) if EUG else int(act.get('frames', 16))
root.rotation_mode = 'XYZ'
root.rotation_euler = (root.rotation_euler[0], root.rotation_euler[1], root.rotation_euler[2] + math.pi / 2)  # face +X

eng = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items]
sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in eng else 'BLENDER_EEVEE_NEXT'
sc.view_settings.view_transform = 'Standard'
sc.world = sc.world or bpy.data.worlds.new('W'); sc.world.use_nodes = True
sc.world.node_tree.nodes['Background'].inputs[0].default_value = (0.42, 0.5, 0.36, 1)
sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); sc.collection.objects.link(sun)
sun.data.energy = 3; sun.rotation_euler = (math.radians(40), 0, math.radians(-30))
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; cam.data.ortho_scale = 3.0
sc.render.resolution_x = sc.render.resolution_y = 256
VIEWS = {'side': 5, 'gamecam': 58}
os.makedirs(OUT, exist_ok=True)
for view, el in VIEWS.items():
    c = Vector((0, 0, 0.9)); el_r = math.radians(el); d = 10
    cam.location = c + Vector((0, -math.cos(el_r) * d, math.sin(el_r) * d))
    cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
    vd = os.path.join(OUT, view); os.makedirs(vd, exist_ok=True)
    N = int(__import__('os').environ.get('SAMPLES', '16'))
    for i in range(N):
        fr = f0 + i * n_src / N
        sc.frame_set(int(fr), subframe=fr - int(fr))
        sc.render.filepath = os.path.join(vd, f'{i:03d}.png'); bpy.ops.render.render(write_still=True)
print('COMPARE', 'Eugenie' if EUG else 'Horatio', act.name, n_src)
