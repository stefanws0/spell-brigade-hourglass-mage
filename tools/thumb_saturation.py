"""Lower a thumbnail's colour saturation (0.8.17: the Sandglass's outfit thumbnails sat a little louder than the vanilla
wizards' ones: mean HSV saturation 0.69 against the vanilla skins' median 0.63).

Usage: python -I tools/thumb_saturation.py <in.png> <out.png> <factor>
Multiplies every pixel's HSV saturation by <factor> (0.88 = 12 % less); hue, value and size stay as they are.
"""
import sys

import numpy as np
from PIL import Image

src, dst, k = sys.argv[1], sys.argv[2], float(sys.argv[3])
im = Image.open(src)
mode = im.mode
hsv = np.asarray(im.convert('RGB').convert('HSV')).astype(np.float32)
hsv[..., 1] *= k
out = Image.fromarray(np.clip(hsv + 0.5, 0, 255).astype(np.uint8), 'HSV').convert('RGB')
if mode == 'RGBA':
    out = out.convert('RGBA'); out.putalpha(im.getchannel('A'))
out.save(dst)
s0 = np.asarray(im.convert('RGB').convert('HSV'))[..., 1].mean() / 255
s1 = np.asarray(out.convert('RGB').convert('HSV'))[..., 1].mean() / 255
print(f'{dst}: {out.size[0]}x{out.size[1]} {out.mode}, mean saturation {s0:.3f} -> {s1:.3f}')
