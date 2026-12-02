"""Outfit portraits for the Horatio skins (0.8.15), in the style of the Sandglass's painted ones.

Usage: python -I tools/make_skin_portraits.py <render.png> <Key> <assets dir> [top_px]
<render.png> is a square transparent render of the skin's head and bust (pw_review.py, view "portrait",
REVIEW_TRANSPARENT=1). Writes, at the sizes of the game's own sprites (the Sandglass's Portrait*.png):
  Portrait_<Key>.png          416x386  outfit button, character-select grid and big panel
  PortraitLocked_<Key>.png    416x386  the same crop as a dark silhouette with a pale rim on a grey-purple backdrop
  PortraitGameplay_<Key>.png  256x256  in-run player list: the portrait's middle square
The figure gets the Sandglass art's dark outline and a little more colour and contrast; the backdrop is the Sandglass
portrait's dark purple, lighter behind the head, with soft brush strokes and a few ember specks.
"""
import random
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageEnhance, ImageFilter

src, key, dst = sys.argv[1], sys.argv[2], sys.argv[3]
top = int(sys.argv[4]) if len(sys.argv) > 4 else 0
random.seed(hash(key) & 0xffff)

EDGE, MID = (44, 17, 40), (78, 28, 64)          # sampled from the Sandglass portrait's corners and middle
INK = (26, 10, 26)                               # its outline colour
L_EDGE, L_MID, L_FIG, L_RIM = (52, 47, 60), (74, 68, 84), (19, 12, 27), (96, 90, 108)   # from PortraitLocked.png


def backdrop(w, h, edge, mid, embers=True):
    yy, xx = np.mgrid[0:h, 0:w]
    d = np.sqrt(((xx - w * 0.5) / w) ** 2 + ((yy - h * 0.42) / h) ** 2) / 0.62
    t = np.clip(d, 0, 1)[..., None]
    rgb = (np.array(mid) * (1 - t) + np.array(edge) * t).astype(np.uint8)
    img = Image.fromarray(rgb, 'RGB').convert('RGBA')
    strokes = Image.new('RGBA', (w, h), (0, 0, 0, 0)); sd = ImageDraw.Draw(strokes)
    for _ in range(45):
        x, y = random.randint(-w // 2, w), random.randint(0, h); c = random.randint(-9, 9)
        col = tuple(max(0, min(255, v + c)) for v in mid) + (60,)
        sd.line([(x, y), (x + random.randint(80, 240), y - random.randint(10, 50))], fill=col, width=random.randint(8, 20))
    img = Image.alpha_composite(img, strokes.filter(ImageFilter.GaussianBlur(6)))
    if embers:
        dots = Image.new('RGBA', (w, h), (0, 0, 0, 0)); dd = ImageDraw.Draw(dots)
        for _ in range(7):
            x, y, r = random.randint(0, w), random.randint(0, h), random.choice((1, 1, 2))
            dd.ellipse([x - r, y - r, x + r, y + r], fill=(200, 110, 50, 150))
        img = Image.alpha_composite(img, dots)
    return img


def outlined(fig, px):
    a = fig.split()[3]
    grown = a.filter(ImageFilter.MaxFilter(px * 2 + 1)).filter(ImageFilter.GaussianBlur(0.8))
    ink = Image.new('RGBA', fig.size, INK + (0,)); ink.putalpha(grown)
    return Image.alpha_composite(ink, fig)


def styled(fig):
    rgb = fig.convert('RGB')
    rgb = ImageEnhance.Color(rgb).enhance(1.18)
    rgb = ImageEnhance.Contrast(rgb).enhance(1.08)
    out = rgb.convert('RGBA'); out.putalpha(fig.split()[3]); return out


raw = Image.open(src).convert('RGBA')
n = raw.size[0]
ch = round(n * 386 / 416)
crop = raw.crop((0, top, n, top + ch)).resize((416 * 2, 386 * 2), Image.LANCZOS)   # work at 2x, then shrink

fig = outlined(styled(crop), 7)
port = Image.alpha_composite(backdrop(832, 772, EDGE, MID), fig).resize((416, 386), Image.LANCZOS)
port.convert('RGB').save(f'{dst}/Portrait_{key}.png')

a = crop.split()[3]
sil = Image.new('RGBA', a.size, L_FIG + (0,)); sil.putalpha(a)
rim = Image.new('RGBA', a.size, L_RIM + (0,)); rim.putalpha(a.filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(1.5)))
locked = Image.alpha_composite(Image.alpha_composite(backdrop(832, 772, L_EDGE, L_MID, embers=False), rim), sil)
locked.resize((416, 386), Image.LANCZOS).convert('RGB').save(f'{dst}/PortraitLocked_{key}.png')

# gameplay: the portrait's middle square (as the Sandglass's is), shrunk
full = Image.alpha_composite(backdrop(832, 772, EDGE, MID), fig)
gp = full.crop(((832 - 772) // 2, 0, (832 + 772) // 2, 772)).resize((256, 256), Image.LANCZOS)
gp.convert('RGB').save(f'{dst}/PortraitGameplay_{key}.png')
print('portraits', key)
