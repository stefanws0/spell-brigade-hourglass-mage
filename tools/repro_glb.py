# Rebuild what the mod does in Unity as a glTF: Eugenie's skeleton, bind poses (IBMs) and game clips from
# Eugenie_rigged.glb, with the hourglass mesh from an HGM file skinned onto it exactly as ModelAssets does.
# python repro_glb.py <Eugenie_rigged.glb> <HourglassMage.hgm> <out.glb> [texture.png]
import sys, json, struct, numpy as np
src, hgm, out = sys.argv[1:4]; tex = sys.argv[4] if len(sys.argv) > 4 else None
b = open(src, 'rb').read(); jl = struct.unpack('<I', b[12:16])[0]; g = json.loads(b[20:20 + jl])
bl = struct.unpack('<I', b[20 + jl:24 + jl])[0]; bin_ = bytearray(b[28 + jl:28 + jl + bl])
d = open(hgm, 'rb').read(); nv, ni, nb = struct.unpack_from('<3i', d, 8); o = 20; names = []
for i in range(nb):
    l = struct.unpack_from('<i', d, o)[0]; names.append(d[o + 4:o + 4 + l].decode()); o += 4 + l
V = np.frombuffer(d, dtype=np.dtype([('p', '<f4', 3), ('n', '<f4', 3), ('uv', '<f4', 2), ('b', '<i4', 4), ('w', '<f4', 4)]), count=nv, offset=o)
idx = np.frombuffer(d, '<i4', ni, o + nv * 64).reshape(-1, 3)
# Blender -> glTF (x, z, -y); winding stays (glTF is right-handed like Blender)
P = np.stack([V['p'][:, 0], V['p'][:, 2], -V['p'][:, 1]], 1).astype(np.float32)
N = np.stack([V['n'][:, 0], V['n'][:, 2], -V['n'][:, 1]], 1).astype(np.float32)
UV = np.stack([V['uv'][:, 0], 1 - V['uv'][:, 1]], 1).astype(np.float32)
skin = g['skins'][0]; jn = [g['nodes'][j]['name'] for j in skin['joints']]
remap = np.array([jn.index(n) for n in names])
J = np.where(V['b'] >= 0, remap[np.maximum(V['b'], 0)], 0).astype(np.uint16); W = V['w'].astype(np.float32)
def add(arr, typ, comp=5126, minmax=False):
    global bin_
    while len(bin_) % 4: bin_.append(0)
    g['bufferViews'].append({'buffer': 0, 'byteOffset': len(bin_), 'byteLength': arr.nbytes}); bin_ += arr.tobytes()
    a = {'bufferView': len(g['bufferViews']) - 1, 'componentType': comp, 'count': int(arr.shape[0]), 'type': typ}
    if minmax: a['min'] = arr.min(0).tolist(); a['max'] = arr.max(0).tolist()
    g['accessors'].append(a); return len(g['accessors']) - 1
prim = {'attributes': {'POSITION': add(P, 'VEC3', minmax=True), 'NORMAL': add(N, 'VEC3'), 'TEXCOORD_0': add(UV, 'VEC2'),
                       'JOINTS_0': add(J, 'VEC4', 5123), 'WEIGHTS_0': add(W, 'VEC4')},
        'indices': add(idx.astype(np.uint32).reshape(-1), 'SCALAR', 5125), 'material': 0}
g['meshes'].append({'name': 'HourglassMage_unity', 'primitives': [prim]})
mi = len(g['meshes']) - 1
for n in g['nodes']:
    if 'mesh' in n: n['mesh'] = mi   # replace Eugenie's body with ours (same node, same skin)
if tex:
    png = open(tex, 'rb').read()
    while len(bin_) % 4: bin_.append(0)
    g['bufferViews'].append({'buffer': 0, 'byteOffset': len(bin_), 'byteLength': len(png)}); bin_ += png
    g['images'] = [{'mimeType': 'image/png', 'bufferView': len(g['bufferViews']) - 1}]
while len(bin_) % 4: bin_.append(0)
g['buffers'] = [{'byteLength': len(bin_)}]
js = json.dumps(g, separators=(',', ':')).encode(); js += b' ' * ((4 - len(js) % 4) % 4)
open(out, 'wb').write(struct.pack('<III', 0x46546C67, 2, 28 + len(js) + len(bin_)) + struct.pack('<II', len(js), 0x4E4F534A) + js + struct.pack('<II', len(bin_), 0x004E4942) + bytes(bin_))
print('wrote', out, 'meshes now', len(g['meshes']))
