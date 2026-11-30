# Per frame of a clip: does the head keep its shape and its height above the collar? Skins the mesh the game's way
# (stretch_check's HGM/HGA reader) and measures the verts that are mostly on the Head bone, in the head's own frame:
# width, height and depth of their box (a squash shows as width/height changing), the head's height above the Chest
# bone, its forward pitch, the head bone's scale, the head's top in the model and how wide it looks to a camera
# about 20 deg above (the lobby's); ends with the largest tilt and drop from frame 0.
#   python tools/head_shape.py assets/HourglassMage_<Key>.hgm assets/HourglassMage_<Key>.hga <Clip> [head bone]
import sys
import numpy as np
sys.path.insert(0, __file__.rsplit('\\', 1)[0].rsplit('/', 1)[0])
from stretch_check import read_hgm, read_hga, skin_frame, quat_mat


def world_mats(bones, pose):
    world = []
    for i, (_, par, _) in enumerate(bones):
        L = np.eye(4); L[:3, :3] = quat_mat(pose[i, 3:].astype(float)); L[:3, 3] = pose[i, :3]
        world.append(world[par] @ L if par >= 0 else L)
    return world


def main():
    hgm, hga, clip = sys.argv[1:4]
    head = sys.argv[4] if len(sys.argv) > 4 else 'Head'
    names, V, I = read_hgm(hgm); bones, clips = read_hga(hga)
    bn = [b[0] for b in bones]; remap = np.array([bn.index(n) for n in names])
    hi = bn.index(head); ci = bn.index('Chest')
    dom = remap[V['b'][np.arange(len(V)), V['w'].argmax(1)]]
    sel = (dom == hi) & (V['w'].max(1) > 0.95)
    rest_w = None; top0 = None; worst_drop = 0.0; worst_tilt = 0.0; pitch0 = None
    cam = np.array([0, 0.35, 1.0]); cam /= np.linalg.norm(cam)
    vu = np.array([0, 1, 0]) - cam * cam[1]; vu /= np.linalg.norm(vu); vr = np.cross(vu, cam)
    print(f'{clip}: {sel.sum()} head verts; head box in head space (w x h x d, m), head above chest (m), pitch (deg), bone scale')
    for f in range(len(clips[clip])):
        pose = clips[clip][f]
        W = world_mats(bones, pose)
        P = skin_frame(bones, pose, V, remap)[sel]
        Hinv = np.linalg.inv(W[hi])
        loc = (Hinv @ np.c_[P, np.ones(len(P))].T).T[:, :3]
        ext = loc.max(0) - loc.min(0)
        if rest_w is None: rest_w = ext
        rise = W[hi][1, 3] - W[ci][1, 3]
        up = W[hi][:3, 1] / np.linalg.norm(W[hi][:3, 1])
        pitch = np.degrees(np.arcsin(np.clip(-up[2], -1, 1)))
        sc = np.linalg.norm(W[hi][:3, :3], axis=0)
        top = P[:, 1].max(); seen = np.ptp(P @ vr) / np.ptp(P @ vu)
        if top0 is None: top0, pitch0 = top, pitch
        worst_drop = max(worst_drop, top0 - top); worst_tilt = max(worst_tilt, abs(pitch - pitch0))
        print(f'{f:3d}  {ext[0]:.3f} x {ext[1]:.3f} x {ext[2]:.3f}  ratio {ext[0]/ext[1]:.3f}  rise {rise:.3f}  pitch {pitch:6.1f}  scale {sc.mean():.3f}  top {top:.3f}  seen w/h {seen:.3f}')
    print(f'largest tilt from frame 0: {worst_tilt:.1f} deg; largest drop of the top: {worst_drop * 100:.1f} cm')


if __name__ == '__main__':
    main()
