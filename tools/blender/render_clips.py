# Check sheets for the v6 clips: per clip a contact sheet (rows front / side / top, 8 frames) and a GIF (3/4 view).
#   blender -b HourglassMage_rigged_v6.blend -P render_clips.py -- <out_dir>
import bpy, sys, os, math
import numpy as np
from mathutils import Vector
OUT = sys.argv[sys.argv.index('--') + 1]; os.makedirs(OUT, exist_ok=True)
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
cam.data.type = 'ORTHO'; cam.data.ortho_scale = 2.9
R = 256; sc.render.resolution_x = sc.render.resolution_y = R
VIEWS = {'front': (0, 5), 'side': (90, 5), 'top': (20, 70), 'threequarter': (-35, 20)}
def place(view):
    yaw, pitch = (math.radians(x) for x in VIEWS[view]); c = Vector((0, 0, 1.05)); d = 8
    cam.location = c + Vector((math.sin(yaw) * math.cos(pitch) * d, -math.cos(yaw) * math.cos(pitch) * d, math.sin(pitch) * d))
    cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
tmp = os.path.join(OUT, '_tmp.png')
def shot():
    sc.render.filepath = tmp; bpy.ops.render.render(write_still=True)
    im = bpy.data.images.load(tmp); a = np.array(im.pixels[:], np.float32).reshape(R, R, 4); bpy.data.images.remove(im); return a
def save(arr, path):
    h, w = arr.shape[:2]; img = bpy.data.images.new('s', w, h); img.pixels = arr.ravel(); img.filepath_raw = path; img.file_format = 'PNG'; img.save(); bpy.data.images.remove(img)
ONLY = os.environ.get('CLIPS', 'Idle,Run,Flip').split(',')
for act in [a for a in bpy.data.actions if a.name in ONLY]:
    rig.animation_data.action = act
    if hasattr(rig.animation_data, 'action_slot') and act.slots: rig.animation_data.action_slot = act.slots[0]
    n = int(act.get('frames', 16)); picks = [round(i * (n - 1) / 7) for i in range(8)]
    rows = []
    for view in ('front', 'side', 'top'):
        place(view); tiles = []
        for f in picks: sc.frame_set(f); tiles.append(shot())
        rows.append(np.concatenate(tiles, axis=1))
    save(np.concatenate(rows[::-1], axis=0), os.path.join(OUT, f'{act.name}_sheet.png'))
    place('threequarter'); fdir = os.path.join(OUT, f'{act.name}_frames'); os.makedirs(fdir, exist_ok=True)
    for f in range(n): sc.frame_set(f); save(shot(), os.path.join(fdir, f'{f:03d}.png'))
    print('SHEET', act.name, n)
os.remove(tmp)
