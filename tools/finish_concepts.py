"""Bloom, labels and a contact sheet for the Last Grain concept renders.

Usage: python -I tools/finish_concepts.py <dir with *_raw.png>
Writes <n>_<name>.png (bloomed), <n>_<name>.jpg (for the repo) and contact_sheet.jpg.
"""
import glob
import os
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

d = sys.argv[1]
TITLES = {'1': 'Clock Dial', '2': 'Sand Vortex', '3': 'Glass Bubble', '4': 'Giant Hourglass', '5': 'Clockwork Ring', '6': 'Time Echo'}


def bloom(img):
    bright = img.point(lambda v: max(0, v - 150) * 2.4)
    glow = Image.new('RGB', img.size)
    for r, k in ((6, 0.9), (18, 0.7), (45, 0.5)):
        g = bright.filter(ImageFilter.GaussianBlur(r)).point(lambda v, k=k: int(v * k))
        glow = ImageChops.add(glow, g)
    return ImageChops.add(img, glow)


def font(size):
    for f in ('C:/Windows/Fonts/segoeuib.ttf', 'C:/Windows/Fonts/arialbd.ttf'):
        if os.path.exists(f):
            return ImageFont.truetype(f, size)
    return ImageFont.load_default()


done = []
for raw in sorted(glob.glob(os.path.join(d, '*_raw.png'))):
    base = os.path.basename(raw)[:-8]
    img = bloom(Image.open(raw).convert('RGB'))
    n = base.split('_')[0]
    dr = ImageDraw.Draw(img)
    dr.text((34, 26), f'{n}. {TITLES[n]}', font=font(54), fill=(255, 240, 210), stroke_width=4, stroke_fill=(20, 10, 30))
    img.save(os.path.join(d, base + '.png'))
    img.save(os.path.join(d, base + '.jpg'), quality=82, optimize=True)
    done.append(img)
    print(base, os.path.getsize(os.path.join(d, base + '.jpg')) // 1024, 'KB')

cols = 3
rows = (len(done) + cols - 1) // cols
tw, th = 800, 500
sheet = Image.new('RGB', (tw * cols, th * rows), (16, 12, 22))
for i, img in enumerate(done):
    sheet.paste(img.resize((tw, th), Image.LANCZOS), ((i % cols) * tw, (i // cols) * th))
sheet.save(os.path.join(d, 'contact_sheet.jpg'), quality=85, optimize=True)
print('contact_sheet.jpg', os.path.getsize(os.path.join(d, 'contact_sheet.jpg')) // 1024, 'KB')
