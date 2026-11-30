# Pocket Watch, after the clips are in (0.8.12): Horatio's Run on the Pocket Watch read stiff, upright and with the
# hands floating palm-up in front (his arms were reposed onto Horatio's arm direction, which on this wide coat holds
# the hands out in front). This keeps the Run's legs, hips and timing (it must stay 16 frames: the game syncs it to
# Eugenie's Move clip) and redoes the top half on its rhythm:
#   - each arm swings from the shoulder against the opposite leg (forward when that leg is back), elbow bent ~60 deg,
#     the swing reaching ARM_SWING degrees either way;
#   - the palms turn in towards the body (the gloves rest palm-up);
#   - the chest leans a little further forward;
#   - the watch head rides the body and lags its bob by a few frames, with a small settle (no tilt to the side).
#   blender -b <rigged.blend> -P run_tune.py -- <out.blend> [swing elbow lean out palm]
# 0.8.12 also used for the Candle and the Cuckoo (their runs held one arm stiff in front and the other glove up
# behind the shoulder).
import bpy, sys, math
from mathutils import Matrix, Vector

_a = sys.argv[sys.argv.index('--') + 1:]
OUT = _a[0]
# per skin: arm swing, elbow bend, extra chest lean, how far out from the body the arm hangs, palm turn (degrees)
ARM_SWING, ELBOW, LEAN, OUT_DEG, PALM = [float(x) for x in _a[1:6]] if len(_a) >= 6 else (23.0, 62.0, 5.0, 14.0, 70.0)

rig = bpy.data.objects['HourglassRig']; sc = bpy.context.scene
act = bpy.data.actions['Run']; rig.animation_data.action = act
if act.slots: rig.animation_data.action_slot = act.slots[0]
N = int(act['frames'])


def fcurves(path):
    out = {}
    for layer in act.layers:
        for strip in layer.strips:
            for cb in strip.channelbags:
                for fc in cb.fcurves:
                    if fc.data_path == path: out[fc.array_index] = fc
    return out


def aim(pb, d):
    M = pb.matrix.copy(); cur = (pb.tail - pb.head).normalized()
    q = cur.rotation_difference(d.normalized()); h = M.to_translation()
    pb.matrix = Matrix.Translation(h) @ q.to_matrix().to_4x4() @ Matrix.Translation(-h) @ M
    bpy.context.view_layer.update()


def turn(pb, axis, deg):
    M = pb.matrix.copy(); h = M.to_translation()
    pb.matrix = Matrix.Translation(h) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-h) @ M
    bpy.context.view_layer.update()


# how far forward each thigh points, per frame (drives the opposite arm)
fwd = {'L': [], 'R': []}; hip_z = []
for f in range(N):
    sc.frame_set(f)
    for s in 'LR':
        t = rig.pose.bones[f'Thigh.{s}']; d = (t.tail - t.head).normalized()
        fwd[s].append(-d.y)                                   # the character faces -Y
    hip_z.append(rig.pose.bones['Pelvis'].head.z)
norm = {s: max(abs(min(v)), abs(max(v)), 1e-6) for s, v in fwd.items()}
zmid = (max(hip_z) + min(hip_z)) / 2; zamp = max((max(hip_z) - min(hip_z)) / 2, 1e-6)

keys = list(range(N + 1))
new = {}
for f in keys:
    sc.frame_set(f % N)
    turn(rig.pose.bones['Chest'], 'X', LEAN)
    # the head lags the hips' bob by 3 frames and nods with it a little (settles at each landing)
    lag = (hip_z[(f - 3) % N] - zmid) / zamp
    turn(rig.pose.bones['Head'], 'X', -3.0 * lag)
    for s, o, sg in (('L', 'R', 1), ('R', 'L', -1)):
        k = fwd[o][f % N] / norm[o]                           # +1 = the opposite leg forward -> this arm back
        sw = -ARM_SWING * k
        ua, la = rig.pose.bones[f'UpperArm.{s}'], rig.pose.bones[f'LowerArm.{s}']
        down = Vector((math.sin(math.radians(OUT_DEG)) * sg, 0, -math.cos(math.radians(OUT_DEG))))
        aim(ua, Matrix.Rotation(math.radians(sw), 3, 'X') @ down)          # +X turns the arm forward (towards -Y)
        aim(la, Matrix.Rotation(math.radians(sw - ELBOW), 3, "X") @ down)       # the forearm bends forward
        hb = rig.pose.bones[f'Hand.{s}']                      # palms in towards the body, not up (the gloves' rest)
        ax = (hb.tail - hb.head).normalized()
        M = hb.matrix.copy(); h = M.to_translation()
        hb.matrix = Matrix.Translation(h) @ Matrix.Rotation(math.radians(-sg * PALM), 4, ax) @ Matrix.Translation(-h) @ M
        bpy.context.view_layer.update()
    for n in ('Chest', 'Head', 'UpperArm.L', 'LowerArm.L', 'Hand.L', 'UpperArm.R', 'LowerArm.R', 'Hand.R'):
        new[(n, f)] = rig.pose.bones[n].rotation_quaternion.copy()

for n in ('Chest', 'Head', 'UpperArm.L', 'LowerArm.L', 'Hand.L', 'UpperArm.R', 'LowerArm.R', 'Hand.R'):
    fcs = fcurves(f'pose.bones["{n}"].rotation_quaternion'); prev = None
    for f in keys:
        q = new[(n, f)]
        if prev is not None and q.dot(prev) < 0: q = -q
        prev = q
        for i in range(4):
            for kp in fcs[i].keyframe_points:
                if int(round(kp.co[0])) == f: kp.co[1] = q[i]; kp.handle_left[1] = q[i]; kp.handle_right[1] = q[i]
    for fc in fcs.values(): fc.update()
print('RUN tuned', N, 'frames; arm swing', ARM_SWING, 'elbow', ELBOW, 'lean', LEAN)

# 0.8.12 review: an Idle pass (palms in, forearms hanging) was tried and dropped: the glove's long axis is not the
# hand bone's, so turning the hand twisted the glove instead of relaxing it. The Idle stays Horatio's.
bpy.ops.wm.save_as_mainfile(filepath=OUT)
