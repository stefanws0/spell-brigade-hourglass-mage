"""Borrowed Time drawn in the game's own spell materials, next to the vanilla spells those materials come from.

Usage: python -I tools/borrowed_time_style_check.py <dir with the game's textures>
  The texture dir needs (exported with AssetRipper, NOT shipped or committed): Default-Particle.png (orb_default_glow's
  _BaseMap) and bell_armor_diffuse.png (bell_armor_default's _diffuse).
  Writes docs/concepts/borrowed-time/style_check.png.

Material values (from the game data, 2026-11-29):
  bell_armor_default  MagicGlow, alpha blend, _Color (1, 0.93, 0, 0.36), _EmissionColor (2.67, 2.06, 0)
  orb_default_glow    UniversalUnlit, additive, _BaseColor (1, 0.91, 0.17, 0.40), _BaseMap Default-Particle
The shaders are approximated the same way for vanilla and ours (alpha = tint.a x mask; MagicGlow adds emission x 0.25
x mask x tint.a on top; additive = colour x alpha added), so the comparison is fair even if not pixel-exact.
"""
import math
import os
import sys

from PIL import Image, ImageChops, ImageDraw, ImageFilter

REF = sys.argv[1]
OUT = 'docs/concepts/borrowed-time'
SS = 3


def ground(w, h):
    g = Image.new('RGB', (w, h), (78, 92, 60))
    n = Image.effect_noise((w, h), 18).convert('L')
    g = Image.composite(g, Image.new('RGB', (w, h), (66, 80, 52)), n.point(lambda v: 255 if v > 128 else 0))
    return g.filter(ImageFilter.GaussianBlur(1.5)).convert('RGBA')


def magic_glow(base, mask_l, xy, tint, emission):
    """Alpha-blend tint by tint.a x mask, then add emission glow. mask_l: L image, placed at xy."""
    w, h = mask_l.size
    region = base.crop((xy[0], xy[1], xy[0] + w, xy[1] + h)).convert('RGB')
    col = Image.new('RGB', (w, h), tuple(int(min(255, c * 255)) for c in tint[:3]))
    a = mask_l.point(lambda v: int(v * tint[3]))
    blended = Image.composite(col, region, a)
    glow = Image.new('RGB', (w, h), tuple(int(min(255, e * 255 * 0.25)) for e in emission))
    glow = ImageChops.multiply(glow, Image.merge('RGB', [a, a, a]))
    out = ImageChops.add(blended, glow)
    base.paste(out, xy)


def additive(base, mask_l, xy, col):
    w, h = mask_l.size
    region = base.crop((xy[0], xy[1], xy[0] + w, xy[1] + h)).convert('RGB')
    a = mask_l.point(lambda v: int(v * col[3]))
    c = Image.new('RGB', (w, h), tuple(int(min(255, x * 255)) for x in col[:3]))
    base.paste(ImageChops.add(region, ImageChops.multiply(c, Image.merge('RGB', [a, a, a]))), xy)


def shape_mask(px, draw):
    s = px * SS
    m = Image.new('L', (s, s), 0)
    draw(ImageDraw.Draw(m), s)
    return m.resize((px, px), Image.LANCZOS)


def gear_pts(s, k, ang, teeth=8, root=0.72, tip=1.0):
    pts = []
    for t in range(teeth):
        a0 = t * 2 * math.pi / teeth
        for frac, r in ((0, root), (0.18, tip), (0.47, tip), (0.65, root)):
            a = a0 + frac * 2 * math.pi / teeth + math.radians(ang)
            pts.append((s / 2 + math.sin(a) * r * k * s / 2, s / 2 - math.cos(a) * r * k * s / 2))
    return pts


