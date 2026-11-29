"""Measures and packs the dial style options rendered by DialOptions.Render (unity/HourglassVfx/Options).
Usage: python -I tools/vfx_options.py <out_repo_dir> <out_local_dir>
For every look (and the local Solarflare reference) over its steady part (1-3 s):
  sat / val      mean HSV saturation and value of the pixels the effect changes
  peak           99th percentile value (how hot the brightest bits get)
  cover          share of the dial's disc that the effect visibly changes
  delta          mean colour change over the disc (how strong it reads against the ground)
Writes <look>.gif (repo-safe, our own art only) into <out_repo_dir>, side-by-side <look>_vs_solarflare.gif and a
contact sheet into <out_local_dir>, and options.json with the numbers next to both.
"""
import colorsys, json, os, sys
import numpy as np
from PIL import Image, ImageDraw

SRC = 'unity/HourglassVfx/Options'
repo_out, local_out = sys.argv[1], sys.argv[2]
os.makedirs(repo_out, exist_ok=True); os.makedirs(local_out, exist_ok=True)
ground = np.asarray(Image.open(f'{SRC}/ground.png').convert('RGB')).astype(float) / 255
looks = sorted(d for d in os.listdir(SRC) if os.path.isdir(f'{SRC}/{d}'))


def frames(look):
    d = f'{SRC}/{look}'
    return [Image.open(f'{d}/{f}').convert('RGB') for f in sorted(os.listdir(d))]


# the disc: everywhere the current dial ever changes the ground at full size
cur = frames('current')
disc = np.zeros(ground.shape[:2], bool)
for im in cur[15:46]:
    disc |= np.abs(np.asarray(im).astype(float) / 255 - ground).max(2) > 0.03

stats = {}
for look in looks:
    fr = frames(look)
    S, V, P, cov, dl = [], [], [], [], []
    for im in fr[15:46]:
        a = np.asarray(im).astype(float) / 255
        diff = np.abs(a - ground).max(2)
        m = diff > 0.04
        if m.sum() < 50: continue
        px = a[m][::7]
        hsv = np.array([colorsys.rgb_to_hsv(*p) for p in px])
        S.append(hsv[:, 1].mean()); V.append(hsv[:, 2].mean()); P.append(np.percentile(hsv[:, 2], 99))
        cov.append((m & disc).sum() / disc.sum()); dl.append(np.abs(a - ground).mean(2)[disc].mean())
    stats[look] = {k: round(float(np.mean(v)), 3) for k, v in (('sat', S), ('val', V), ('peak', P), ('cover', cov), ('delta', dl))}
    print(look, stats[look])
    lab = look.replace('_', ' ')
    def tag(im, text):
        im = im.copy(); d = ImageDraw.Draw(im); d.rectangle([0, 0, im.width, 18], fill=(20, 20, 24)); d.text((6, 3), text, fill=(240, 235, 220)); return im
    small = [tag(im.resize((480, 320), Image.LANCZOS), lab).quantize(128) for im in fr]
    if not look.startswith('Z_'):
        small[0].save(f'{repo_out}/{look}.gif', save_all=True, append_images=small[1:], duration=66, loop=0, optimize=True)
    stats[look]['frames'] = len(fr)
json.dump(stats, open(f'{repo_out}/options.json', 'w'), indent=1)
json.dump(stats, open(f'{local_out}/options.json', 'w'), indent=1)

ref = 'Z_solarflare_reference'
if ref in looks:
    rf = frames(ref)
    for look in looks:
        if look.startswith('Z_'): continue
        fr = frames(look)
        out = []
        for a, b in zip(fr, rf):
            W = Image.new('RGB', (960, 340), (20, 20, 24)); d = ImageDraw.Draw(W)
            W.paste(a.resize((480, 320), Image.LANCZOS), (0, 20)); W.paste(b.resize((480, 320), Image.LANCZOS), (480, 20))
            s1, s2 = stats[look], stats[ref]
            d.text((6, 4), f"{look.replace('_', ' ')}  sat {s1['sat']:.2f} val {s1['val']:.2f} peak {s1['peak']:.2f}", fill=(240, 235, 220))
            d.text((486, 4), f"Solarflare (game, local ref)  sat {s2['sat']:.2f} val {s2['val']:.2f} peak {s2['peak']:.2f}", fill=(240, 235, 220))
            out.append(W.quantize(128))
        out[0].save(f'{local_out}/{look}_vs_solarflare.gif', save_all=True, append_images=out[1:], duration=66, loop=0, optimize=True)
    # one contact sheet: every look and the reference at 2 s
    names = [l for l in looks]
    W = Image.new('RGB', (480 * 4, 340 * ((len(names) + 3) // 4)), (20, 20, 24)); d = ImageDraw.Draw(W)
    for i, l in enumerate(names):
        im = frames(l)[30].resize((480, 320), Image.LANCZOS)
        x, y = (i % 4) * 480, (i // 4) * 340
        W.paste(im, (x, y + 20)); s = stats[l]
        d.text((x + 6, y + 4), f"{l.replace('_', ' ')}  sat {s['sat']:.2f} val {s['val']:.2f} peak {s['peak']:.2f} delta {s['delta']:.3f}", fill=(240, 235, 220))
    W.save(f'{local_out}/options_sheet_with_reference.jpg', quality=88)
# repo sheet without the reference
names = [l for l in looks if not l.startswith('Z_')]
W = Image.new('RGB', (480 * 3, 340 * ((len(names) + 2) // 3)), (20, 20, 24)); d = ImageDraw.Draw(W)
for i, l in enumerate(names):
    im = frames(l)[30].resize((480, 320), Image.LANCZOS)
    x, y = (i % 3) * 480, (i // 3) * 340
    W.paste(im, (x, y + 20)); s = stats[l]
    d.text((x + 6, y + 4), f"{l.replace('_', ' ')}  sat {s['sat']:.2f} val {s['val']:.2f} peak {s['peak']:.2f}", fill=(240, 235, 220))
W.save(f'{repo_out}/options_sheet.jpg', quality=88)
print('done')
