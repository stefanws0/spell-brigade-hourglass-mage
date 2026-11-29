"""Textures for the Unity VFX bundle (0.6.0), all drawn here (nothing of the game):
SoftGround.png 512²  glow fading inward from the rim (stand-in for the game's ps_circle_innerfade_light)
RimRing.png    512²  soft glowing ring (stand-in for MagicCircleEdge)
SandFlipbook.png 256² 4x4 sand grains (rounded, faceted, a few sparkly), white on transparent
Sparkle.png    256²  2x2 four-point star flipbook (twinkle frames)
Also copies the dial masks and Grain.png from assets/.
Usage: python -I tools/make_vfx_textures.py <repo>
"""
import math, random, shutil, sys
from PIL import Image, ImageDraw, ImageFilter

repo = sys.argv[1]
out = f'{repo}/unity/HourglassVfx/Assets/Textures'
random.seed(7)


def save(alpha, name):
    img = Image.new('RGBA', alpha.size, (255, 255, 255, 0))
    img.putalpha(alpha)
    img.save(f'{out}/{name}.png')


S = 512
c = (S - 1) / 2
g = Image.new('L', (S, S))
r = Image.new('L', (S, S))
gp, rp = g.load(), r.load()
for y in range(S):
    for x in range(S):
        d = math.hypot(x - c, y - c) / c
        gp[x, y] = int(255 * (0 if d > 1 else (0.18 + 0.82 * d ** 3) * min(1, (1 - d) * 40)))
        rp[x, y] = int(255 * math.exp(-((d - 0.93) / 0.035) ** 2))
save(g, 'SoftGround')
save(r.filter(ImageFilter.GaussianBlur(1.5)), 'RimRing')

# sand flipbook
G = 64
sand = Image.new('L', (G * 4, G * 4))
d = ImageDraw.Draw(sand)
for k in range(16):
    ox, oy = (k % 4) * G, (k // 4) * G
    n = random.randint(6, 9)
    rad = random.uniform(13, 20)
    pts = []
    for i in range(n):
        a = 2 * math.pi * i / n + random.uniform(-0.25, 0.25)
        rr = rad * random.uniform(0.75, 1.05)
        pts.append((ox + G / 2 + math.cos(a) * rr, oy + G / 2 + math.sin(a) * rr * random.uniform(0.75, 1)))
    d.polygon(pts, fill=230)
    d.ellipse([ox + G / 2 - rad * 0.35, oy + G / 2 - rad * 0.55, ox + G / 2 + rad * 0.05, oy + G / 2 - rad * 0.15], fill=255)
sand = sand.filter(ImageFilter.GaussianBlur(1.2))
save(sand, 'SandFlipbook')

# sparkle flipbook: 4 twinkle frames
H = 128
sp = Image.new('L', (H * 2, H * 2))
spx = sp.load()
for k, (scale, glow) in enumerate([(0.55, 0.6), (1.0, 1.0), (0.75, 0.8), (0.35, 0.45)]):
    ox, oy = (k % 2) * H, (k // 2) * H
    for y in range(H):
        for x in range(H):
            dx, dy = (x - H / 2 + 0.5) / (H / 2), (y - H / 2 + 0.5) / (H / 2)
            # four thin rays + a round core
            ray = max(math.exp(-(dy / 0.06) ** 2) * max(0, 1 - abs(dx) / scale),
                      math.exp(-(dx / 0.06) ** 2) * max(0, 1 - abs(dy) / scale))
            core = math.exp(-(dx * dx + dy * dy) / (0.05 * scale)) * glow
            spx[ox + x, oy + y] = int(255 * min(1, ray + core))
save(sp, 'Sparkle')

for n in ['DialTicks', 'DialGear', 'DialHandHour', 'DialHandMinute', 'Grain'] + [f'DialNum{i:02d}' for i in range(1, 13)]:
    shutil.copy(f'{repo}/assets/{n}.png', f'{out}/{n}.png')
print('textures written to', out)
