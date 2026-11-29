"""Paint the Last Grain clock-dial textures (no game assets): soft, saturated, hand-painted look.

Usage: python -I tools/make_clock_textures.py assets
ClockFace.png      1024²  violet radial disc, darker painted rim band, 60 gold ticks, brush texture, soft edge
ClockRim.png        512²  soft violet glow band (pulses at runtime)
Numeral01..12.png   160²  gold Roman numerals with a dark outline and a painted highlight (fade in one by one)
HandHour.png    128x512   hour hand, pivot at the bottom centre
HandMinute.png  96x640    minute hand, pivot at the bottom centre
ClockGear.png       256²  gold gear cap for the pivot
"""
import math
import random
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

out = sys.argv[1]
random.seed(11)
VIO_DEEP = (58, 22, 112)
VIO = (128, 68, 220)
VIO_LIGHT = (196, 150, 255)
GOLD = (246, 188, 72)
GOLD_HI = (255, 236, 160)
GOLD_SH = (150, 88, 24)
INK = (34, 14, 44)
FONT = 'C:/Windows/Fonts/cambriab.ttf'


def radial(size, stops, alpha_stops):
    """RGBA disc: colour and alpha interpolated over normalised radius stops [(r, value)]."""
    img = Image.new('RGBA', (size, size))
    px = img.load()
    c = (size - 1) / 2

    def lerp(stops_, r):
        for (r0, v0), (r1, v1) in zip(stops_, stops_[1:]):
            if r0 <= r <= r1:
                t = (r - r0) / (r1 - r0)
                if isinstance(v0, tuple):
                    return tuple(int(v0[i] + (v1[i] - v0[i]) * t) for i in range(3))
                return v0 + (v1 - v0) * t
        return stops_[-1][1]

    for y in range(size):
        for x in range(size):
            r = math.hypot(x - c, y - c) / c
            col = lerp(stops, min(r, 1.0))
            a = lerp(alpha_stops, min(r, 1.0)) if r <= 1 else 0
            px[x, y] = col + (int(max(0, min(1, a)) * 255),)
    return img


def brush_strokes(size, n, colors, alpha, width=(10, 30), length=(60, 220), blur=8, circular=True):
    """Soft curved strokes like a painted backdrop; circular=True follows the dial's circles."""
    layer = Image.new('RGBA', (size, size), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    c = size / 2
    for _ in range(n):
        col = random.choice(colors) + (alpha,)
        w = random.randint(*width)
        if circular:
            r = c * random.uniform(0.1, 0.95)
            a0 = random.uniform(0, 360)
            span = random.uniform(10, 40)
            box = [c - r, c - r, c + r, c + r]
            d.arc(box, a0, a0 + span, fill=col, width=w)
        else:
            x, y = random.uniform(0, size), random.uniform(0, size)
            L = random.uniform(*length)
            a = random.uniform(0, math.pi)
            d.line([(x, y), (x + math.cos(a) * L, y + math.sin(a) * L)], fill=col, width=w)
    return layer.filter(ImageFilter.GaussianBlur(blur))


def outlined(draw_fn, size, ink=INK, ink_w=10, glow=None):
    """Draws a shape mask with draw_fn, then: dark ink outline, gold body with a top-left painted highlight."""
    mask = Image.new('L', size, 0)
    draw_fn(ImageDraw.Draw(mask))
    ink_mask = mask.filter(ImageFilter.MaxFilter(ink_w | 1)).filter(ImageFilter.GaussianBlur(1.2))
    body = Image.new('RGBA', size, GOLD + (255,))
    # shading: lighter towards the top, darker towards the bottom, plus a soft highlight streak
    shade = Image.linear_gradient('L').resize(size)
    dark = Image.new('RGBA', size, GOLD_SH + (255,))
    body = Image.composite(dark, body, shade.point(lambda v: int(v * 0.55)))
    hi = Image.new('RGBA', size, GOLD_HI + (255,))
    hi_mask = ImageChops.subtract(mask, mask.transform(size, Image.AFFINE, (1, 0, 4, 0, 1, 6))).filter(ImageFilter.GaussianBlur(2))
    body = Image.composite(hi, body, hi_mask.point(lambda v: int(v * 0.9)))
    out_img = Image.new('RGBA', size, (0, 0, 0, 0))
    if glow is not None:
        g = Image.new('RGBA', size, glow + (0,))
        g.putalpha(mask.filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.GaussianBlur(10)).point(lambda v: int(v * 0.6)))
        out_img = Image.alpha_composite(out_img, g)
    ink_layer = Image.new('RGBA', size, ink + (255,))
    ink_layer.putalpha(ink_mask)
    out_img = Image.alpha_composite(out_img, ink_layer)
    body.putalpha(mask.filter(ImageFilter.GaussianBlur(0.8)))
    return Image.alpha_composite(out_img, body)


