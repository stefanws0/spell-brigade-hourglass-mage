# Shape checks for the v6 clips (0.7.x): per frame, a silhouette mask from the front and the select-screen camera
# (glass included: its thin pillars sit inside the glass's own outline), and the number of faces whose normal flips against the rest
# pose (turned by the face's own bone). tools/spike_check.py finds thin spikes in the masks.
#   CLIPS=MenuIdle,Idle blender -b <v6.blend> -P shape_check.py -- <out_dir>
import bpy, sys, os, json, math
import numpy as np
from mathutils import Vector

OUT = sys.argv[sys.argv.index('--') + 1]; os.makedirs(OUT, exist_ok=True)
sc = bpy.context.scene
rig = bpy.data.objects['HourglassRig']
body = bpy.data.objects['HourglassMage']
for o in list(bpy.data.objects):
    if o.type == 'MESH' and o.name != 'HourglassMage': bpy.data.objects.remove(o)
sc.render.engine = 'BLENDER_WORKBENCH'
sc.display.shading.light = 'FLAT'; sc.display.shading.color_type = 'SINGLE'
sc.render.film_transparent = True
sc.render.resolution_x = sc.render.resolution_y = 320
sc.render.image_settings.color_mode = 'RGBA'
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; cam.data.ortho_scale = 2.7
VIEWS = {'front': 0, 'select': 10}

gi = {g.index: g.name for g in body.vertex_groups}
V = body.data.vertices
DOM = [gi[max(v.groups, key=lambda g: g.weight).group] if len(v.groups) else '' for v in V]
POLYS = [(tuple(p.vertices), p.normal.copy(), DOM[p.vertices[0]]) for p in body.data.polygons if p.area > 1e-6]


def flips():
    dg = bpy.context.evaluated_depsgraph_get()
    ev = body.evaluated_get(dg); me = ev.to_mesh()
    rot = {}
    for b in rig.pose.bones:
        rot[b.name] = (rig.matrix_world.to_3x3() @ b.matrix.to_3x3() @ rig.data.bones[b.name].matrix_local.to_3x3().inverted())
    n = 0
    for k, (vs, n0, bone) in enumerate(POLYS):
        a, b, c = (me.vertices[i].co for i in vs[:3])
        nn = (b - a).cross(c - a)
        if nn.length < 1e-9: continue
        if bone in rot and nn.normalized().dot(rot[bone] @ n0) < 0: n += 1
    ev.to_mesh_clear()
    return n


res = {}
for clip in os.environ.get('CLIPS', 'MenuIdle,Select,Idle,Run,Flip').split(','):
    act = bpy.data.actions[clip]; rig.animation_data.action = act
    if hasattr(rig.animation_data, 'action_slot') and act.slots: rig.animation_data.action_slot = act.slots[0]
    n = int(act.get('frames', 16)); fl = []
    for f in range(n):
        sc.frame_set(f); fl.append(flips())
    for view, pitch in VIEWS.items():
        pt = math.radians(pitch); c = Vector((0, 0, 1.0)); d = 8
        cam.location = c + Vector((0, -math.cos(pt) * d, math.sin(pt) * d)); cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()
        vd = os.path.join(OUT, clip, view); os.makedirs(vd, exist_ok=True)
        for f in range(n):
            sc.frame_set(f); sc.render.filepath = os.path.join(vd, f'{f:03d}.png'); bpy.ops.render.render(write_still=True)
    res[clip] = {'frames': n, 'normal_flips': fl}
    print('SHAPE', clip, 'max normal flips', max(fl))
json.dump(res, open(os.path.join(OUT, 'flips.json'), 'w'))
