"""Borrowed Time placeholder art (0.7.0) and a check render of the in-game clock and burst.

Usage: python -I tools/make_borrowed_time_art.py
  assets/BorrowedTimeIcon.png                     256x256 spell icon (select screen): gold pocket clock, violet sand,
                                                  a sand bolt; dark outline like TraitIcon.png
  docs/concepts/borrowed-time/clock_check.png     the overhead clock as Spell/OverheadClock.cs builds it, drawn from the
                                                  same masks (DialTicks, DialHandMinute, DialGear) and Sunlit gold
                                                  colours, at several hand/fill states, plus the burst ring frames.
The MagicGlow shader is approximated as tint x mask + glow added (good enough to judge shape, size and readability).
"""
import math
import os

from PIL import Image, ImageChops, ImageDraw, ImageFilter

A = 'assets'
OUT = 'docs/concepts/borrowed-time'
os.makedirs(OUT, exist_ok=True)

# Sunlit gold (Core/DialPalette.cs)
FACE_TINT, FACE_GLOW = (1.0, 0.84, 0.38), (0.22, 0.16, 0.04)
RIM_TINT, RIM_GLOW = (1.0, 0.86, 0.42), (0.38, 0.30, 0.10)
HAND_TINT, HAND_GLOW = (0.88, 0.79, 0.48), (0.40, 0.32, 0.14)
GOLD = (255, 214, 110)
YELLOW = (255, 209, 46)  # OverheadClock.Yellow (1, 0.82, 0.18)
VIOLET = (178, 102, 255)


def glow_layer(mask, tint, glow, alpha):
    """mask: L/RGBA white-on-transparent -> RGBA tinted, with the glow added and alpha scaled."""
    a = mask.split()[-1] if mask.mode == 'RGBA' else mask
    r, g, b = [min(255, int(255 * (t + gl))) for t, gl in zip(tint, glow)]
    col = Image.new('RGBA', mask.size, (r, g, b, 0))
    col.putalpha(a.point(lambda v: int(v * alpha)))
    return col


def overhead_clock(px, progress, fill, alpha=1.0):
    """The clock face as Spell/OverheadClock.cs draws it (0.7.3): dark rim r 0.5, cream face r 0.43, yellow bank pie
    r 0.43 (90 %), 12 dark ticks (outer 0.41; 0.07 x 0.04, big 0.13 x 0.075 at 12/3/6/9), dark minute hand 0.075 wide
    0.34 long with a 0.06 tail, clockwise with progress, cap r 0.065 with a yellow dot r 0.03."""
    SS = 4
    s = px * SS
    c = Image.new('RGBA', (s, s), (0, 0, 0, 0))
    cx = cy = s / 2
    DARKC, FACE, BANK, YEL = (43, 28, 15), (255, 242, 199), (255, 194, 41), (255, 209, 46)

    def layer(draw_fn, rgb, a=255):
        m = Image.new('L', (s, s), 0)
        draw_fn(ImageDraw.Draw(m))
        col = Image.new('RGBA', (s, s), rgb + (0,))
        col.putalpha(m.point(lambda v: int(v * a / 255 * alpha)))
        c.alpha_composite(col)

    def circ(r):
        return (cx - r * s, cy - r * s, cx + r * s, cy + r * s)

    def rot(x, y, ang):
        return (cx + (x * math.cos(ang) + y * math.sin(ang)) * s, cy - (-x * math.sin(ang) + y * math.cos(ang)) * s)
    layer(lambda d: d.ellipse(circ(0.5), fill=255), DARKC)
    layer(lambda d: d.ellipse(circ(0.43), fill=255), FACE)
    if fill > 0:
        layer(lambda d: d.pieslice(circ(0.43), -90, -90 + 360 * fill, fill=255), BANK, int(255 * 0.9))

    def ticks(d):
        for k in range(12):
            big = k % 3 == 0
            ln, w = (0.13, 0.075) if big else (0.07, 0.04)
            a = k * math.pi / 6
            d.polygon([rot(-w / 2, 0.41 - ln, a), rot(-w / 2, 0.41, a), rot(w / 2, 0.41, a), rot(w / 2, 0.41 - ln, a)], fill=255)
    layer(ticks, DARKC)
    ang = 2 * math.pi * progress
    w, L, tail = 0.075, 0.34, 0.06
    tip = L - w * 0.9
    layer(lambda d: d.polygon([rot(-w / 2, -tail, ang), rot(-w / 2, tip, ang), rot(0, L, ang), rot(w / 2, tip, ang), rot(w / 2, -tail, ang)], fill=255), DARKC)
    layer(lambda d: d.ellipse(circ(0.065), fill=255), DARKC)
    layer(lambda d: d.ellipse(circ(0.03), fill=255), YEL)
    return c.resize((px, px), Image.LANCZOS)