# ---------- face ----------
S = 1024
face = radial(S, [(0, VIO_LIGHT), (0.55, VIO), (0.82, VIO_DEEP), (0.9, (40, 14, 80)), (1, (90, 50, 170))],
              [(0, 0.30), (0.6, 0.42), (0.84, 0.75), (0.93, 0.85), (0.985, 0.25), (1, 0)])
strokes = brush_strokes(S, 260, [VIO_LIGHT, VIO, (90, 40, 170), (170, 120, 240)], 60, width=(6, 22), blur=5)
strokes.putalpha(ImageChops.multiply(strokes.split()[3], face.split()[3].point(lambda v: min(255, v * 2))))
face = Image.alpha_composite(face, strokes)
# painted rim band: darker ring with lighter inner and outer edges
band = Image.new('RGBA', (S, S), (0, 0, 0, 0))
bd = ImageDraw.Draw(band)
c = S / 2
for r, col, w in ((0.955, (36, 12, 72, 200), 28), (0.915, (150, 100, 235, 120), 5), (0.985, (190, 150, 255, 110), 6)):
    rr = c * r
    bd.ellipse([c - rr, c - rr, c + rr, c + rr], outline=col, width=w)
face = Image.alpha_composite(face, band.filter(ImageFilter.GaussianBlur(2)))
# 60 ticks, every fifth longer
ticks = Image.new('RGBA', (S, S), (0, 0, 0, 0))
for i in range(60):
    a = math.radians(i * 6 - 90)
    big = i % 5 == 0
    r0, r1 = c * (0.835 if big else 0.86), c * 0.895
    w = 9 if big else 5

    def draw(d, a=a, r0=r0, r1=r1, w=w):
        d.line([(c + math.cos(a) * r0, c + math.sin(a) * r0), (c + math.cos(a) * r1, c + math.sin(a) * r1)], fill=255, width=w)
    ticks = Image.alpha_composite(ticks, outlined(draw, (S, S), ink_w=5))
face = Image.alpha_composite(face, ticks)
face.save(f'{out}/ClockFace.png')

# ---------- rim glow ----------
R = 512
rim = Image.new('RGBA', (R, R), (0, 0, 0, 0))
rd = ImageDraw.Draw(rim)
cc = R / 2
rd.ellipse([cc - cc * 0.93, cc - cc * 0.93, cc + cc * 0.93, cc + cc * 0.93], outline=VIO_LIGHT + (255,), width=18)
rim = rim.filter(ImageFilter.GaussianBlur(14))
core = Image.new('RGBA', (R, R), (0, 0, 0, 0))
ImageDraw.Draw(core).ellipse([cc - cc * 0.93, cc - cc * 0.93, cc + cc * 0.93, cc + cc * 0.93], outline=(235, 215, 255, 200), width=4)
rim = Image.alpha_composite(rim, core.filter(ImageFilter.GaussianBlur(2)))
rim.save(f'{out}/ClockRim.png')

