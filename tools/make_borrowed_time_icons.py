"""Borrowed Time's 21 spell icons from ONE master drawing, so every element shows the same art in the same place
(python -I tools/make_borrowed_time_icons.py).

Before, the six icons came from separately generated drawings (tools/make_chatgpt_icons.py): two different
stopwatches, rings of different width, and the combination slots reused a single element's icon. Now:
  * master = art/chatgpt_icons/spell_yellow_b.png (the hourglass-coin stopwatch);
  * framed exactly like the vanilla spell icons: 341x343 canvas, disc (alpha > 128) spanning x 9..330, y 11..331;
  * recoloured per slot with colour ramps (tools/borrowed_time_icon_palettes.json: ring and interior ramps plus the ring's brightness spread, measured
    from the game's own icons for the same slot; colours only), driven by the master's brightness/whiteness, so
    the pixels of every variant line up one to one.
Output: assets/BorrowedTimeIcon.png (Default, the master's own gold) and assets/BorrowedTimeIcon_<Slot>.png.
"""
import json
import os

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MASTER = os.path.join(ROOT, 'art', 'chatgpt_icons', 'spell_yellow_b.png')
PALETTES = os.path.join(ROOT, 'tools', 'borrowed_time_icon_palettes.json')
OUT = os.path.join(ROOT, 'assets')

W, H = 341, 343                       # vanilla Orb icon canvas
DISC = (9, 11, 330, 331)              # vanilla disc bbox at alpha > 128 (inclusive)
RING_FROM, RING_FULL = 0.80, 0.84     # radius (of the disc) where the interior ramp hands over to the ring ramp
SS = 4                                # work at 4x, then downsample: smooth edges


def scalar(rgb):
    """0 = black, ~0.5 = full saturated glow, 1 = white-hot core; the same for every hue."""
    v = rgb.max(axis=-1)
    s = np.where(v > 0, (v - rgb.min(axis=-1)) / np.maximum(v, 1e-6), 0)
    return v * (1 - 0.5 * s)


def framed_master():
    """The master scaled and placed so its disc sits exactly on the vanilla disc; float RGBA at SS x."""
    im = Image.open(MASTER).convert('RGBA')
    l, t, r, b = im.getchannel('A').point(lambda v: 255 if v > 128 else 0).getbbox()
    r, b = r - 1, b - 1
    # one scale per axis: the drawn disc is a hair off round (1163 x 1159 px), the vanilla one 322 x 321
    kx = (DISC[2] - DISC[0] + 1) * SS / (r - l + 1)
    ky = (DISC[3] - DISC[1] + 1) * SS / (b - t + 1)
    scx, scy = (l + r) / 2, (t + b) / 2
    dcx, dcy = (DISC[0] + DISC[2] + 1) / 2 * SS - 0.5, (DISC[1] + DISC[3] + 1) / 2 * SS - 0.5
    dst_d = ((DISC[2] - DISC[0] + 1) + (DISC[3] - DISC[1] + 1)) / 2 * SS
    # affine maps output pixel -> source pixel
    out = im.transform((W * SS, H * SS), Image.AFFINE,
                       (1 / kx, 0, scx - dcx / kx, 0, 1 / ky, scy - dcy / ky), resample=Image.BICUBIC)
    a = np.asarray(out).astype(np.float64) / 255
    yy, xx = np.mgrid[0:H * SS, 0:W * SS]
    rad = np.hypot(xx - dcx, yy - dcy) / (dst_d / 2)
    return a, rad


def lut(ramp, t):
    ramp = np.asarray(ramp)
    n = len(ramp)
    x = np.clip(t * n - 0.5, 0, n - 1)
    i = np.minimum(x.astype(int), n - 2)
    f = (x - i)[..., None]
    return ramp[i] * (1 - f) + ramp[i + 1] * f


def save(rgba, name):
    im = Image.fromarray((np.clip(rgba, 0, 1) * 255 + 0.5).astype(np.uint8), 'RGBA')
    # premultiplied downsample, so transparent pixels don't bleed dark fringes
    arr = np.asarray(im).astype(np.float64) / 255
    pm = np.dstack([arr[..., :3] * arr[..., 3:], arr[..., 3:]])
    pm = pm.reshape(H, SS, W, SS, 4).mean(axis=(1, 3))
    al = pm[..., 3:]
    rgb = np.where(al > 1e-6, pm[..., :3] / np.maximum(al, 1e-6), 0)
    out = np.dstack([rgb, al])
    Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8), 'RGBA').save(os.path.join(OUT, name), optimize=True)


def main():
    a, rad = framed_master()
    t = scalar(a[..., :3])
    # the master's own scale: its ring core / glyph strokes should reach the top of the ramps
    t = np.clip(t / np.percentile(t[a[..., 3] > 0.9], 99.5), 0, 1)
    mix = np.clip((rad - RING_FROM) / (RING_FULL - RING_FROM), 0, 1)[..., None]
    palettes = json.load(open(PALETTES))
    # the ring's brightness spread is matched to the game's ring for the slot (quantile to quantile over the band
    # 0.86..0.97 of the radius): the master's ring is white-hot across its whole width, the game's only at the core
    band = (a[..., 3] > 0.9) & (rad >= 0.86) & (rad <= 0.97)
    master_q = np.percentile(t[band], np.linspace(0, 100, 21))
    for slot, pal in sorted(palettes.items()):
        if slot == 'Default':
            save(a, 'BorrowedTimeIcon.png')
            continue
        t_ring = np.interp(t, master_q, pal['ring_q'])
        rgb = lut(pal['inner'], t) * (1 - mix) + lut(pal['ring'], t_ring) * mix
        save(np.dstack([rgb, a[..., 3]]), f'BorrowedTimeIcon_{slot}.png')
        print(slot)


if __name__ == '__main__':
    main()
