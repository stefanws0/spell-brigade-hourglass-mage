# Render the character-select portraits and the trait mini icon from the rigged model (rest pose).
#   blender -b HourglassMage_rigged_v5.blend -P render_portraits.py -- <out_dir>
# Writes portrait_raw.png (832x772, transparent, outlined 3/4 bust) and icon_raw.png (512x512, flat toon head).
# tools/make_portraits.py then adds the game-style backgrounds and sizes.
import bpy, sys, math, os
from mathutils import Vector
out = sys.argv[sys.argv.index('--') + 1]; os.makedirs(out, exist_ok=True)
sc = bpy.context.scene
for o in list(bpy.data.objects):
    if o.type == 'MESH' and o.name != 'HourglassMage': bpy.data.objects.remove(o)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); arm.data.pose_position = 'REST'
body = bpy.data.objects['HourglassMage']
eng = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items]
sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in eng else 'BLENDER_EEVEE_NEXT'
sc.render.film_transparent = True
sc.view_settings.view_transform = 'Standard'
sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'
sc.world = sc.world or bpy.data.worlds.new('W'); sc.world.use_nodes = True
bg = sc.world.node_tree.nodes.get('Background'); bg.inputs[0].default_value = (0.85, 0.8, 1, 1); bg.inputs[1].default_value = 0.9
key = bpy.data.objects.new('Key', bpy.data.lights.new('Key', 'SUN')); sc.collection.objects.link(key)
key.data.energy = 3.2; key.rotation_euler = (math.radians(55), 0, math.radians(-40))
rim = bpy.data.objects.new('Rim', bpy.data.lights.new('Rim', 'SUN')); sc.collection.objects.link(rim)
rim.data.energy = 2.0; rim.data.color = (0.8, 0.6, 1.0); rim.rotation_euler = (math.radians(70), 0, math.radians(150))
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam
sc.render.use_freestyle = True
sc.render.line_thickness_mode = 'ABSOLUTE'
ls = sc.view_layers[0].freestyle_settings.linesets[0] if sc.view_layers[0].freestyle_settings.linesets else sc.view_layers[0].freestyle_settings.linesets.new('L')
ls.linestyle = ls.linestyle or bpy.data.linestyles.new('LS')
ls.linestyle.color = (0.03, 0.02, 0.05); ls.linestyle.thickness = 3.0
def shoot(path, w, h, target, yaw, pitch, dist, lens):
    sc.render.resolution_x, sc.render.resolution_y = w, h
    a, p = math.radians(yaw), math.radians(pitch)
    d = Vector((math.sin(a) * math.cos(p), -math.cos(a) * math.cos(p), math.sin(p)))
    cam.location = target + d * dist; cam.data.lens = lens
    cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = path; bpy.ops.render.render(write_still=True); print('RENDER', path)
# 3/4 bust like the game's portraits: head big, upper-left, shoulders cut off at the bottom
shoot(os.path.join(out, 'portrait_raw.png'), 832, 772, Vector((0.08, 0, 1.55)), -28, 8, 2.4, 50)
# mini icon: the head alone, flatter light, thicker outline
ls.linestyle.thickness = 6.0; key.data.energy = 2.4; bg.inputs[1].default_value = 1.6
shoot(os.path.join(out, 'icon_raw.png'), 512, 512, Vector((0.0, 0, 1.66)), -25, 6, 2.25, 50)
