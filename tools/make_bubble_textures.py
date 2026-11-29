"""Draw the Last Grain bubble textures the mod ships (no game assets).

Usage: python -I tools/make_bubble_textures.py assets
BubbleRing.png: ground ring with clock ticks and hourglass runes (rotates slowly).
BubbleRune.png: the inner hourglass sigil (rotates the other way).
BubbleDome.png: vertical gradient for the dome; Unity's sphere maps V from the bottom pole (0) to the top (1), so a
bright band around V = 0.5 (the ground line) and a faint top look like a fresnel rim from the game's top-down camera.
"""
import math
import sys

from PIL import Image, ImageDraw, ImageFilter

out = sys.argv[1]
S = 1024
VIOLET = (178, 102, 255)
GOLD = (255, 214, 110)


def glow(layer, radius, strength=2):
    g = layer.filter(ImageFilter.GaussianBlur(radius))
    base = Image.new('RGBA', layer.size, (0, 0, 0, 0))
    for _ in range(strength):
        base = Image.alpha_composite(base, g)
    return Image.alpha_composite(base, layer)


def hourglass(d, cx, cy, h, col, w):
    t = h / 2
    pts = [(cx - t * 0.6, cy - t), (cx + t * 0.6, cy - t), (cx, cy), (cx + t * 0.6, cy + t), (cx - t * 0.6, cy + t), (cx, cy)]
    d.line(pts + [pts[0]], fill=col, width=w, joint='curve')
    d.line([(cx - t * 0.8, cy - t), (cx + t * 0.8, cy - t)], fill=col, width=w + 2)
    d.line([(cx - t * 0.8, cy + t), (cx + t * 0.8, cy + t)], fill=col, width=w + 2)


def ring():
    img = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = S / 2
    def circ(r, col, w):
        d.ellipse([c - r, c - r, c + r, c + r], outline=col, width=w)
    circ(c * 0.97, VIOLET + (255,), 14)
    circ(c * 0.90, GOLD + (230,), 5)
    circ(c * 0.80, VIOLET + (150,), 3)
    for i in range(60):
        a = 2 * math.pi * i / 60
        r0, r1 = (c * 0.81, c * 0.89) if i % 5 == 0 else (c * 0.85, c * 0.89)
        d.line([(c + r0 * math.cos(a), c + r0 * math.sin(a)), (c + r1 * math.cos(a), c + r1 * math.sin(a))],
               fill=GOLD + (255 if i % 5 == 0 else 170,), width=6 if i % 5 == 0 else 3)
    for i in range(4):
        a = 2 * math.pi * i / 4 + math.pi / 4
        hourglass(d, c + c * 0.935 * math.cos(a), c + c * 0.935 * math.sin(a), 34, GOLD + (255,), 4)
    # faint inner fill so the ground inside reads as "inside the bubble"
    fill = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    ImageDraw.Draw(fill).ellipse([c * 0.04, c * 0.04, S - c * 0.04, S - c * 0.04], fill=VIOLET + (38,))
    img = Image.alpha_composite(fill.filter(ImageFilter.GaussianBlur(30)), img)
    return glow(img, 10)


def rune():
    img = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    c = S / 2
    r = c * 0.42
    d.ellipse([c - r, c - r, c + r, c + r], outline=GOLD + (220,), width=6)
    for i in range(3):
        a0 = 120 * i
        d.arc([c - r * 1.18, c - r * 1.18, c + r * 1.18, c + r * 1.18], a0 + 10, a0 + 100, fill=VIOLET + (200,), width=8)
    hourglass(d, c, c, r * 1.2, GOLD + (255,), 9)
    return glow(img, 8)


def dome():
    w, h = 16, 512
    img = Image.new('RGBA', (w, h))
    px = img.load()
    for y in range(h):
        v = 1 - y / (h - 1)                      # PNG row 0 is the top (V = 1)
        rim = math.exp(-((abs(v - 0.5)) / 0.09) ** 2)
        a = 0.05 + 0.55 * rim
        col = tuple(int(VIOLET[i] * (1 - 0.35 * rim) + 255 * 0.35 * rim) for i in range(3))
        for x in range(w):
            px[x, y] = col + (int(a * 255),)
    return img


ring().save(f'{out}/BubbleRing.png')
rune().save(f'{out}/BubbleRune.png')
dome().save(f'{out}/BubbleDome.png')
print('wrote BubbleRing.png, BubbleRune.png, BubbleDome.png')