# ---------- numerals ----------
NUMS = ['XII', 'I', 'II', 'III', 'IV', 'V', 'VI', 'VII', 'VIII', 'IX', 'X', 'XI']
font = ImageFont.truetype(FONT, 92)
for i, n in enumerate(NUMS):
    size = (220, 160)

    def draw(d, n=n):
        bb = d.textbbox((0, 0), n, font=font)
        w, h = bb[2] - bb[0], bb[3] - bb[1]
        d.text(((size[0] - w) / 2 - bb[0], (size[1] - h) / 2 - bb[1]), n, font=font, fill=255)
    img = outlined(draw, size, ink_w=11, glow=(150, 90, 255))
    img.save(f'{out}/Numeral{(i if i else 12):02d}.png')

# ---------- hands (pivot at the bottom centre of the image) ----------
def hand(w, h, tip, name):
    def draw(d):
        cx = w / 2
        shaft_w = w * 0.16
        base = h - w * 0.5
        d.rounded_rectangle([cx - shaft_w / 2, h * tip, cx + shaft_w / 2, base], radius=int(shaft_w / 2), fill=255)
        # ornamental head: a leaf/spade
        top = h * tip
        d.polygon([(cx, 6), (cx + w * 0.38, top + w * 0.15), (cx, top + w * 0.55), (cx - w * 0.38, top + w * 0.15)], fill=255)
        # counterweight ring near the pivot
        d.ellipse([cx - w * 0.3, base - w * 0.3, cx + w * 0.3, base + w * 0.3], fill=255)
    img = outlined(draw, (w, h), ink_w=9, glow=(160, 100, 255))
    img.save(f'{out}/{name}.png')


hand(128, 512, 0.22, 'HandHour')
hand(96, 640, 0.14, 'HandMinute')

# ---------- gear cap ----------
G = 256


def gear(d):
    cg = G / 2
    pts = []
    teeth = 10
    for k in range(teeth * 4):
        a = 2 * math.pi * k / (teeth * 4)
        r = G * (0.46 if (k % 4) in (1, 2) else 0.38)
        pts.append((cg + math.cos(a) * r, cg + math.sin(a) * r))
    d.polygon(pts, fill=255)


g = outlined(gear, (G, G), ink_w=11)
hole = Image.new('RGBA', (G, G), (0, 0, 0, 0))
ImageDraw.Draw(hole).ellipse([G * 0.4, G * 0.4, G * 0.6, G * 0.6], fill=INK + (255,))
g = Image.alpha_composite(g, hole)
gem = Image.new('RGBA', (G, G), (0, 0, 0, 0))
ImageDraw.Draw(gem).ellipse([G * 0.44, G * 0.44, G * 0.56, G * 0.56], fill=VIO_LIGHT + (255,))
g = Image.alpha_composite(g, gem.filter(ImageFilter.GaussianBlur(1)))
g.save(f'{out}/ClockGear.png')
print('wrote ClockFace, ClockRim, Numeral01..12, HandHour, HandMinute, ClockGear')

# ---------- particle grain: soft glow with a bright core (used for every particle the mod spawns) ----------
P = 64
grain = Image.new('RGBA', (P, P), (0, 0, 0, 0))
gd = ImageDraw.Draw(grain)
gd.ellipse([P * 0.18, P * 0.18, P * 0.82, P * 0.82], fill=(255, 255, 255, 150))
grain = grain.filter(ImageFilter.GaussianBlur(6))
core = Image.new('RGBA', (P, P), (0, 0, 0, 0))
ImageDraw.Draw(core).ellipse([P * 0.36, P * 0.36, P * 0.64, P * 0.64], fill=(255, 255, 255, 255))
grain = Image.alpha_composite(grain, core.filter(ImageFilter.GaussianBlur(2)))
grain.save(f'{out}/Grain.png')
print('wrote Grain')
