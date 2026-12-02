# Candle Clock flame textures (0.8.18), our own art in the spirit of the game's brazier flame (its Ps_flame particles
# use wispy alpha shapes on URP Particles/Unlit with an LDR tint; nothing of the game's is copied here).
#   python tools/make_flame_texture.py <assets_dir>
# Writes
#   FlameSheet.png  256x256 RGBA, 4x2 frames of 64x128 (left to right, top row first): a candle flame that flickers
#                   through one loop of 8 frames; the colour is in the texture (a white-yellow core low in the middle,
#                   yellow, orange edges, a red-orange tip fading out, a hint of blue at the base), all at or under 1
#                   so no bloom picks it up. HourglassAnimator steps through the frames on the cards' materials.
#   FlameGlow.png   64x64 RGBA, a soft white disc (Gaussian falloff) for the warm halo particle, tinted in code.
# Up to 0.8.17 the flame was one white teardrop mask (FlameMask.png) tinted gold and orange.
import os, sys
import numpy as np
from PIL import Image

OUT = sys.argv[1]
FW, FH, COLS, ROWS = 64, 128, 4, 2
N = COLS * ROWS
y, x = np.mgrid[0:FH, 0:FW].astype(np.float32)
u0 = (x + 0.5) / FW * 2 - 1            # -1..1 across
v = 1 - (y + 0.5) / FH                 # 0 at the bottom, 1 at the top


def smooth(a, b, t):
    t = np.clip((t - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def frame(i):
    ph = 2 * np.pi * i / N             # one loop over the 8 frames: every term below is periodic in it
    # the tongue sways more towards the tip, on two waves running up it, and the tip's height breathes
    sway = (0.10 * np.sin(ph + 2.2 * v * np.pi) + 0.05 * np.sin(2 * ph + 1.3 + 4.1 * v * np.pi)) * v ** 1.6
    top = 0.88 + 0.06 * np.sin(ph * 2 + 0.6) + 0.03 * np.sin(ph * 3 + 1.9)
    u = u0 - sway
    vn = v / top                                       # 0..1 along this frame's flame
    # teardrop: round bottom, widest a fifth up, a long tip; the width wobbles a little
    w = np.where(vn < 0.2, np.sqrt(np.clip(1 - ((0.2 - vn) / 0.2) ** 2, 0, 1)), np.clip(1 - (vn - 0.2) / 0.8, 0, 1) ** 1.25)
    w *= 0.62 * (1 + 0.05 * np.sin(ph + 5 * vn))
    d = np.abs(u) / np.maximum(w, 1e-3)               # 0 on the axis, 1 at the edge
    a = (1 - smooth(0.45, 1.0, d)) * smooth(0.0, 0.06, vn) * (1 - smooth(0.85, 1.02, vn))
    # colour bands from the axis out and from the base up
    core = np.clip(1 - d * 1.7, 0, 1) * (1 - smooth(0.22, 0.55, vn)) * smooth(0.04, 0.16, vn)
    heat = np.clip(1 - d, 0, 1) ** 0.25 * (1 - 0.4 * vn ** 1.8)     # 1 hot (yellow) .. 0 cool (orange-red)
    white, yellow, orange, red = map(np.array, ((1.0, 0.95, 0.75), (1.0, 0.84, 0.3), (1.0, 0.52, 0.1), (0.95, 0.27, 0.04)))
    c = np.where((heat > 0.5)[..., None], orange + (yellow - orange) * ((heat - 0.5) / 0.5)[..., None],
                 red + (orange - red) * (heat / 0.5)[..., None])
    c = c + (white - c) * core[..., None]
    blue = np.clip(1 - vn / 0.12, 0, 1) * np.clip(1 - d * 1.2, 0, 1) * 0.55
    c = c + (np.array((0.45, 0.6, 1.0)) - c) * blue[..., None]
    a = np.clip(a * (0.9 + 0.1 * core) * (1 - 0.35 * blue), 0, 1)
    return np.dstack([np.clip(c, 0, 1), a])


sheet = np.zeros((FH * ROWS, FW * COLS, 4), np.float32)
for i in range(N):
    r, c = divmod(i, COLS)
    sheet[r * FH:(r + 1) * FH, c * FW:(c + 1) * FW] = frame(i)
Image.fromarray((sheet * 255 + 0.5).astype(np.uint8), 'RGBA').save(os.path.join(OUT, 'FlameSheet.png'))

G = 64
gy, gx = np.mgrid[0:G, 0:G].astype(np.float32)
rr = np.hypot((gx + 0.5) / G * 2 - 1, (gy + 0.5) / G * 2 - 1)
glow = np.exp(-(rr / 0.42) ** 2) * (1 - smooth(0.85, 1.0, rr))
Image.fromarray((np.dstack([np.ones((G, G, 3)), glow[..., None]]) * 255 + 0.5).astype(np.uint8), 'RGBA').save(os.path.join(OUT, 'FlameGlow.png'))
print('wrote FlameSheet.png and FlameGlow.png in', OUT)
