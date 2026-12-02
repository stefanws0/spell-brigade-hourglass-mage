# Peak arm angular speed per clip (degrees per frame at 30 fps), for each arm: the shoulder-to-wrist direction's
# change between frames, skinned like the game.
#   python tools/arm_speed.py assets/<anim>.hga Clip[,Clip] [--frames]
import sys, math
import numpy as np
from stretch_check import read_hga
from clip_check import skin_mats


def arm_dirs(bones, frames):
    bn = [b[0] for b in bones]; remap = np.arange(len(bones)); out = {'L': [], 'R': []}
    for pose in frames:
        _, w = skin_mats(bones, pose, remap)
        for s in 'LR':
            d = w[bn.index(f'Hand.{s}')][:3, 3] - w[bn.index(f'UpperArm.{s}')][:3, 3]
            out[s].append(d / np.linalg.norm(d))
    return out


def speeds(bones, frames, loop):
    dirs = arm_dirs(bones, frames); out = {}
    for s, ds in dirs.items():
        n = len(ds); rng = range(n) if loop else range(n - 1)
        out[s] = [math.degrees(math.acos(max(-1.0, min(1.0, float(ds[i] @ ds[(i + 1) % n]))))) for i in rng]
    return out


if __name__ == '__main__':
    bones, clips = read_hga(sys.argv[1])
    for c in sys.argv[2].split(','):
        sp = speeds(bones, clips[c], c in ('Idle', 'Run', 'MenuIdle'))
        print(f'{c:9s} frames {len(clips[c]):3d}  peak arm speed L {max(sp["L"]):5.1f}  R {max(sp["R"]):5.1f} deg/frame')
        if '--frames' in sys.argv: print('   ', ' '.join(f'{v:.1f}' for v in sp['R']))