def gear_img(px, angle=0.0, tint=(255, 209, 46)):
    """Spell/Logic/Shapes.Gear(8, 0.72, 1, 0.3) seen from above (0.7.3): flat yellow body over a dark outline copy 1.14x."""
    SS = 4
    s = px * SS
    im = Image.new('RGBA', (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    teeth, root, tip, hole = 8, 0.72, 1.0, 0.3

    def outline(k):
        pts = []
        for t in range(teeth):
            a0 = t * 2 * math.pi / teeth
            for frac, r in ((0, root), (0.18, tip), (0.47, tip), (0.65, root)):
                a = a0 + frac * 2 * math.pi / teeth + math.radians(angle)
                pts.append((s / 2 + math.sin(a) * r * k * s / 2 / 1.14, s / 2 - math.cos(a) * r * k * s / 2 / 1.14))
        return pts
    d.polygon(outline(1.14), fill=(43, 28, 15, 255))
    d.polygon(outline(1.0), fill=tint + (255,))
    hr = hole * s / 2 / 1.14
    d.ellipse((s / 2 - hr * 1.14, s / 2 - hr * 1.14, s / 2 + hr * 1.14, s / 2 + hr * 1.14), fill=(43, 28, 15, 255))
    d.ellipse((s / 2 - hr, s / 2 - hr, s / 2 + hr, s / 2 + hr), fill=(0, 0, 0, 0))
    return im.resize((px, px), Image.LANCZOS)


def enemy(w, h):
    """A dark green blob enemy, roughly a game slime seen from the game's camera angle."""
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.ellipse((w * 0.1, h * 0.25, w * 0.9, h * 0.98), fill=(58, 112, 64, 255), outline=(20, 36, 24, 255), width=4)
    d.ellipse((w * 0.3, h * 0.45, w * 0.42, h * 0.58), fill=(240, 240, 220, 255))
    d.ellipse((w * 0.58, h * 0.45, w * 0.70, h * 0.58), fill=(240, 240, 220, 255))
    return im


def ground(w, h):
    g = Image.new('RGBA', (w, h), (78, 92, 60, 255))
    noise = Image.effect_noise((w, h), 18).convert('L')
    g = Image.composite(g, Image.new('RGBA', (w, h), (66, 80, 52, 255)), noise.point(lambda v: 255 if v > 128 else 0))
    return g.filter(ImageFilter.GaussianBlur(1.5))


def check_sheet():
    # world scale: 1 m = 110 px; clock 0.9 m; slime ~1.1 m wide
    M = 110
    states = [(0.05, 0.0, 'just pinned'), (0.35, 0.15, '1 s, small bank'), (0.7, 0.55, '2 s, half lethal'),
              (0.95, 1.0, '2.9 s, burst will kill')]
    W, H = 4 * 260, 360
    sheet = ground(W, H)
    d = ImageDraw.Draw(sheet)
    for i, (p, f, label) in enumerate(states):
        x0 = i * 260 + 130
        e = enemy(int(1.1 * M), int(1.0 * M))
        sheet.alpha_composite(e, (x0 - e.width // 2, 330 - e.height))
        clk = overhead_clock(int(0.9 * M), p, f)
        sheet.alpha_composite(clk, (x0 - clk.width // 2, 330 - e.height - int(0.6 * M) - clk.height // 2 + 20))
        d.text((i * 260 + 8, 6), label, fill=(255, 245, 220))
    sheet.convert('RGB').save(f'{OUT}/clock_check.png')

    # cogwheel bolt: 0.6 m (BoltSize), spinning 720 deg/s; a trail like the game's projectile trails
    G = ground(4 * 200, 200)
    dg = ImageDraw.Draw(G)
    for i, ang in enumerate((0, 22, 45, 67)):
        x0 = i * 200 + 100
        for k in range(10):
            tr = Image.new('RGBA', (40, 40), (0, 0, 0, 0))
            ImageDraw.Draw(tr).ellipse((0, 0, 40, 40), fill=(255, 214, 90, int(120 * (1 - k / 10))))
            tr = tr.resize((max(4, 30 - 2 * k), max(4, 30 - 2 * k)))
            G.alpha_composite(tr, (x0 - 10 - k * 9 - tr.width // 2, 110 - tr.height // 2))
        g = gear_img(int(0.6 * 1.14 * M), ang)
        G.alpha_composite(g, (x0 - g.width // 2, 110 - g.height // 2))
        dg.text((i * 200 + 8, 6), f'cog bolt, {ang} deg', fill=(255, 245, 220))
    G.convert('RGB').save(f'{OUT}/bolt_check.png')

    # burst: ring from 0.15 to 1.0 of the 2.5 m radius over 0.55 s, flash in the first 0.35 s, sand
    frames = [0.0, 0.1, 0.25, 0.45]
    B = Image.new('RGBA', (4 * 300, 300), (0, 0, 0, 0))
    B.alpha_composite(ground(4 * 300, 300))
    edge = Image.new('L', (512, 512), 0)
    ImageDraw.Draw(edge).ellipse((10, 10, 502, 502), outline=255, width=26)
    edge = edge.filter(ImageFilter.GaussianBlur(6))
    soft = Image.new('L', (512, 512), 0)
    ImageDraw.Draw(soft).ellipse((60, 60, 452, 452), fill=255)
    soft = soft.filter(ImageFilter.GaussianBlur(60))
    rad = 2.5 * 50  # 50 px per m here, squashed vertically for the camera tilt
    import random
    random.seed(4)
    sand = [(random.uniform(0, 6.28), random.uniform(1.0, 3.2), random.uniform(1.5, 3.5)) for _ in range(36)]
    db = ImageDraw.Draw(B)
    for i, tt in enumerate(frames):
        t = tt / 0.55
        cx, cy = i * 300 + 150, 170
        grow = 1 - (1 - t) ** 3
        dia = 2 * rad * (0.15 + 0.85 * grow)
        ring = glow_layer(edge, RIM_TINT, tuple(2 * g for g in RIM_GLOW), 1 - t).resize((int(dia), int(dia * 0.55)))
        B.alpha_composite(ring, (int(cx - ring.width / 2), int(cy - ring.height / 2)))
        ft = min(1.0, t / 0.35)
        fd = rad * (0.6 + 0.6 * ft)
        flash = glow_layer(soft, FACE_TINT, tuple(2 * g for g in FACE_GLOW), (1 - ft) * 0.8).resize((int(fd), int(fd * 0.55)))
        B.alpha_composite(flash, (int(cx - flash.width / 2), int(cy - flash.height / 2)))
        for ang, sp, up in sand:
            x = cx + math.cos(ang) * sp * tt * 50
            y = cy - 30 - (up * tt - 0.5 * 9.8 * 0.9 * tt * tt) * 50 + math.sin(ang) * sp * tt * 25
            db.ellipse((x - 3, y - 3, x + 3, y + 3), fill=(222, 188, 92, 255))
        db.text((i * 300 + 8, 6), f'burst {tt:.2f} s', fill=(255, 245, 220))
    B.convert('RGB').save(f'{OUT}/burst_check.png')


def icon():
    S = 256
    im = Image.new('RGBA', (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    cx, cy, R = 128, 140, 92
    # outline + case
    d.ellipse((cx - R - 8, cy - R - 8, cx + R + 8, cy + R + 8), fill=(40, 22, 10, 255))
    d.rounded_rectangle((cx - 20, cy - R - 36, cx + 20, cy - R + 4), 8, fill=(40, 22, 10, 255))
    d.rounded_rectangle((cx - 14, cy - R - 30, cx + 14, cy - R + 2), 6, fill=(214, 156, 58, 255))
    d.ellipse((cx - R, cy - R, cx + R, cy + R), fill=(196, 132, 40, 255))
    d.ellipse((cx - R + 6, cy - R + 4, cx + R - 6, cy + R - 10), fill=(236, 182, 78, 255))
    # face
    r2 = R - 18
    d.ellipse((cx - r2, cy - r2, cx + r2, cy + r2), fill=(52, 26, 84, 255))
    # violet sand fill (the bank), clockwise from 12 to ~8
    d.pieslice((cx - r2 + 6, cy - r2 + 6, cx + r2 - 6, cy + r2 - 6), -90, 150, fill=(150, 84, 230, 255))
    sand = Image.effect_noise((S, S), 40).convert('L').point(lambda v: 255 if v > 160 else 0)
    spark = Image.new('RGBA', (S, S), (215, 160, 255, 255))
    pie = Image.new('L', (S, S), 0)
    ImageDraw.Draw(pie).pieslice((cx - r2 + 6, cy - r2 + 6, cx + r2 - 6, cy + r2 - 6), -90, 150, fill=255)
    im.paste(spark, (0, 0), ImageChops.multiply(sand, pie))
    # ticks
    for k in range(12):
        a = k * math.pi / 6
        r_in, r_out = r2 - (12 if k % 3 == 0 else 7), r2 - 2
        d.line((cx + math.sin(a) * r_in, cy - math.cos(a) * r_in, cx + math.sin(a) * r_out, cy - math.cos(a) * r_out),
               fill=(255, 226, 140, 255), width=5 if k % 3 == 0 else 3)
    # hand at ~11:30, gold with dark edge
    a = -0.25
    hx, hy = cx + math.sin(a) * (r2 - 16), cy - math.cos(a) * (r2 - 16)
    d.line((cx, cy, hx, hy), fill=(40, 22, 10, 255), width=11)
    d.line((cx, cy, hx, hy), fill=(255, 226, 140, 255), width=6)
    d.ellipse((cx - 10, cy - 10, cx + 10, cy + 10), fill=(40, 22, 10, 255))
    d.ellipse((cx - 6, cy - 6, cx + 6, cy + 6), fill=(255, 226, 140, 255))
    # sand bolt streaking in from the top right
    for i in range(9):
        t = i / 8
        bx, by = 236 - 70 * t, 40 + 44 * t
        rr = 4 + 9 * t
        d.ellipse((bx - rr - 3, by - rr - 3, bx + rr + 3, by + rr + 3), fill=(40, 22, 10, 255))
    for i in range(9):
        t = i / 8
        bx, by = 236 - 70 * t, 40 + 44 * t
        rr = 4 + 9 * t
        d.ellipse((bx - rr, by - rr, bx + rr, by + rr), fill=(255, int(200 + 30 * t), int(90 + 80 * t), 255))
    # soft shading pass
    hi = Image.new('L', (S, S), 0)
    ImageDraw.Draw(hi).ellipse((cx - R + 14, cy - R + 8, cx + 10, cy - 10), fill=60)
    white = Image.new('RGBA', (S, S), (255, 250, 230, 255))
    im = Image.composite(Image.blend(im, white, 0.18), im, hi.filter(ImageFilter.GaussianBlur(14)))
    im.save(f'{A}/BorrowedTimeIcon.png')


if __name__ == '__main__':
    icon()
    check_sheet()
    print('wrote', f'{A}/BorrowedTimeIcon.png', f'{OUT}/clock_check.png', f'{OUT}/burst_check.png')
