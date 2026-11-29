# 0.7.7: closes the gap under the glass's base ring in the Select twirl, on top of the 0.6.3 rig (byte-identical to
# what 0.6.3/0.7.4 ship). Run on HourglassMage_rigged_v6_063.blend, then export with export_hgm.py / export_hga.py:
#   blender -b HourglassMage_rigged_v6_063.blend -P add_neck_plug.py -- <out.blend>
# 1. A neck plug: a closed, slightly tapered tube in the scarf's colour from inside the chest (Chest) up into the base
#    plate (Neck), so the body never shows a see-through gap below the ring. Its top sits 3 cm inside the plate, so the
#    glass's 4-degree rocking and the head spring never uncover it.
# 2. Select: the twirl's 7 cm lift moves from the Head bone to the Neck bone (Head keeps its spin and wobble). The
#    Neck carries the glass (Head is its child) and the plug's top, so the plug stretches with the lift and no gap
#    opens. Flip (the gameplay twirl) is left as it was: there the glass lifts off on purpose.
import bpy, bmesh, sys, math
import numpy as np
from mathutils import Vector

OUT = sys.argv[sys.argv.index('--') + 1]
rig = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
body = bpy.data.objects['HourglassMage']
assert body.matrix_world.is_identity or True
Minv = body.matrix_world.inverted()
neck = rig.data.bones['Neck']
hx, hy = (rig.matrix_world @ neck.head_local).xy
gnames = [g.name for g in body.vertex_groups]
gi = {n: i for i, n in enumerate(gnames)}

# ---- the scarf's colour: the purple-most texel among the chest's top vertices ----
img = next(n.image for n in body.data.materials[0].node_tree.nodes if n.type == 'TEX_IMAGE' and n.image)
W_, H_ = img.size
px = np.array(img.pixels[:], dtype=np.float32).reshape(H_, W_, 4)
uvl = body.data.uv_layers.active.data
best = None
for poly in body.data.polygons:
    for li in poly.loop_indices:
        v = body.data.vertices[body.data.loops[li].vertex_index]
        co = body.matrix_world @ v.co
        if not (0.98 < co.z < 1.06 and co.y < hy - 0.1): continue          # front, just under the ring
        if not any(g.group == gi['Chest'] and g.weight > 0.5 for g in v.groups): continue
        u, w = uvl[li].uv
        r, g, b, _ = px[min(H_ - 1, int(w * H_)), min(W_ - 1, int(u * W_))]
        score = (b - g) + (r - g) - abs(r - b) - 0.6 * max(0, r + g + b - 1.2)  # purple, not bright
        if best is None or score > best[0]: best = (score, (u, w), (r, g, b))
UV = best[1]
print('NECK PLUG colour', tuple(round(float(c), 3) for c in best[2]), 'uv', tuple(round(c, 4) for c in UV))

# ---- the plug ----
SEG = 20
CX, CY = hx, hy - 0.06          # pulled forward a little so the tube stays inside the coat's back
RINGS = [(0.96, 0.15, 'Chest'), (1.03, 0.18, 'Chest'), (1.075, 0.185, 'Neck'), (1.11, 0.18, 'Neck')]
bm = bmesh.new(); bm.from_mesh(body.data)
dl = bm.verts.layers.deform.verify()
uvb = bm.loops.layers.uv.active
rings = []
for z, r, grp in RINGS:
    ring = []
    for k in range(SEG):
        a = 2 * math.pi * k / SEG
        v = bm.verts.new(Minv @ Vector((CX + r * math.cos(a), CY + r * math.sin(a), z)))
        v[dl][gi[grp]] = 1.0
        ring.append(v)
    rings.append(ring)
caps = []
for (z, _, grp), ring in ((RINGS[0], rings[0]), (RINGS[-1], rings[-1])):
    c = bm.verts.new(Minv @ Vector((CX, CY, z))); c[dl][gi[grp]] = 1.0; caps.append(c)
faces = []
for i in range(len(rings) - 1):
    lo, hi = rings[i], rings[i + 1]
    for k in range(SEG):
        k2 = (k + 1) % SEG
        faces.append(bm.faces.new((lo[k], lo[k2], hi[k2], hi[k])))
for k in range(SEG):
    k2 = (k + 1) % SEG
    faces.append(bm.faces.new((caps[0], rings[0][k2], rings[0][k])))      # bottom cap, facing down
    faces.append(bm.faces.new((caps[1], rings[-1][k], rings[-1][k2])))    # top cap, facing up
bmesh.ops.recalc_face_normals(bm, faces=faces)
for f in faces:
    f.smooth = True; f.material_index = 0
    for l in f.loops: l[uvb].uv = UV
bm.to_mesh(body.data); bm.free(); body.data.update()
print('NECK PLUG added', len(faces), 'faces at', (round(CX, 3), round(CY, 3)))

# ---- Select: the lift goes to the Neck ----
def fcurves(act):
    if getattr(act, 'layers', None) and len(act.layers):
        return [fc for st in act.layers[0].strips for cb in st.channelbags for fc in cb.fcurves]
    return list(act.fcurves)
act = bpy.data.actions['Select']
fc = {(c.data_path, c.array_index): c for c in fcurves(act)}
HL = [fc[('pose.bones["Head"].location', i)] for i in range(3)]
NL = [fc[('pose.bones["Neck"].location', i)] for i in range(3)]
Hm = rig.data.bones['Head'].matrix_local.to_3x3(); Nm = rig.data.bones['Neck'].matrix_local.to_3x3()
NR = [fc[('pose.bones["Neck"].rotation_quaternion', i)] for i in range(4)]
assert all(abs(kp.co[1] - (1.0 if i == 0 else 0.0)) < 1e-6 for i, c in enumerate(NR) for kp in c.keyframe_points), 'Neck turns in Select'
n = len(HL[0].keyframe_points)
for j in range(n):
    h = Vector([HL[i].keyframe_points[j].co[1] for i in range(3)])
    add = Nm.inverted() @ (Hm @ h)
    for i in range(3):
        NL[i].keyframe_points[j].co[1] += add[i]; NL[i].keyframe_points[j].handle_left[1] += add[i]; NL[i].keyframe_points[j].handle_right[1] += add[i]
        HL[i].keyframe_points[j].co[1] = 0.0; HL[i].keyframe_points[j].handle_left[1] = 0.0; HL[i].keyframe_points[j].handle_right[1] = 0.0
for c in HL + NL: c.update()
print('SELECT lift moved from Head to Neck over', n, 'keys')
bpy.ops.wm.save_as_mainfile(filepath=OUT)
