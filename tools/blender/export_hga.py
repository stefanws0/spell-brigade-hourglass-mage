# Export the v6 skeleton and its clips to the mod's runtime animation format (HGA1), already in Unity space.
#   blender -b HourglassMage_rigged_v6.blend -P export_hga.py -- <out.hga>
# Unity space = C · Blender · Cᵀ with C mapping Blender (x, y, z) to Unity (-x, z, -y) (see Core/HgmMesh.cs).
# HGA1 layout (little endian):
#   "HGA1" int32 version=1, int32 boneCount
#   per bone: int32 nameLen, UTF-8 name, int32 parent (-1 = root), float32[3] restPos, float32[4] restRot (x, y, z, w),
#             float32[16] bindpose (row-major, mesh space -> bone space)
#   int32 clipCount; per clip: int32 nameLen, name, float32 fps, int32 frames, uint8 loop,
#             frames x bones x (float32[3] localPos, float32[4] localRot)
import bpy, sys, struct, numpy as np
from mathutils import Matrix
OUT = sys.argv[sys.argv.index('--') + 1]
rig = bpy.data.objects['HourglassRig']
C = np.array([[-1, 0, 0, 0], [0, 0, 1, 0], [0, -1, 0, 0], [0, 0, 0, 1]], float)
def U(m): return C @ np.array(m) @ C.T
def quat(R):
    m = Matrix([list(r) for r in R[:3, :3]]).to_quaternion(); return (m.x, m.y, m.z, m.w)
bones = list(rig.data.bones)
idx = {b.name: i for i, b in enumerate(bones)}
def locals_from(world):  # world: name -> Unity 4x4
    out = []
    for b in bones:
        w = world[b.name]
        l = np.linalg.inv(world[b.parent.name]) @ w if b.parent else w
        out.append((l[:3, 3], quat(l)))
    return out
rest = {b.name: U(b.matrix_local) for b in bones}
f = open(OUT, 'wb')
f.write(b'HGA1'); f.write(struct.pack('<ii', 1, len(bones)))
for b, (p, q) in zip(bones, locals_from(rest)):
    n = b.name.encode(); f.write(struct.pack('<i', len(n))); f.write(n)
    f.write(struct.pack('<i', idx[b.parent.name] if b.parent else -1))
    f.write(struct.pack('<3f', *p)); f.write(struct.pack('<4f', *q))
    f.write(struct.pack('<16f', *np.linalg.inv(rest[b.name]).reshape(-1)))
clips = [a for a in bpy.data.actions if a.name in ('Idle', 'Run', 'Flip', 'MenuIdle', 'Select')]
f.write(struct.pack('<i', len(clips)))
sc = bpy.context.scene
for act in clips:
    rig.animation_data.action = act
    if hasattr(rig.animation_data, 'action_slot') and act.slots: rig.animation_data.action_slot = act.slots[0]
    frames = int(act['frames']); loop = bool(act['loop'])
    n = act.name.encode(); f.write(struct.pack('<i', len(n))); f.write(n)
    f.write(struct.pack('<fiB', 30.0, frames, 1 if loop else 0))
    for fr in range(frames):
        sc.frame_set(fr)
        world = {pb.name: U(pb.matrix) for pb in rig.pose.bones}
        for p, q in locals_from(world):
            f.write(struct.pack('<3f', *p)); f.write(struct.pack('<4f', *q))
    print('CLIP', act.name, frames, loop)
f.close(); print('HGA', OUT, len(bones), 'bones')
