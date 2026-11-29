# Frame-by-frame review renders for the v6 clips (every frame, not a sample).
#   CLIPS=Run,Idle blender -b HourglassMage_rigged_v6.blend -P render_review.py -- <out_dir>
# Per clip writes <out_dir>/<clip>/:
#   <view>/NNN.png         every frame, 256 px, views front / side / threequarter
#   motion.json            per frame: world positions of pelvis, glass centre, glass top, hands, feet; glass tilt;
#                          and the smallest distance between the clock arm (left arm) and the glass/collar
# The sheets, GIFs and arc plots are assembled outside Blender (tools/anim_review.py).
import bpy, sys, os, math, json
import numpy as np
from mathutils import Vector, kdtree

OUT = sys.argv[sys.argv.index('--') + 1]
sc = bpy.context.scene
rig = bpy.data.objects['HourglassRig']
body = bpy.data.objects['HourglassMage']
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
sc.render.resolution_x = sc.render.resolution_y = 256
sc.render.film_transparent = False
VIEWS = {'front': (0, 5), 'side': (90, 5), 'threequarter': (-35, 20)}


def place(view):
    yaw, pitch = (math.radians(x) for x in VIEWS[view]); c = Vector((0, 0, 1.05)); d = 8
    cam.location = c + Vector((math.sin(yaw) * math.cos(pitch) * d, -math.cos(yaw) * math.cos(pitch) * d, math.sin(pitch) * d))
    cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler()


gi = {g.index: g.name for g in body.vertex_groups}
def dominant(v): return gi[max(v.groups, key=lambda g: g.weight).group] if len(v.groups) else None
DOM = [dominant(v) for v in body.data.vertices]
ARM = [i for i, d in enumerate(DOM) if d in ('UpperArm.L', 'LowerArm.L', 'Hand.L', 'UpperArm.R', 'LowerArm.R', 'Hand.R')]
ARM_SIDE = {i: DOM[i][-1] for i in ARM}
GLASS = [i for i, d in enumerate(DOM) if d in ('Head', 'Neck')]
HEAD = [i for i, d in enumerate(DOM) if d == 'Head']
BODY = [i for i, d in enumerate(DOM) if d != 'Head']   # collar, shoulders, arms, everything else
shoulder = rig.data.bones['UpperArm.L'].head_local


def clearance():
    dg = bpy.context.evaluated_depsgraph_get()
    ev = body.evaluated_get(dg); me = ev.to_mesh()
    co = [body.matrix_world @ me.vertices[i].co for i in range(len(me.vertices))]
    ev.to_mesh_clear()
    kd = kdtree.KDTree(len(GLASS))
    for k, i in enumerate(GLASS): kd.insert(co[i], k)
    kd.balance()
    sw = {k: rig.matrix_world @ rig.pose.bones[f'UpperArm.{k}'].head for k in ('L', 'R')}
    best = 9.0
    for i in ARM:
        if (co[i] - sw[ARM_SIDE[i]]).length < 0.16: continue     # the shoulder itself (sleeve top meets the collar there)
        best = min(best, kd.find(co[i])[2])
    return best


def glass_clearance():
    """Smallest distance between the glass (Head) and the rest of the body (collar included). At rest the glass sits
    in the collar (about 0); during the flip it must stay above 0 once it has popped out."""
    dg = bpy.context.evaluated_depsgraph_get()
    ev = body.evaluated_get(dg); me = ev.to_mesh()
    co = [body.matrix_world @ me.vertices[i].co for i in range(len(me.vertices))]
    ev.to_mesh_clear()
    kd = kdtree.KDTree(len(BODY))
    for k, i in enumerate(BODY): kd.insert(co[i], k)
    kd.balance()
    return min(kd.find(co[i])[2] for i in HEAD)


HN = set(i for i, d in enumerate(DOM) if d == 'Head')   # edges of the glass (the collar meets the sleeves, which bend)
EDGES = [tuple(e.vertices) for e in body.data.edges if e.vertices[0] in HN or e.vertices[1] in HN]
REST = [(body.data.vertices[a].co - body.data.vertices[b].co).length for a, b in EDGES]


def glass_stretch():
    """Longest edge touching the glass, relative to its rest length (1.0 = rigid)."""
    dg = bpy.context.evaluated_depsgraph_get()
    ev = body.evaluated_get(dg); me = ev.to_mesh()
    worst = 0.0
    for (a, b), r in zip(EDGES, REST):
        if r < 1e-5: continue
        worst = max(worst, (me.vertices[a].co - me.vertices[b].co).length / r)
    ev.to_mesh_clear()
    return worst


def W(bone, tail=False):
    pb = rig.pose.bones[bone]
    return list(rig.matrix_world @ (pb.tail if tail else pb.head))


ONLY = os.environ.get('CLIPS', 'Idle,Run,Flip,MenuIdle,Select').split(',')
CHECK_ARM = set(os.environ.get('CLEARANCE', 'MenuIdle,Select').split(','))
CHECK_GLASS = {'Flip', 'Select'}
for name in ONLY:
    act = bpy.data.actions[name]
    rig.animation_data.action = act
    if hasattr(rig.animation_data, 'action_slot') and act.slots: rig.animation_data.action_slot = act.slots[0]
    n = int(act.get('frames', 16)); d = os.path.join(OUT, name)
    motion = []
    for f in range(n):
        sc.frame_set(f)
        hb = rig.pose.bones['Head']
        up = (rig.matrix_world.to_3x3() @ (hb.tail - hb.head)).normalized()
        motion.append({
            'f': f, 'pelvis': W('Pelvis'), 'glass': W('Head'), 'glass_top': W('Head', True),
            'hand_l': W('Hand.L', True), 'hand_r': W('Hand.R', True), 'foot_l': W('Foot.L', True), 'foot_r': W('Foot.R', True),
            'glass_tilt_side': math.degrees(math.atan2(up.x, up.z)), 'glass_tilt_fwd': math.degrees(math.atan2(-up.y, up.z)),
            'arm_clearance': clearance() if name in CHECK_ARM else None,
            'glass_clearance': glass_clearance() if name in CHECK_GLASS else None,
            'glass_stretch': glass_stretch() if name in CHECK_GLASS else None,
        })
    for view in VIEWS:
        place(view); vd = os.path.join(d, view); os.makedirs(vd, exist_ok=True)
        for f in range(n):
            sc.frame_set(f); sc.render.filepath = os.path.join(vd, f'{f:03d}.png'); bpy.ops.render.render(write_still=True)
    json.dump({'clip': name, 'frames': n, 'loop': bool(act.get('loop', True)), 'motion': motion}, open(os.path.join(d, 'motion.json'), 'w'), indent=1)
    print('REVIEW', name, n, 'min arm clearance', min((m['arm_clearance'] for m in motion if m['arm_clearance'] is not None), default=None))
    if name in CHECK_GLASS:
        print('GLASS', name, 'clearance', [round(m['glass_clearance'], 3) for m in motion])
        print('GLASS', name, 'max edge stretch', round(max(m['glass_stretch'] for m in motion), 4))