def draw_cog(base, cx, cy, px, ang):
    """ProjectileLook: Orb halo disc 1.9x, bright edge copy 1.1x, see-through body; hole r 0.3."""
    halo_px = int(px * 1.9)
    dp = Image.open(f'{REF}/Default-Particle.png').convert('RGBA').resize((halo_px, halo_px), Image.LANCZOS).split()[3]
    additive(base, dp, (cx - halo_px // 2, cy - halo_px // 2), (1, 0.91, 0.17, 0.4))
    edge = shape_mask(px, lambda d, s: (d.polygon(gear_pts(s, 1.0, ang), fill=255), d.ellipse((s / 2 - .3 * s / 2 * 1.1 / 1.1, s / 2 - .3 * s / 2, s / 2 + .3 * s / 2, s / 2 + .3 * s / 2), fill=0)))
    magic_glow(base, edge, (cx - px // 2, cy - px // 2), (1, 0.96, 0.7, 0.9), (2.4, 2.1, 0.9))
    bpx = int(px / 1.1)
    body = shape_mask(bpx, lambda d, s: (d.polygon(gear_pts(s, 0.86, ang), fill=255), d.ellipse((s / 2 - .3 * s / 2, s / 2 - .3 * s / 2, s / 2 + .3 * s / 2, s / 2 + .3 * s / 2), fill=0)))
    magic_glow(base, body, (cx - bpx // 2, cy - bpx // 2), (1, 0.88, 0.25, 0.55), (1.6, 1.2, 0.15))


BANK = [((1, 0.8, 0.18, 0.7), (1.6, 1.1, 0.1)), ((1, 0.55, 0.1, 0.75), (1.8, 0.7, 0.05)), ((1, 0.22, 0.14, 0.8), (2, 0.3, 0.15))]


def draw_clock(base, cx, cy, px, progress, fill):
    """OverheadClock: face r .46, bank pie, 12 ticks, rim .455-.5, time ring .53-.6 draining, hand, cap (1 unit = px)."""
    S = px * 1.3  # canvas: the time ring reaches 0.6
    cs = int(S)

    def at(r):
        return lambda d, s: d.ellipse((s / 2 - r * px * SS, s / 2 - r * px * SS, s / 2 + r * px * SS, s / 2 + r * px * SS), fill=255)
    xy = (cx - cs // 2, cy - cs // 2)
    magic_glow(base, shape_mask(cs, at(0.46)), xy, (1, 0.93, 0.45, 0.28), (0.5, 0.42, 0.1))
    if fill > 0:
        band = 2 if fill >= 1 else 1 if fill > 0.6 else 0
        r = 0.46 * px * SS
        magic_glow(base, shape_mask(cs, lambda d, s: d.pieslice((s / 2 - r, s / 2 - r, s / 2 + r, s / 2 + r), -90, -90 + 360 * min(1, fill), fill=255)), xy, *BANK[band])

    def rot(s, x, y, a):
        return (s / 2 + (x * math.cos(a) + y * math.sin(a)) * px * SS, s / 2 - (-x * math.sin(a) + y * math.cos(a)) * px * SS)

    def lines(d, s):
        for k in range(12):
            big = k % 3 == 0
            ln, w = (0.13, 0.075) if big else (0.07, 0.04)
            a = k * math.pi / 6
            d.polygon([rot(s, -w / 2, 0.43 - ln, a), rot(s, -w / 2, 0.43, a), rot(s, w / 2, 0.43, a), rot(s, w / 2, 0.43 - ln, a)], fill=255)
        a = 2 * math.pi * progress
        w, L, tail = 0.075, 0.36, 0.06
        tip = L - w * 0.9
        d.polygon([rot(s, -w / 2, -tail, a), rot(s, -w / 2, tip, a), rot(s, 0, L, a), rot(s, w / 2, tip, a), rot(s, w / 2, -tail, a)], fill=255)
        r = 0.065 * px * SS
        d.ellipse((s / 2 - r, s / 2 - r, s / 2 + r, s / 2 + r), fill=255)
    magic_glow(base, shape_mask(cs, lines), xy, (1, 0.96, 0.7, 0.95), (2.2, 1.9, 0.9))

    def ring(r0, r1, frac, start=-90):
        def f(d, s):
            R0, R1 = r0 * px * SS, r1 * px * SS
            d.pieslice((s / 2 - R1, s / 2 - R1, s / 2 + R1, s / 2 + R1), start, start + 360 * frac, fill=255)
            d.ellipse((s / 2 - R0, s / 2 - R0, s / 2 + R0, s / 2 + R0), fill=0)
        return f
    magic_glow(base, shape_mask(cs, ring(0.455, 0.5, 1)), xy, (1, 0.9, 0.3, 0.85), (2.67, 2.06, 0.2))
    if progress < 1:
        magic_glow(base, shape_mask(cs, ring(0.53, 0.6, 1 - progress, -90 + 360 * progress)), xy, (1, 0.97, 0.84, 0.95), (2.4, 2.3, 1.8))


def slime(w, h):
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.ellipse((w * .1, h * .25, w * .9, h * .98), fill=(58, 112, 64, 255), outline=(20, 36, 24, 255), width=4)
    d.ellipse((w * .3, h * .45, w * .42, h * .58), fill=(240, 240, 220, 255))
    d.ellipse((w * .58, h * .45, w * .7, h * .58), fill=(240, 240, 220, 255))
    return im


def wizard(w, h):
    im = Image.new('RGBA', (w, h), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    d.polygon([(w * .5, 0), (w * .85, h), (w * .15, h)], fill=(70, 60, 140, 255), outline=(20, 18, 40, 255))
    d.ellipse((w * .3, h * .25, w * .7, h * .55), fill=(235, 205, 170, 255))
    return im


def main():
    M = 110  # px per metre
    W, H = 1240, 760
    img = ground(W, H)
    d = ImageDraw.Draw(img)
    d.text((10, 8), "Borrowed Time in the game's own spell materials (approximated) next to the vanilla spells they come from", fill=(255, 245, 220))

    # row 1: vanilla references
    y = 150
    d.text((10, 40), 'VANILLA', fill=(255, 245, 220))
    # Orb projectile: its halo (orb_default_glow) round a bright core
    for i, x in enumerate((120, 230, 340)):
        dp = Image.open(f'{REF}/Default-Particle.png').convert('RGBA').resize((int(0.9 * M), int(0.9 * M)), Image.LANCZOS).split()[3]
        additive(img, dp, (x - dp.width // 2, y - dp.height // 2), (1, 0.91, 0.17, 0.4))
        core = shape_mask(26, lambda dd, s: dd.ellipse((0, 0, s, s), fill=255))
        magic_glow(img, core, (x - 13, y - 13), (1, 0.97, 0.8, 1), (1, 1, 0.6))
    d.text((90, y + 60), 'Orb bolt (orb_default_glow halo)', fill=(255, 245, 220))
    # Bell armour above a wizard (bell_armor_default)
    wz = wizard(60, 80)
    img.alpha_composite(wz, (560 - 30, y - 10))
    arm = Image.open(f'{REF}/bell_armor_diffuse.png').convert('RGBA').resize((int(0.8 * M), int(0.8 * M)), Image.LANCZOS)
    mask = Image.merge('L', [ImageChops.multiply(arm.split()[0], arm.split()[3])])
    magic_glow(img, mask, (560 - mask.width // 2, y - 10 - mask.height - 10), (1, 0.93, 0, 0.36 * 2.2), (2.67, 2.06, 0))
    d.text((480, y + 75), "Knelly's Bell armour (bell_armor_default)", fill=(255, 245, 220))

    # row 2: ours, the cog at 3 spin angles
    y = 380
    d.text((10, 270), 'BORROWED TIME', fill=(255, 245, 220))
    for i, (x, ang) in enumerate(((120, 0), (230, 15), (340, 30))):
        draw_cog(img, x, y, int(0.6 * M), ang)
    d.text((80, y + 70), 'cog bolt 0.6 m (Bell glow + Orb halo)', fill=(255, 245, 220))

    # row 3: the clock above slimes at 3 moments: (time, bank/hp)
    for i, (p, f, label) in enumerate(((0.1, 0.15, 'just pinned'), (0.5, 0.7, 'half way, bank > 60%'), (0.9, 1.0, 'burst will kill'))):
        x = 520 + i * 240
        s = slime(110, 95)
        img.alpha_composite(s, (x - 55, 620 - 95))
        draw_clock(img, x, 620 - 95 - int(0.6 * M), int(0.9 * M), p, f)  # centre 0.6 m above the top (ClockHeight)
        d.text((x - 60, 640), label, fill=(255, 245, 220))
    img.convert('RGB').save(f'{OUT}/style_check.png')
    print('wrote', f'{OUT}/style_check.png')


if __name__ == '__main__':
    main()
