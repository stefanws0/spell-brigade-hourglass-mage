# Pocket Watch, after menuidle_lower.py (0.8.6): Horatio's clock-hand idle starts and ends with the hands up beside
# the head; the lowering took that away. Around the loop seam this brings it back by bending the elbows rather than
# raising the shoulders: the upper arm points out at a moderate ELEV (still below the shoulder), the forearm stands
# up beside the watch rim, so the hand sits at the side of the head with a gap. Frame 0 and the loop's last key get
# the same pose, so the loop stays seamless.
#   blender -b <rigged.blend> -P menuidle_handup.py -- <out.blend> [elev_deg=-12] [frames=26]
import bpy, sys, math
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index('--') + 1:]
OUT = argv[0]
ELEV = math.radians(float(argv[1]) if len(argv) > 1 else -12.0)
SPAN = float(argv[2]) if len(argv) > 2 else 26.0

rig = bpy.data.objects['HourglassRig']; sc = bpy.context.scene
act = bpy.data.actions['MenuIdle']
rig.animation_data.action = act
if hasattr(rig.animation_data, 'action_slot') and act.slots: rig.animation_data.action_slot = act.slots[0]
N = int(act['frames'])


def fcurves(path):
    out = {}
    for layer in act.layers:
        for strip in layer.strips:
            for cb in strip.channelbags:
                for fc in cb.fcurves:
                    if fc.data_path == path: out[fc.array_index] = fc
    return out


def smooth(x):
    x = min(max(x, 0.0), 1.0); return x * x * (3 - 2 * x)


def turn(pb, new_dir, k):
    """Turn a pose bone about its head towards new_dir by share k (armature space)."""
    M = pb.matrix.copy(); cur = (pb.tail - pb.head).normalized()
    want = cur.lerp(new_dir.normalized(), k).normalized()
    q = cur.rotation_difference(want)
    h = M.to_translation()
    pb.matrix = Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ M
    bpy.context.view_layer.update()


keys = sorted({int(round(kp.co[0])) for fc in fcurves('pose.bones["UpperArm.L"].rotation_quaternion').values() for kp in fc.keyframe_points})
new = {}
for f in keys:
    w = 1.0 - smooth(min(f, N - f) / SPAN)                        # 1 at the seam (0 and N), 0 a SPAN of frames away
    sc.frame_set(f % N)                                             # the last key takes frame 0's pose exactly
    for s, sg in (('L', 1), ('R', -1)):
        ua, la = rig.pose.bones[f'UpperArm.{s}'], rig.pose.bones[f'LowerArm.{s}']
        if w > 1e-4:
            d = (ua.tail - ua.head); hz = Vector((d.x, d.y, 0)).normalized()
            turn(ua, hz * math.cos(ELEV) + Vector((0, 0, math.sin(ELEV))), w)
            turn(la, Vector((sg * 0.35, -0.10, 1.0)), w)              # forearm up beside the rim, leaning out
        new[(s, 'UpperArm', f)] = ua.rotation_quaternion.copy()
        new[(s, 'LowerArm', f)] = la.rotation_quaternion.copy()
for (s, bone) in [(s, b) for s in 'LR' for b in ('UpperArm', 'LowerArm')]:
    fcs = fcurves(f'pose.bones["{bone}.{s}"].rotation_quaternion'); prev = None
    for f in keys:
        q = new[(s, bone, f)]
        if prev is not None and q.dot(prev) < 0: q = -q
        prev = q
        for i in range(4):
            for kp in fcs[i].keyframe_points:
                if int(round(kp.co[0])) == f: kp.co[1] = q[i]; kp.handle_left[1] = q[i]; kp.handle_right[1] = q[i]
    for fc in fcs.values(): fc.update()
worst = {s: 9.0 for s in 'LR'}
for f in range(N):
    sc.frame_set(f)
    for s in 'LR':
        u = rig.pose.bones['UpperArm.' + s]; worst[s] = min(worst[s], u.head.z - u.tail.z)
sc.frame_set(0); w0 = {s: tuple(round(c, 3) for c in rig.pose.bones['Hand.' + s].head) for s in 'LR'}
print('HANDUP wrists at frame 0', w0, 'ELBOW', {k: round(v * 100, 1) for k, v in worst.items()}, 'cm below the shoulder at the highest')
bpy.ops.wm.save_as_mainfile(filepath=OUT)
