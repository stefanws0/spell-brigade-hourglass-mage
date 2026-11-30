# Candle Clock flame card: a soft white teardrop on transparent (the game's MagicGlow shader tints a white mask, and
# the fallback shader multiplies it with the card's colour).
#   python tools/make_flame_texture.py assets/FlameMask.png
import sys
import numpy as np
from PIL import Image

W, H = 64, 128
y, x = np.mgrid[0:H, 0:W].astype(np.float32)
u = (x + 0.5) / W * 2 - 1            # -1..1 across
v = 1 - (y + 0.5) / H                # 0 at the bottom, 1 at the top
# teardrop: widest a quarter up, a round bottom, a long pointed top
half = np.where(v < 0.25, np.sqrt(np.clip(1 - ((0.25 - v) / 0.25) ** 2, 0, 1)), np.clip(1 - (v - 0.25) / 0.75, 0, 1) ** 1.3)
half *= 0.92
d = np.abs(u) / np.maximum(half, 1e-3)
a = np.clip(1 - d, 0, 1) ** 0.8 * np.clip(v / 0.05, 0, 1)
core = np.clip(1 - d * 1.6, 0, 1) * np.clip(1 - np.abs(v - 0.3) / 0.35, 0, 1)
rgb = np.ones((H, W, 3), np.float32)
img = np.dstack([rgb, np.clip(a + 0.25 * core, 0, 1)])
Image.fromarray((img * 255 + 0.5).astype(np.uint8), 'RGBA').save(sys.argv[1])
print('wrote', sys.argv[1])
