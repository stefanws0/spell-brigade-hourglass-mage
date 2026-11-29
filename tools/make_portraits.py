"""Turn the Blender renders into the four sprites the mod ships (game-style backgrounds and sizes).

Usage: python -I tools/make_portraits.py <dir with portrait_raw.png + icon_raw.png> <assets dir>
Writes Portrait.png (416x386, character select), PortraitLocked.png (416x386 silhouette), PortraitGameplay.png
(256x256, in-run player list) and TraitIcon.png (256x256, the icon next to TRAITS), like Eugenie's sprites.
"""
import random
import sys

from PIL import Image, ImageDraw, ImageFilter

src, dst = sys.argv[1], sys.argv[2]
random.seed(7)


def gradient(w, h, top, bottom, noise=10):
    img = Image.new('RGBA', (w, h))
    d = ImageDraw.Draw(img)
    for y in range(h):
        t = y / max(1, h - 1)
        d.line([(0, y), (w, y)], fill=tuple(int(top[i] + (bottom[i] - top[i]) * t) for i in range(3)) + (255,))
    # soft brush-stroke texture like the game's painted backgrounds
    strokes = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    sd = ImageDraw.Draw(strokes)
    for _ in range(60):
        x, y = random.randint(-w // 2, w), random.randint(0, h)
        c = random.randint(-noise, noise)
        col = tuple(max(0, min(255, v + c)) for v in (top if y < h / 2 else bottom)) + (70,)
        sd.line([(x, y), (x + random.randint(80, 260), y - random.randint(10, 60))], fill=col, width=random.randint(8, 22))
    return Image.alpha_composite(img, strokes.filter(ImageFilter.GaussianBlur(6)))


raw = Image.open(f'{src}/portrait_raw.png').convert('RGBA')
fig = raw.resize((416, 386), Image.LANCZOS)
main = gradient(416, 386, (112, 52, 158), (52, 18, 86))
main.alpha_composite(fig)
main.save(f'{dst}/Portrait.png')

alpha = fig.split()[3].point(lambda a: 255 if a > 5 else 0).filter(ImageFilter.MaxFilter(15)).filter(ImageFilter.MinFilter(15))
sil = Image.new('RGBA', fig.size, (6, 6, 8, 255))
locked = gradient(416, 386, (52, 52, 56), (28, 28, 31), noise=6)
locked.paste(sil, (0, 0), alpha)
locked.save(f'{dst}/PortraitLocked.png')

square = Image.alpha_composite(gradient(386, 386, (112, 52, 158), (52, 18, 86)), raw.resize((416, 386), Image.LANCZOS).crop((10, 0, 396, 386)))
square.resize((256, 256), Image.LANCZOS).save(f'{dst}/PortraitGameplay.png')

icon = Image.open(f'{src}/icon_raw.png').convert('RGBA')
bbox = icon.getbbox()
icon = icon.crop(bbox)
s = 240 / max(icon.size)
icon = icon.resize((max(1, int(icon.width * s)), max(1, int(icon.height * s))), Image.LANCZOS)
out = Image.new('RGBA', (256, 256), (0, 0, 0, 0))
out.alpha_composite(icon, ((256 - icon.width) // 2, (256 - icon.height) // 2))
out.save(f'{dst}/TraitIcon.png')
print('wrote Portrait.png, PortraitLocked.png, PortraitGameplay.png, TraitIcon.png')
