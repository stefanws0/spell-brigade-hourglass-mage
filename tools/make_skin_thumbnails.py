"""Outfit thumbnails for the Horatio skins (0.8.17), from ChatGPT paintings in the vanilla wizards' thumbnail style.

Usage: python -I tools/make_skin_thumbnails.py <painting> <matte> <Key> <assets dir> <top> <face_x,face_y,face_size> [saturation]
  <painting>  the painted thumbnail (square, about 1254 px): tight head and shoulders on a painted diagonal gradient
  <matte>     the same picture with the figure in flat black on flat green (ChatGPT edit of <painting>), for the silhouette
  <top>       first row of the 416:386 crop, in the painting's pixels (the crop is the painting's full width)
  face_*      the in-run portrait's square, centre and side, in the painting's pixels
  saturation  HSV saturation factor for the colour pictures (default 1.0)
Writes, at the sizes of the game's own sprites:
  Portrait_<Key>.png          416x386 RGB  outfit button, character-select grid and big panel
  PortraitLocked_<Key>.png    416x386 RGB  the same crop as a flat black silhouette on the vanilla locked backdrop's charcoal
  PortraitGameplay_<Key>.png  256x256 RGB  in-run player list: the face's square
"""
import random
import sys

import numpy as np
from PIL import Image, ImageFilter

paint, matte, key, dst, top = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4], int(sys.argv[5])
fx, fy, fs = (int(v) for v in sys.argv[6].split(','))
sat = float(sys.argv[7]) if len(sys.argv) > 7 else 1.0
W, H, G = 416, 386, 256


def saturate(im, k):
    if abs(k - 1) < 1e-6: return im
    hsv = np.asarray(im.convert('HSV')).astype(np.float32); hsv[..., 1] *= k
    return Image.fromarray(np.clip(hsv + 0.5, 0, 255).astype(np.uint8), 'HSV').convert('RGB')


src = saturate(Image.open(paint).convert('RGB'), sat)
S = src.width
ch = round(S * H / W)
assert 0 <= top <= src.height - ch, f'top {top} outside 0..{src.height - ch}'
box = (0, top, S, top + ch)
src.crop(box).resize((W, H), Image.LANCZOS).save(f'{dst}/Portrait_{key}.png')
h = fs // 2
assert fx - h >= 0 and fy - h >= 0 and fx + h <= S and fy + h <= src.height, 'face square outside the painting'
src.crop((fx - h, fy - h, fx + h, fy + h)).resize((G, G), Image.LANCZOS).save(f'{dst}/PortraitGameplay_{key}.png')

# locked: figure = the matte's dark pixels (green screen elsewhere), filled pure black like the vanilla locked portraits
m = np.asarray(Image.open(matte).convert('RGB').resize(src.size, Image.LANCZOS)).astype(np.float32)
green = (m[..., 1] - np.maximum(m[..., 0], m[..., 2])) / 255
fig = np.clip(1 - green * 4, 0, 1)                         # soft edge where the black meets the green
mask = Image.fromarray((fig * 255).astype(np.uint8), 'L').crop(box).resize((W, H), Image.LANCZOS)
mask = mask.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(0.6))

# the vanilla locked backdrop: charcoal (31, 29, 33), lighter at the top left, darker at the bottom right, smoky
random.seed(key)
yy, xx = np.mgrid[0:H, 0:W]
t = (xx / W * 0.45 + yy / H * 0.55)
base = np.array([40, 38, 44]) * (1 - t[..., None]) + np.array([18, 16, 20]) * t[..., None]
noise = Image.effect_noise((W // 4, H // 4), 40).resize((W, H), Image.BICUBIC).filter(ImageFilter.GaussianBlur(6))
n = (np.asarray(noise).astype(np.float32) - 128) / 128 * 4
bg = Image.fromarray(np.clip(base + n[..., None], 0, 255).astype(np.uint8), 'RGB')
black = Image.new('RGB', (W, H), (0, 0, 0))
Image.composite(black, bg, mask).save(f'{dst}/PortraitLocked_{key}.png')

hsv = np.asarray(Image.open(f'{dst}/Portrait_{key}.png').convert('HSV'))
print(f'{key}: Portrait {W}x{H}, Gameplay {G}x{G}, Locked {W}x{H} (figure {np.asarray(mask).mean() / 255:.0%} of it); '
      f'mean saturation {hsv[..., 1].mean() / 255:.3f}')
