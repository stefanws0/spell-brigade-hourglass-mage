"""White brush-stroke masks for the Last Grain dial (0.5.0), in the style of the game's own magic-circle runes:
hand-drawn white strokes with rough, tapered edges on transparent; the game's MagicGlow shader colours them in game.

Usage: python -I tools/make_dial_masks.py assets
DialTicks.png      1024²  ring of 60 brushy ticks (every fifth long) between two rough circles
DialNum01..12.png   256²  Roman numerals built from brush strokes (I, V, X), like the runes
DialHandHour.png  128x512, DialHandMinute.png 96x640   hands, pivot near the bottom centre
DialGear.png        256²  gear cap
"""
import math
import random
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter

out = sys.argv[1]
random.seed(23)


def rough(mask, amount=2.2, grain=3):
    """Brushy edge: jitter the outline with blurred noise, then re-threshold softly."""
    w, h = mask.size
    noise = Image.effect_noise((w, h), 90).filter(ImageFilter.GaussianBlur(grain))
    soft = mask.filter(ImageFilter.GaussianBlur(amount))
    mixed = ImageChops.add(soft, noise.point(lambda v: int((v - 128) * 0.55) if v > 128 else 0))
    mixed = ImageChops.subtract(mixed, noise.point(lambda v: int((128 - v) * 0.55) if v < 128 else 0))
    return mixed.point(lambda v: 0 if v < 110 else (255 if v > 150 else int((v - 110) * 255 / 40)))


def stroke(d, p0, p1, w0, w1, steps=24):
    """A tapered brush stroke from p0 (width w0) to p1 (width w1) with a slight wobble."""
    (x0, y0), (x1, y1) = p0, p1
    dx, dy = x1 - x0, y1 - y0
    L = math.hypot(dx, dy) or 1
    nx, ny = -dy / L, dx / L
    left, right = [], []
    phase = random.uniform(0, 6.28)
    for i in range(steps + 1):
        t = i / steps
        # brush: thick quickly, thin at the end, a little wobble
        w = (w0 + (w1 - w0) * t) * (0.65 + 0.35 * math.sin(math.pi * min(1, t * 1.3))) + 1
        wob = math.sin(phase + t * 5) * 1.2
        cx, cy = x0 + dx * t + nx * wob, y0 + dy * t + ny * wob
        left.append((cx + nx * w / 2, cy + ny * w / 2))
        right.append((cx - nx * w / 2, cy - ny * w / 2))
    d.polygon(left + right[::-1], fill=255)


def save(mask, name, glow=True):
    img = Image.new('RGBA', mask.size, (255, 255, 255, 0))
    a = mask
    if glow:  # a faint halo like the game's masks have
        a = ImageChops.lighter(mask, mask.filter(ImageFilter.GaussianBlur(6)).point(lambda v: int(v * 0.35)))
    img.putalpha(a)
    img.save(f'{out}/{name}.png')


# ---------- ticks ring ----------
S = 1024
c = S / 2
m = Image.new('L', (S, S), 0)
d = ImageDraw.Draw(m)
for r, w in ((0.955, 9), (0.80, 5)):
    rr = c * r
    for k in range(180):  # a circle drawn as many short overlapping strokes reads as a brush line
        a0, a1 = 2 * math.pi * k / 180, 2 * math.pi * (k + 1.4) / 180
        stroke(d, (c + math.cos(a0) * rr, c + math.sin(a0) * rr), (c + math.cos(a1) * rr, c + math.sin(a1) * rr), w, w * 0.8, 3)
for i in range(60):
    a = math.radians(i * 6 - 90)
    big = i % 5 == 0
    r0, r1 = c * (0.83 if big else 0.865), c * 0.935
    stroke(d, (c + math.cos(a) * r0, c + math.sin(a) * r0), (c + math.cos(a) * r1, c + math.sin(a) * r1), 13 if big else 7, 5 if big else 3)
save(rough(m), 'DialTicks')

# ---------- numerals from strokes ----------
def glyph(d, ch, x, y, h):
    w = h * 0.42
    if ch == 'I':
        stroke(d, (x, y), (x + random.uniform(-2, 2), y + h), 22, 14)
        return h * 0.32
    if ch == 'V':
        stroke(d, (x - w / 2, y), (x, y + h), 20, 12)
        stroke(d, (x + w / 2, y), (x, y + h), 16, 10)
        return w * 1.15
    if ch == 'X':
        stroke(d, (x - w / 2, y), (x + w / 2, y + h), 20, 12)
        stroke(d, (x + w / 2, y), (x - w / 2, y + h), 16, 10)
        return w * 1.15


NUMS = ['XII', 'I', 'II', 'III', 'IV', 'V', 'VI', 'VII', 'VIII', 'IX', 'X', 'XI']
for i, n in enumerate(NUMS):
    G = 256
    m = Image.new('L', (G * 2, G), 0)
    d = ImageDraw.Draw(m)
    h = G * 0.62
    widths = []
    for ch in n:
        widths.append({'I': h * 0.32, 'V': h * 0.42 * 1.15, 'X': h * 0.42 * 1.15}[ch])
    x = G - sum(widths) / 2
    for ch, wd in zip(n, widths):
        glyph(d, ch, x + wd / 2, G * 0.19, h)
        x += wd
    # brush serifs: a bar over and under the whole numeral
    stroke(d, (G - sum(widths) / 2 - 8, G * 0.17), (G + sum(widths) / 2 + 8, G * 0.17 + random.uniform(-3, 3)), 9, 5)
    stroke(d, (G - sum(widths) / 2 - 8, G * 0.83), (G + sum(widths) / 2 + 8, G * 0.83 + random.uniform(-3, 3)), 9, 5)
    m = rough(m)
    bb = m.getbbox()
    cx = (bb[0] + bb[2]) / 2
    m = m.crop((int(cx - G / 2), 0, int(cx + G / 2), G))
    save(m, f'DialNum{(i if i else 12):02d}')

# ---------- hands ----------
def hand(w, h, name):
    m = Image.new('L', (w, h), 0)
    d = ImageDraw.Draw(m)
    cx, base = w / 2, h - w * 0.5
    stroke(d, (cx, base), (cx, h * 0.18), w * 0.2, w * 0.12)
    # spade tip drawn as two curved strokes meeting at the point
    stroke(d, (cx - w * 0.34, h * 0.2), (cx, 8), w * 0.22, w * 0.06)
    stroke(d, (cx + w * 0.34, h * 0.2), (cx, 8), w * 0.22, w * 0.06)
    stroke(d, (cx - w * 0.34, h * 0.2), (cx + w * 0.34, h * 0.2), w * 0.16, w * 0.16)
    d.ellipse([cx - w * 0.28, base - w * 0.28, cx + w * 0.28, base + w * 0.28], outline=255, width=int(w * 0.12))
    save(rough(m, 1.6, 2), name)


hand(128, 512, 'DialHandHour')
hand(96, 640, 'DialHandMinute')

# ---------- gear ----------
G = 256
m = Image.new('L', (G, G), 0)
d = ImageDraw.Draw(m)
pts = []
for k in range(40):
    a = 2 * math.pi * k / 40
    r = G * (0.46 if (k % 4) in (1, 2) else 0.37)
    pts.append((G / 2 + math.cos(a) * r, G / 2 + math.sin(a) * r))
d.polygon(pts, fill=255)
d.ellipse([G * 0.4, G * 0.4, G * 0.6, G * 0.6], fill=0)
save(rough(m, 1.6, 2), 'DialGear')
print('wrote DialTicks, DialNum01..12, DialHandHour, DialHandMinute, DialGear')
