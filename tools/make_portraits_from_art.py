"""Select-screen sprites from Stefan's painted portrait (art/portrait_source_chatgpt.png, 1448x1086).

Usage: python -I tools/make_portraits_from_art.py art/portrait_source_chatgpt.png assets [preview.png]
Writes, at the sizes of the game's own sprites (measured from Eugenie's):
  Portrait.png          416x386  character-select grid button and big panel (head large, cut by the frame)
  PortraitLocked.png    416x386  the same crop as a dark purple silhouette on a dark painted background
  PortraitGameplay.png  256x256  in-run player list: a square close-up of the face
  TraitIcon.png         256x256  icon next to TRAITS: the head cut out of the painting with a dark outline
The background is separated from the figure by flood-filling from the image border over pixels close to the
painting's dark purple backdrop.
"""
import sys
from collections import deque

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

src, dst = sys.argv[1], sys.argv[2]
preview = sys.argv[3] if len(sys.argv) > 3 else None
art = Image.open(src).convert('RGB')
W, H = art.size
a = np.asarray(art).astype(np.float32)

# ---------- figure mask ----------
border = np.concatenate([a[0], a[-1], a[:, 0], a[:, -1]])
bg = np.median(border, axis=0)
lum = a.mean(axis=2)
dist = np.sqrt(((a - bg) ** 2).sum(axis=2))
# the backdrop: close to the border colour, or simply dark and purple (painted strokes vary)
bgish = (dist < 48) | ((lum < 75) & (a[..., 2] >= a[..., 1]))
mask_bg = np.zeros((H, W), bool)
q = deque()
for x in range(W):
    for y in (0, H - 1):
        if bgish[y, x] and not mask_bg[y, x]: mask_bg[y, x] = True; q.append((y, x))
for y in range(H):
    for x in (0, W - 1):
        if bgish[y, x] and not mask_bg[y, x]: mask_bg[y, x] = True; q.append((y, x))
while q:
    y, x = q.popleft()
    for dy, dx in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        ny, nx = y + dy, x + dx
        if 0 <= ny < H and 0 <= nx < W and not mask_bg[ny, nx] and bgish[ny, nx]:
            mask_bg[ny, nx] = True; q.append((ny, nx))
fig = Image.fromarray(((~mask_bg) * 255).astype(np.uint8))
# close small gaps (the glass is see-through and its inside matches the backdrop), drop specks
fig = fig.filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.MinFilter(9)).filter(ImageFilter.MedianFilter(7))
# opening: removes the floating sand specks of the backdrop
fig = fig.filter(ImageFilter.MinFilter(15)).filter(ImageFilter.MaxFilter(15))

def fill_holes(m):
    """Everything not reachable from the border through background is figure."""
    arr = np.asarray(m) > 127
    out = Image.fromarray((~arr * 255).astype(np.uint8)).convert('L')
    ImageDraw.floodfill(out, (0, 0), 128)
    o = np.asarray(out)
    return Image.fromarray(((o != 128) * 255).astype(np.uint8))
fig = fill_holes(fig)

# ---------- crops (sizes and framing like Eugenie's sprites) ----------
PORTRAIT = (150, 0, 150 + 1170, 1086)          # 416:386, head large and high, shoulders at the bottom
SQUARE = (215, 0, 215 + 930, 930)              # close-up of the glass and face
art.crop(PORTRAIT).resize((416, 386), Image.LANCZOS).save(f'{dst}/Portrait.png')
art.crop(SQUARE).resize((256, 256), Image.LANCZOS).save(f'{dst}/PortraitGameplay.png')

# locked: dark purple silhouette on a darker painted backdrop
# the game's locked portraits: a near-black silhouette over a muted, darkened version of the painting's backdrop
grey = art.convert('L').point(lambda v: int(38 + v * 0.22))
backdrop = Image.merge('RGB', (grey.point(lambda v: v + 6), grey, grey.point(lambda v: v + 12))).filter(ImageFilter.GaussianBlur(5))
sil = Image.new('RGB', art.size, (16, 8, 22))
# the dark scarf matches the backdrop, so fill each row between the figure's outermost pixels
lm = np.asarray(fig) > 127
for y in range(H):
    xs = np.flatnonzero(lm[y])
    if len(xs): lm[y, xs[0]:xs[-1] + 1] = True
locked_mask = Image.fromarray((lm * 255).astype(np.uint8)).filter(ImageFilter.MedianFilter(9)).filter(ImageFilter.GaussianBlur(1.5))
locked = Image.composite(sil, backdrop, locked_mask)
locked.crop(PORTRAIT).resize((416, 386), Image.LANCZOS).save(f'{dst}/PortraitLocked.png')

# trait icon: the head (glass, frame and face; stops at the collar) with a dark outline
HEAD = (230, 0, 1130, 830)
head_mask = fig.crop(HEAD)
headm = np.asarray(head_mask).copy(); headm[800:, :] = 0                 # cut just below the collar ring
head_mask = Image.fromarray(headm).filter(ImageFilter.MinFilter(3))
rgba = art.crop(HEAD).convert('RGBA'); rgba.putalpha(head_mask)
outline = Image.new('RGBA', rgba.size, (18, 8, 24, 255)); outline.putalpha(head_mask.filter(ImageFilter.MaxFilter(25)))
icon = Image.alpha_composite(outline, rgba)
bb = icon.getbbox(); icon = icon.crop(bb)
s = 244 / max(icon.size)
icon = icon.resize((int(icon.width * s), int(icon.height * s)), Image.LANCZOS)
out = Image.new('RGBA', (256, 256), (0, 0, 0, 0)); out.alpha_composite(icon, ((256 - icon.width) // 2, (256 - icon.height) // 2))
out.save(f'{dst}/TraitIcon.png')

if preview:
    tiles = [Image.open(f'{dst}/{n}.png').convert('RGBA') for n in ('Portrait', 'PortraitLocked', 'PortraitGameplay', 'TraitIcon')]
    small = out.resize((64, 64), Image.LANCZOS)
    sheet = Image.new('RGBA', (416 * 2 + 256 * 2 + 64 + 50, 400), (60, 56, 64, 255)); x = 0
    for t in tiles + [small]:
        sheet.alpha_composite(t, (x, 0)); x += t.width + 10
    sheet.save(preview)
print('wrote Portrait.png, PortraitLocked.png, PortraitGameplay.png, TraitIcon.png')
