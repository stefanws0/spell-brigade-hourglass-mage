# Do the boots keep their shape? Every frame of every clip, each boot (the mesh below <ztop>, Blender z, on one leg)
# is skinned like the game and taken into its foot bone's space; its bounding box there is compared with the rest
# pose's. A boot riding its foot rigidly keeps 0 %.
#   python tools/boot_check.py assets/HourglassMage_<Key>.hgm assets/HourglassMage_<Key>.hga [ztop=0.20]
import sys
import numpy as np
from stretch_check import read_hgm, read_hga
from clip_check import skin_mats, skin


def boot_sets(names, V, ztop):
    p = V['p']; dom = np.array(names)[V['b'][np.arange(len(V)), V['w'].argmax(1)]]
    out = {}
    for s, sg in (('L', 1), ('R', -1)):
        out[s] = (p[:, 2] < ztop) & (p[:, 0] * sg > 0.02) & np.isin(dom, [f'Foot.{s}', f'Shin.{s}'])
    return out


def main():
    hgm, hga = sys.argv[1], sys.argv[2]; ztop = float(sys.argv[3]) if len(sys.argv) > 3 else 0.20
    names, V, I = read_hgm(hgm); bones, clips = read_hga(hga)
    bn = [b[0] for b in bones]; remap = np.array([bn.index(n) for n in names])
    sets = boot_sets(names, V, ztop)
    rest = {}
    for cname, frames in clips.items():
        worst = (0.0, -1, '')
        for f in range(len(frames)):
            S, world = skin_mats(bones, frames[f], remap)
            P, _ = skin(V, S)
            for s, m in sets.items():
                Wf = world[bn.index(f'Foot.{s}')]
                loc = (np.linalg.inv(Wf) @ np.c_[P[m], np.ones(m.sum())].T).T[:, :3]
                ext = loc.max(0) - loc.min(0)
                key = (s,)
                if rest.get(key) is None:
                    rest[key] = rest_ext(bones, V, remap, m, bn.index(f'Foot.{s}'))
                dev = float(np.max(np.abs(ext - rest[key]) / rest[key]))
                if dev > worst[0]: worst = (dev, f, s)
        print(f'{cname:9s} frames {len(frames):3d}  boot box change worst {worst[0] * 100:5.1f} % at frame {worst[1]:3d} ({worst[2]} boot)')


def rest_ext(bones, V, remap, m, foot):
    """The boot's box in its foot bone's space in the rest pose (bind pose: every skin matrix is identity)."""
    q = V['p'][m]; p = np.c_[-q[:, 0], q[:, 2], -q[:, 1]]
    inv_bind = np.linalg.inv(bones[foot][2])         # model -> bone is the bind pose; the foot's rest world is its inverse
    loc = (np.linalg.inv(inv_bind) @ np.c_[p, np.ones(len(p))].T).T[:, :3]
    return loc.max(0) - loc.min(0)


if __name__ == '__main__':
    main()
