"""Finds thin spikes in the silhouettes rendered by tools/blender/shape_check.py.
A spike: part of the silhouette less than 3 px wide (it vanishes under a 3x3 opening) that runs more than 6 px.
Usage: python -I tools/spike_check.py <shape_check_dir>   -> prints per clip/view the frames with spikes, writes
spikes.json and, for every frame with one, <clip>_<view>_<frame>_spikes.png (spike pixels in red) for review.
"""
import json, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

root = sys.argv[1]
flips = json.load(open(os.path.join(root, 'flips.json')))
report = {}


def components(mask):
    seen = np.zeros_like(mask, bool); comps = []
    ys, xs = np.nonzero(mask)
    for y, x in zip(ys, xs):
        if seen[y, x]: continue
        st = [(y, x)]; seen[y, x] = True; pts = []
        while st:
            cy, cx = st.pop(); pts.append((cy, cx))
            for dy in (-1, 0, 1):
                for dx in (-1, 0, 1):
                    ny, nx = cy + dy, cx + dx
                    if 0 <= ny < mask.shape[0] and 0 <= nx < mask.shape[1] and mask[ny, nx] and not seen[ny, nx]:
                        seen[ny, nx] = True; st.append((ny, nx))
        comps.append(pts)
    return comps


for clip in sorted(d for d in os.listdir(root) if os.path.isdir(os.path.join(root, d))):
    report[clip] = {'normal_flips_max': max(flips[clip]['normal_flips']), 'spikes': {}}
    for view in sorted(os.listdir(os.path.join(root, clip))):
        vd = os.path.join(root, clip, view); bad = []
        for f in sorted(os.listdir(vd)):
            a = Image.open(os.path.join(vd, f)).getchannel('A').point(lambda v: 255 if v > 128 else 0)
            # fill holes (the hidden glass leaves one at the neck): only the outline counts
            bg = a.copy(); ImageDraw.floodfill(bg, (0, 0), 128)
            a = bg.point(lambda v: 0 if v == 128 else 255)
            opened = a.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.MaxFilter(3))
            m = np.asarray(a) > 0; o = np.asarray(opened) > 0
            resid = m & ~o
            spikes = []
            for pts in components(resid):
                ys = [p[0] for p in pts]; xs = [p[1] for p in pts]
                length = max(max(ys) - min(ys), max(xs) - min(xs)) + 1
                if length > 6: spikes.append(pts)
            if spikes:
                bad.append((f, len(spikes), int(max(max(max(p[0] for p in s) - min(p[0] for p in s), max(p[1] for p in s) - min(p[1] for p in s)) + 1 for s in spikes))))
                rgb = Image.merge('RGB', (a, a, a)).point(lambda v: v // 3)
                px = rgb.load()
                for s in spikes:
                    for y, x in s: px[x, y] = (255, 40, 40)
                rgb.save(os.path.join(root, f'{clip}_{view}_{f[:-4]}_spikes.png'))
        report[clip]['spikes'][view] = {'frames_with_spikes': len(bad), 'worst': sorted(bad, key=lambda b: -b[2])[:5]}
    print(clip, json.dumps(report[clip]))
json.dump(report, open(os.path.join(root, 'spikes.json'), 'w'), indent=1)
