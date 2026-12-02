# Candle Clock texture tweak (Stefan: the red drips read a bit like blood): shift the red DRIPS towards deep
# crimson-orange wax, keep the red HOUR RINGS. Works on the exported colour map with the exported mesh (no Blender):
#   python candle_drips.py <HourglassMage_Candle.hgm> <colour.png in> <colour.png out> [--report]
# Every red texel gets the 3D point it shows (rasterised from the mesh's UVs). Hour rings are thin horizontal bands
# round the candle at fixed heights: the heights where many red texels pile up in a narrow z range. Red texels in those
# bands stay; every other red texel (drips over the top, streaks, the pool in the dish) moves in hue towards orange.
import sys, struct, colorsys
import numpy as np
from PIL import Image

HGM, SRC, DST = sys.argv[1:4]
REPORT = '--report' in sys.argv
HUE_SHIFT = 0.035          # ~13 degrees towards orange
SAT = 1.0
VAL = 0.84

d = open(HGM, 'rb').read(); assert d[:4] == b'HGM1'
_, nv, ni, nb = struct.unpack_from('<4i', d, 4); o = 20
for _ in range(nb):
    l = struct.unpack_from('<i', d, o)[0]; o += 4 + l
V = np.frombuffer(d, dtype=np.dtype([('p', '<f4', 3), ('n', '<f4', 3), ('uv', '<f4', 2), ('b', '<i4', 4), ('w', '<f4', 4)]), count=nv, offset=o)
I = np.frombuffer(d, '<i4', ni, o + nv * 64).reshape(-1, 3)

img = Image.open(SRC).convert('RGB'); W, H = img.size
A = np.asarray(img).astype(np.float32) / 255.0
# per-texel 3D position (blender coords) by rasterising each triangle in UV space
POS = np.full((H, W, 3), np.nan, np.float32)
uv = V['uv'] * np.array([W, H]); P = V['p']
for t in I:
    a, b, c = uv[t]
    x0, x1 = int(max(0, np.floor(min(a[0], b[0], c[0])))), int(min(W - 1, np.ceil(max(a[0], b[0], c[0]))))
    y0, y1 = int(max(0, np.floor(min(a[1], b[1], c[1])))), int(min(H - 1, np.ceil(max(a[1], b[1], c[1]))))
    if x1 < x0 or y1 < y0: continue
    xs, ys = np.meshgrid(np.arange(x0, x1 + 1) + 0.5, np.arange(y0, y1 + 1) + 0.5)
    den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
    if abs(den) < 1e-12: continue
    l1 = ((b[1] - c[1]) * (xs - c[0]) + (c[0] - b[0]) * (ys - c[1])) / den
    l2 = ((c[1] - a[1]) * (xs - c[0]) + (a[0] - c[0]) * (ys - c[1])) / den
    l3 = 1 - l1 - l2
    m = (l1 >= -0.02) & (l2 >= -0.02) & (l3 >= -0.02)
    if not m.any(): continue
    p = l1[..., None] * P[t[0]] + l2[..., None] * P[t[1]] + l3[..., None] * P[t[2]]
    rows = (H - 1 - (ys - 0.5)).astype(int)            # image row 0 is the top (v = 1)
    cols = (xs - 0.5).astype(int)
    POS[rows[m], cols[m]] = p[m]
r, g, b = A[..., 0], A[..., 1], A[..., 2]
red = (r > 0.30) & (r > g * 1.8) & (r > b * 1.8)
have = ~np.isnan(POS[..., 0])
z = POS[..., 2]; rad = np.hypot(POS[..., 0], POS[..., 1] - 0.03)
candle = have & (z > 1.30) & (rad < 0.24)
# hour rings: z bins with a pile of red texels round the candle
zs = z[red & candle]
hist, edges = np.histogram(zs, bins=np.arange(1.30, 2.10, 0.01))
base = np.median(hist)
peaks = [0.5 * (edges[i] + edges[i + 1]) for i in range(len(hist)) if hist[i] > max(6 * base, 0.25 * hist.max())]
bands = []
for zc in peaks:
    if bands and zc - bands[-1][1] <= 0.011: bands[-1][1] = zc
    else: bands.append([zc, zc])
# a ring is narrow and round the candle's body; the wide pile at the bottom is the wax pooled in the dish
bands = [b_ for b_ in bands if b_[1] - b_[0] <= 0.035 and b_[0] > 1.45]
ring = np.zeros_like(red)
for z0, z1 in bands:
    ring |= candle & (z > z0 - 0.012) & (z < z1 + 0.012)
# texels outside every triangle (the bake's padding) take the class of the nearest painted texel, so mip levels
# don't bleed the old red back in
head = have & (np.nan_to_num(z) > 1.10)          # wax only: the boots and the seal below are a different red
lab = np.where(have, np.where(red & head & ~ring, 1, np.where(red & ring, 2, 0)), -1)
for _ in range(16):
    un = lab == -1
    if not un.any(): break
    for dy, dx in ((0, 1), (0, -1), (1, 0), (-1, 0)):
        sh = np.roll(np.roll(lab, dy, 0), dx, 1)
        take = un & (sh >= 0) & (lab == -1)
        lab[take] = sh[take]
drip = red & (lab == 1)
print('RED texels', int(red.sum()), 'rings', [(round(a, 3), round(b_, 3)) for a, b_ in bands], 'drip texels', int(drip.sum()), 'ring texels kept', int((red & ring).sum()))
if REPORT:
    print('hist', list(zip(np.round(edges[:-1], 2).tolist(), hist.tolist())))
out = A.copy()
hsv = np.stack(np.vectorize(colorsys.rgb_to_hsv)(r[drip], g[drip], b[drip]), 1)
hsv[:, 0] = (hsv[:, 0] + HUE_SHIFT) % 1.0; hsv[:, 1] *= SAT; hsv[:, 2] *= VAL
rgb = np.stack(np.vectorize(colorsys.hsv_to_rgb)(hsv[:, 0], hsv[:, 1], hsv[:, 2]), 1)
out[drip] = rgb
Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8)).save(DST)
print('WROTE', DST)
