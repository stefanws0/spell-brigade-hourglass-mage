# Any Horatio skin, after rigging: a lower-armed MenuIdle (and Select) for the skins. Horatio's own select-screen idle throws both
# arms up like clock hands with the elbows ~25 cm above the shoulders; on the skins' wide coats that stretches the
# sleeve and the coat panel beside it into a wedge. This keeps the clip (forearm, hand and body motion as they are)
# and only soft-clamps each upper arm's elevation so the elbow stays below shoulder height; the forearm keeps
# FOREARM_KEEP of its own world direction, so the hands still swing up like clock hands from the lowered elbows.
#   blender -b <rigged.blend> -P menuidle_lower.py -- <out.blend> [max_elevation_deg=-12] [knee_deg=-35] [forearm_keep=0.7]
# Then export_hga.py on <out.blend> (the mesh and weights are untouched, so the .hgm stays as it is).
import bpy, sys, math
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index('--') + 1:]
OUT = argv[0]
LIM = math.radians(float(argv[1]) if len(argv) > 1 else -12.0)   # highest the upper arm may point (0 = horizontal)
E0 = math.radians(float(argv[2]) if len(argv) > 2 else -35.0)    # below this the clip is left exactly as it was
FOREARM_KEEP = float(argv[3]) if len(argv) > 3 else 0.7            # 1 = forearm keeps its world direction, 0 = follows

rig = bpy.data.objects['HourglassRig']
sc = bpy.context.scene


def clamp(e):
    """Elevation in, elevation out: identity below E0, then eases towards LIM and never passes it."""
    if e <= E0: return e
    k = LIM - E0
    return E0 + k * math.tanh((e - E0) / k)


def fcurves(act, path):
    out = {}
    for layer in act.layers:
        for strip in layer.strips:
            for cb in strip.channelbags:
                for fc in cb.fcurves:
                    if fc.data_path == path: out[fc.array_index] = fc
    return out


def lower(act):
    rig.animation_data.action = act
    if hasattr(rig.animation_data, 'action_slot') and act.slots: rig.animation_data.action_slot = act.slots[0]
    keys = sorted({int(round(kp.co[0])) for fc in fcurves(act, 'pose.bones["UpperArm.L"].rotation_quaternion').values() for kp in fc.keyframe_points})
    new = {s: {} for s in 'LR'}
    new_lo = {s: {} for s in 'LR'}
    worst = {s: 0.0 for s in 'LR'}
    for f in keys:
        sc.frame_set(f)
        for s in 'LR':
            pb = rig.pose.bones[f'UpperArm.{s}']
            M = pb.matrix.copy()
            d = (pb.tail - pb.head).normalized()
            e = math.asin(max(-1.0, min(1.0, d.z)))
            e2 = clamp(e)
            lo = rig.pose.bones[f'LowerArm.{s}']
            q = pb.rotation_quaternion.copy(); ql = lo.rotation_quaternion.copy()
            if e2 < e - 1e-5:
                axis = d.cross(Vector((0, 0, 1)))
                if axis.length > 1e-6:
                    R = Matrix.Rotation(-(e - e2), 4, axis.normalized())
                    head = M.to_translation()
                    M2 = Matrix.Translation(head) @ R @ Matrix.Translation(-head) @ M
                    pb.matrix = M2
                    bpy.context.view_layer.update()
                    q = pb.rotation_quaternion.copy()
                    # undo FOREARM_KEEP of the turn on the forearm, about its (new) elbow
                    elbow = lo.matrix.to_translation()
                    Rb = Matrix.Rotation((e - e2) * FOREARM_KEEP, 4, axis.normalized())
                    lo.matrix = Matrix.Translation(elbow) @ Rb @ Matrix.Translation(-elbow) @ lo.matrix
                    bpy.context.view_layer.update()
                    ql = lo.rotation_quaternion.copy()
                    worst[s] = max(worst[s], math.degrees(e - e2))
            new[s][f] = q; new_lo[s][f] = ql
    for s, bone, table in [(s, b, t) for s in 'LR' for b, t in (('UpperArm', new), ('LowerArm', new_lo))]:
        fcs = fcurves(act, f'pose.bones["{bone}.{s}"].rotation_quaternion')
        prev = None
        for f in keys:
            q = table[s][f]
            if prev is not None and q.dot(prev) < 0: q = -q
            prev = q
            for i in range(4):
                for kp in fcs[i].keyframe_points:
                    if int(round(kp.co[0])) == f:
                        kp.co[1] = q[i]; kp.handle_left[1] = q[i]; kp.handle_right[1] = q[i]
        for fc in fcs.values(): fc.update()
    for s in 'LR': print(act.name.upper(), s, 'most lowered by', round(worst[s], 1), 'deg')
    worst = {s_: 9.0 for s_ in 'LR'}
    for f in range(int(act['frames'])):
        sc.frame_set(f)
        for s_ in 'LR':
            u = rig.pose.bones['UpperArm.' + s_]; worst[s_] = min(worst[s_], u.head.z - u.tail.z)
    print('ELBOW', act.name, {k: round(v * 100, 1) for k, v in worst.items()}, 'cm below the shoulder at the highest')


# the Select one-shot (played when the skin is picked) raises the left arm the same way
for name in ('MenuIdle', 'Select'): lower(bpy.data.actions[name])
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('SAVED', OUT)
