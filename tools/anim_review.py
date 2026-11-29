"""Assembles the review material for tools/blender/render_review.py output.
Usage: python -I tools/anim_review.py <review_dir> <clip> [<clip> ...]
Per clip writes into <review_dir>:
  <clip>_sheet.jpg    every frame, one row per view (front / side / 3/4), wrapped at 12 frames, frame numbers
  <clip>_small.png    every frame of the 3/4 view at 128 px tall (about the game's on-screen size)
  <clip>.gif          front and 3/4 side by side, 30 fps, looping
  <clip>_arcs.png     pelvis and glass height, side sway and glass tilt over the clip (seam marked), arm clearance
"""
import json, os, sys
from PIL import Image, ImageDraw

root = sys.argv[1]
COLS = 12
BG = (200, 200, 205)


def frames(clip, view):
    d = os.path.join(root, clip, view)
    return [Image.open(os.path.join(d, f)).convert('RGB') for f in sorted(os.listdir(d)) if f.endswith('.png')]


def crop(im):  # trim the empty sides of the 256 px renders
    return im.crop((40, 0, 216, 256))


for clip in sys.argv[2:]:
    views = {v: frames(clip, v) for v in ('front', 'side', 'threequarter')}
    n = len(views['front'])
    tw, th = 176, 256
    rows_per_view = (n + COLS - 1) // COLS
    sheet = Image.new('RGB', (COLS * tw, 3 * rows_per_view * (th + 18) + 10), BG)
    d = ImageDraw.Draw(sheet)
    y = 0
    for v, ims in views.items():
        for i, im in enumerate(ims):
            r, c = divmod(i, COLS)
            x, yy = c * tw, y + r * (th + 18)
            sheet.paste(crop(im), (x, yy + 16))
            d.text((x + 4, yy + 2), f'{v} {i}', fill=(40, 30, 60))
        y += rows_per_view * (th + 18)
    sheet.save(os.path.join(root, f'{clip}_sheet.jpg'), quality=88)

    small = [crop(im).resize((88, 128), Image.LANCZOS) for im in views['threequarter']]
    strip = Image.new('RGB', (88 * min(n, 24), 128 * ((n + 23) // 24)), BG)
    for i, im in enumerate(small): strip.paste(im, ((i % 24) * 88, (i // 24) * 128))
    strip.save(os.path.join(root, f'{clip}_small.png'))

    gif = []
    for a, b in zip(views['front'], views['threequarter']):
        g = Image.new('RGB', (2 * tw, th), BG); g.paste(crop(a), (0, 0)); g.paste(crop(b), (tw, 0))
        gif.append(g.quantize(96))
    gif[0].save(os.path.join(root, f'{clip}.gif'), save_all=True, append_images=gif[1:], duration=33, loop=0, optimize=True)

    m = json.load(open(os.path.join(root, clip, 'motion.json')))['motion']
    series = [
        ('pelvis height', [p['pelvis'][2] for p in m], (200, 60, 40)),
        ('glass height', [p['glass'][2] for p in m], (90, 40, 200)),
        ('pelvis side (x)', [p['pelvis'][0] for p in m], (230, 140, 20)),
        ('glass side (x)', [p['glass'][0] for p in m], (40, 140, 200)),
        ('glass tilt side (deg/100)', [p['glass_tilt_side'] / 100 for p in m], (20, 150, 60)),
        ('glass tilt fwd (deg/100)', [p['glass_tilt_fwd'] / 100 for p in m], (120, 120, 120)),
    ]
    if m[0].get('glass_clearance') is not None:
        series.append(('glass-body clearance (m)', [p['glass_clearance'] for p in m], (160, 0, 120)))
    if m[0].get('glass_stretch') is not None:
        series.append(('glass max edge stretch (x rest)', [p['glass_stretch'] for p in m], (200, 0, 0)))
    if m[0].get('arm_clearance') is not None:
        series.append(('arm-glass clearance (m)', [p['arm_clearance'] for p in m], (0, 0, 0)))
    W, H, pad = 900, 140, 40
    plot = Image.new('RGB', (W, len(series) * H + pad), (250, 250, 250))
    pd = ImageDraw.Draw(plot)
    for k, (label, ys, col) in enumerate(series):
        top = k * H + 10
        lo, hi = min(ys), max(ys)
        if hi - lo < 1e-4: hi = lo + 1e-4
        pts = []
        for i, v in enumerate(ys + [ys[0]]):  # repeat frame 0 to show the loop seam
            x = pad + i * (W - 2 * pad) / n
            pts.append((x, top + H - 25 - (v - lo) / (hi - lo) * (H - 40)))
        pd.line(pts[:-1], fill=col, width=2)
        pd.line(pts[-2:], fill=(255, 0, 0), width=1)
        for x, yv in pts[:-1]: pd.ellipse([x - 2, yv - 2, x + 2, yv + 2], fill=col)
        pd.text((pad, top), f'{label}: {lo:.3f} .. {hi:.3f}', fill=col)
    for i in range(n + 1):
        x = pad + i * (W - 2 * pad) / n
        pd.text((x - 3, len(series) * H + 15), str(i % n) if i % 2 == 0 else '', fill=(90, 90, 90))
    plot.save(os.path.join(root, f'{clip}_arcs.png'))
    print('review', clip, n, 'frames')
