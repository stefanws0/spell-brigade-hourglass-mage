# Every frame of every clip of a skin, skinned the way the game does it (HGM + HGA, linear blend skinning), checked
# for stretched geometry: glove spikes, armpit bulges, sleeve wedges. Plain Python + numpy, no Blender.
#   python tools/stretch_check.py assets/HourglassMage_<Key>.hgm assets/HourglassMage_<Key>.hga [clip,clip] [--frames]
# Per clip: the worst edge stretch (posed length / rest length) over all frames, the frame and the bone it sits on,
# and how many edges pass 1.5x while growing more than GROW. --frames lists every frame's worst value.
# --box x0,x1,z0,z1[,ymax] (repeatable) checks only the edges with an end inside one of these boxes (rest pose, Blender
# axes; ymax keeps to the front), e.g. the Pocket Watch's chain: --box -0.6,-0.25,0.88,2.0,-0.12 --box -0.3,-0.05,1.6,2.0
import sys, struct
import numpy as np

GROW = 0.04      # an edge must grow by 4 cm (Unity model units) to count: small stretches near joints are normal
DT = np.dtype([('p', '<f4', 3), ('n', '<f4', 3), ('uv', '<f4', 2), ('b', '<i4', 4), ('w', '<f4', 4)])


def read_hgm(path):
    d = open(path, 'rb').read(); assert d[:4] == b'HGM1'
    _, nv, ni, nb = struct.unpack_from('<4i', d, 4); o = 20; names = []
    for _ in range(nb):
        l = struct.unpack_from('<i', d, o)[0]; names.append(d[o + 4:o + 4 + l].decode()); o += 4 + l
    V = np.frombuffer(d, DT, nv, o)
    I = np.frombuffer(d, '<i4', ni, o + nv * 64).reshape(-1, 3)
    return names, V, I


def quat_mat(q):
    x, y, z, w = q[..., 0], q[..., 1], q[..., 2], q[..., 3]
    R = np.empty(q.shape[:-1] + (3, 3))
    R[..., 0, 0] = 1 - 2 * (y * y + z * z); R[..., 0, 1] = 2 * (x * y - z * w); R[..., 0, 2] = 2 * (x * z + y * w)
    R[..., 1, 0] = 2 * (x * y + z * w); R[..., 1, 1] = 1 - 2 * (x * x + z * z); R[..., 1, 2] = 2 * (y * z - x * w)
    R[..., 2, 0] = 2 * (x * z - y * w); R[..., 2, 1] = 2 * (y * z + x * w); R[..., 2, 2] = 1 - 2 * (x * x + y * y)
    return R


def read_hga(path):
    a = open(path, 'rb').read(); assert a[:4] == b'HGA1'
    _, bc = struct.unpack_from('<ii', a, 4); o = 12; bones = []
    for _ in range(bc):
        l = struct.unpack_from('<i', a, o)[0]; name = a[o + 4:o + 4 + l].decode(); o += 4 + l
        par = struct.unpack_from('<i', a, o)[0]; o += 4 + 12 + 16
        bind = np.array(struct.unpack_from('<16f', a, o)).reshape(4, 4); o += 64
        bones.append((name, par, bind))
    n = struct.unpack_from('<i', a, o)[0]; o += 4; clips = {}
    for _ in range(n):
        l = struct.unpack_from('<i', a, o)[0]; name = a[o + 4:o + 4 + l].decode(); o += 4 + l
        fps, fr, lp = struct.unpack_from('<fiB', a, o); o += 9
        clips[name] = np.frombuffer(a, '<f4', fr * bc * 7, o).reshape(fr, bc, 7); o += fr * bc * 28
    return bones, clips


def skin_frame(bones, pose, V, remap):
    world = []
    for i, (_, par, _) in enumerate(bones):
        L = np.eye(4); L[:3, :3] = quat_mat(pose[i, 3:].astype(float)); L[:3, 3] = pose[i, :3]
        world.append(world[par] @ L if par >= 0 else L)
    S = np.stack([w @ b[2] for w, b in zip(world, bones)])[remap]
    M = np.einsum('vk,vkij->vij', V['w'], S[V['b']])
    q = V['p']; p = np.c_[-q[:, 0], q[:, 2], -q[:, 1], np.ones(len(V))]   # HGM is in Blender axes, the HGA in Unity's
    return np.einsum('vij,vj->vi', M, p)[:, :3]


def main():
    hgm, hga = sys.argv[1], sys.argv[2]
    want = sys.argv[3].split(',') if len(sys.argv) > 3 and not sys.argv[3].startswith('--') else None
    per_frame = '--frames' in sys.argv
    boxes = [tuple(map(float, sys.argv[i + 1].split(','))) for i, a in enumerate(sys.argv) if a == '--box']
    names, V, I = read_hgm(hgm); bones, clips = read_hga(hga)
    bn = [b[0] for b in bones]; remap = np.array([bn.index(n) for n in names])
    E = np.unique(np.sort(np.r_[I[:, [0, 1]], I[:, [1, 2]], I[:, [2, 0]]], 1), axis=0)
    rest = np.linalg.norm(V['p'][E[:, 0]] - V['p'][E[:, 1]], axis=1)
    ok = rest > 0.004                               # welded seams and tiny edges say nothing
    if boxes:
        x, y, z = V['p'][:, 0], V['p'][:, 1], V['p'][:, 2]
        inb = np.zeros(len(V), bool)
        for bx in boxes:
            x0, x1, z0, z1 = bx[:4]; ymax = bx[4] if len(bx) > 4 else 9.0
            inb |= (x >= x0) & (x <= x1) & (z >= z0) & (z <= z1) & (y <= ymax)
        ok &= inb[E[:, 0]] | inb[E[:, 1]]
    dom = V['b'][np.arange(len(V)), V['w'].argmax(1)]
    for cname, frames in clips.items():
        if want and cname not in want: continue
        worst = (0, -1, -1); over = 0; rows = []
        for f in range(len(frames)):
            P = skin_frame(bones, frames[f], V, remap)
            ln = np.linalg.norm(P[E[:, 0]] - P[E[:, 1]], axis=1)
            r = np.where(ok, ln / np.maximum(rest, 1e-9), 1.0) * (ln - rest > GROW)   # only edges that grew by GROW m
            k = int(r.argmax()); over = max(over, int((r > 1.5).sum()))
            rows.append((f, float(r[k]), names[dom[E[k, 0]]]))
            if r[k] > worst[0]: worst = (float(r[k]), f, k)
        k = worst[2]
        print(f'{cname:9s} frames {len(frames):3d}  worst {worst[0]:.2f}x at frame {worst[1]:3d} on {names[dom[E[k, 0]]]}'
              f'/{names[dom[E[k, 1]]]}  most edges >1.5x in one frame: {over}')
        if per_frame:
            print('   ' + ' '.join(f'{f}:{v:.2f}' for f, v, _ in rows))


if __name__ == '__main__':
    main()
