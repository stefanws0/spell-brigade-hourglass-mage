# Export the rigged Hourglass Mage to the mod's runtime mesh format (HGM1) + its colour map.
#   blender -b HourglassMage_rigged.blend -P export_hgm.py -- <out_dir> [mesh_object_name]
# Writes <out_dir>/HourglassMage.hgm, <out_dir>/HourglassMage.png and <out_dir>/HourglassMage_check.json.
# Coordinates stay in Blender space (Z up, right-handed); the mod converts them (Core/HgmMesh.cs).
#
# HGM1 layout (little endian):
#   "HGM1" int32 version=1, int32 vertexCount, int32 indexCount, int32 boneCount
#   boneCount x (int32 byteLen, UTF-8 name)        vertex-group names, referenced by the bone indices below
#   vertexCount x float32[3] position, float32[3] normal, float32[2] uv, int32[4] bone, float32[4] weight
#   indexCount  x int32 (triangles, Blender winding)
import bpy, sys, os, struct, json
argv = sys.argv[sys.argv.index('--') + 1:]
OUT = argv[0]; NAME = argv[1] if len(argv) > 1 else 'HourglassMage'; BASE = argv[2] if len(argv) > 2 else 'HourglassMage'
os.makedirs(OUT, exist_ok=True)
arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
body = bpy.data.objects[NAME]
arm.data.pose_position = 'REST'
me = body.data
me.calc_loop_triangles()
gnames = [g.name for g in body.vertex_groups]
M = body.matrix_world
N3 = M.to_3x3().inverted().transposed()
uvl = me.uv_layers.active.data
cn = me.corner_normals
verts, remap, idx = [], {}, []
def vweights(v):
    w = sorted(((g.group, g.weight) for g in v.groups if g.weight > 1e-5), key=lambda t: -t[1])[:4]
    s = sum(x for _, x in w) or 1.0
    w = [(i, x / s) for i, x in w] + [(-1, 0.0)] * (4 - len(w))
    return w
cache_w = {}
for tri in me.loop_triangles:
    for li in tri.loops:
        lp = me.loops[li]; vi = lp.vertex_index
        uv = tuple(round(c, 6) for c in uvl[li].uv)
        n = (N3 @ cn[li].vector).normalized()
        nk = tuple(round(c, 4) for c in n)
        key = (vi, uv, nk)
        if key not in remap:
            if vi not in cache_w: cache_w[vi] = vweights(me.vertices[vi])
            remap[key] = len(verts)
            verts.append((tuple(M @ me.vertices[vi].co), tuple(n), uv, cache_w[vi]))
        idx.append(remap[key])
bad = [k for k, (_, _, _, w) in enumerate(verts) if w[0][0] < 0]
print('HGM verts', len(verts), 'indices', len(idx), 'bones', len(gnames), 'unweighted', len(bad))
with open(os.path.join(OUT, BASE + '.hgm'), 'wb') as f:
    f.write(b'HGM1'); f.write(struct.pack('<4i', 1, len(verts), len(idx), len(gnames)))
    for g in gnames:
        b = g.encode('utf-8'); f.write(struct.pack('<i', len(b))); f.write(b)
    for p, n, uv, w in verts:
        f.write(struct.pack('<3f3f2f', *p, *n, *uv))
        f.write(struct.pack('<4i', *[i for i, _ in w])); f.write(struct.pack('<4f', *[x for _, x in w]))
    f.write(struct.pack(f'<{len(idx)}i', *idx))
# colour map (the first image texture of the body's material)
img = next(n.image for n in me.materials[0].node_tree.nodes if n.type == 'TEX_IMAGE')
img.filepath_raw = os.path.join(OUT, 'HourglassMage.png'); img.file_format = 'PNG'; img.save()
# numbers for the alignment check: bone heads (armature rest) and mesh bounds, Blender space
heads = {b.name: list(arm.matrix_world @ b.head_local) for b in arm.data.bones}
xs = [v[0] for v in verts]
json.dump({'bone_heads_blender': heads,
           'min': [min(v[0][i] for v in verts) for i in range(3)], 'max': [max(v[0][i] for v in verts) for i in range(3)],
           'groups': gnames}, open(os.path.join(OUT, BASE + '_check.json'), 'w'), indent=1)
print('HGM done', OUT)
