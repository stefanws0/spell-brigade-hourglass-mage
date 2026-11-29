# Arm ranges of a rigged character's clips in world terms (character faces -Y, +X is its left).
#   blender -b HourglassMage_rigged_v6.blend -P arm_metrics.py -- <out.json> [Run,Idle]
#   blender -b -P arm_metrics.py -- <out.json> Move,Idle --glb <rigged.glb>       (a game character, local only)
# Per clip and arm: swing fwd/back (upper arm angle in the side plane, + = forward of straight down),
# abduction (upper arm angle out to the side in the front plane), elbow flex (angle between upper arm and forearm),
# the phase where the arm is furthest forward (fraction of the cycle) and the forearm's lag behind the upper arm.
import bpy, sys, json, math
import numpy as np

argv = sys.argv[sys.argv.index('--') + 1:]
OUT = argv[0]
CLIPS = argv[1].split(',') if len(argv) > 1 and not argv[1].startswith('--') else ['Run', 'Idle']
GLB = argv[argv.index('--glb') + 1] if '--glb' in argv else None
if GLB:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=GLB)
    rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    NAMES = {'up': 'ArmUpper.{}', 'lo': 'ArmLower.{}', 'thigh': 'LegUpper.{}'}
    def action(n): return next(a for a in bpy.data.actions if a.name.split('|')[-1].lower().startswith(n.lower()))
else:
    rig = bpy.data.objects['HourglassRig']
    NAMES = {'up': 'UpperArm.{}', 'lo': 'LowerArm.{}', 'thigh': 'Thigh.{}'}
    def action(n): return bpy.data.actions[n]
sc = bpy.context.scene
W = rig.matrix_world
res = {}
for clip in CLIPS:
    act = action(clip)
    rig.animation_data_create(); rig.animation_data.action = act
    if hasattr(rig.animation_data, 'action_slot') and act.slots: rig.animation_data.action_slot = act.slots[0]
    f0, f1 = act.frame_range
    n = int(act.get('frames', 0)) or int(round(f1 - f0))
    S = {s: {'fwd': [], 'abd': [], 'flex': [], 'thigh': []} for s in ('L', 'R')}
    for i in range(n):
        fr = f0 + i * (f1 - f0) / n if GLB else i
        sc.frame_set(int(fr), subframe=fr - int(fr))
        for s in ('L', 'R'):
            pb = rig.pose.bones
            up, lo, th = pb[NAMES['up'].format(s)], pb[NAMES['lo'].format(s)], pb[NAMES['thigh'].format(s)]
            u = (W.to_3x3() @ (up.tail - up.head)).normalized()
            l = (W.to_3x3() @ (lo.tail - lo.head)).normalized()
            t = (W.to_3x3() @ (th.tail - th.head)).normalized()
            S[s]['fwd'].append(math.degrees(math.atan2(-u.y, -u.z)))           # forward swing of the upper arm
            S[s]['abd'].append(math.degrees(math.atan2(abs(u.x), -u.z)))       # out to the side
            S[s]['flex'].append(math.degrees(math.acos(max(-1, min(1, u.dot(l))))))
            S[s]['thigh'].append(math.degrees(math.atan2(-t.y, -t.z)))
    out = {}
    for s in ('L', 'R'):
        fw, ab, fl, th = (np.array(S[s][k]) for k in ('fwd', 'abd', 'flex', 'thigh'))
        # phase of the arm's forward swing against the OPPOSITE leg (a natural run swings them together)
        opp = np.array(S['R' if s == 'L' else 'L']['thigh'])
        c = [float(np.dot(np.roll(fw - fw.mean(), k), opp - opp.mean())) for k in range(n)]
        k = int(np.argmax(c)); lag_opp = (k if k <= n // 2 else k - n) / n
        flc = fl - fl.mean()
        c2 = [float(np.dot(np.roll(fw - fw.mean(), k), flc)) for k in range(n)]
        k2 = int(np.argmax(np.abs(c2))); lag_fore = (k2 if k2 <= n // 2 else k2 - n) / n
        out[s] = {'swing_fwd': [round(float(fw.min()), 1), round(float(fw.max()), 1)], 'swing_arc': round(float(fw.max() - fw.min()), 1),
                  'abduction': [round(float(ab.min()), 1), round(float(ab.max()), 1)],
                  'elbow_flex': [round(float(fl.min()), 1), round(float(fl.max()), 1)],
                  'arm_vs_opposite_leg_lag': round(lag_opp, 3), 'forearm_lag': round(lag_fore, 3), 'frames': n}
    res[clip] = out
    print('ARMMETRIC', clip, json.dumps(out))
json.dump(res, open(OUT, 'w'), indent=1)
