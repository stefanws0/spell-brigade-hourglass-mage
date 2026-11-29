"""Mild bloom + GIF for the clock-dial preview renders (tools/blender/render_clock_preview.py).

Usage: python -I tools/finish_clock_preview.py <dir> <docs dir>
Writes <docs>/final_clock_preview.jpg and <docs>/final_clock_unfold.gif.
"""
import glob
import os
import sys

from PIL import Image, ImageChops, ImageFilter

src, docs = sys.argv[1], sys.argv[2]


def bloom(img):
    # soft and low: only the brightest gold and the rim glow a little, nothing blows out
    bright = img.point(lambda v: max(0, v - 185) * 1.6)
    glow = Image.new('RGB', img.size)
    for r, k in ((4, 0.5), (14, 0.35)):
        glow = ImageChops.add(glow, bright.filter(ImageFilter.GaussianBlur(r)).point(lambda v, k=k: int(v * k)))
    return ImageChops.add(img, glow)


os.makedirs(docs, exist_ok=True)
bloom(Image.open(os.path.join(src, 'final_clock_preview_raw.png')).convert('RGB')).save(os.path.join(docs, 'final_clock_preview.jpg'), quality=86, optimize=True)
frames = [bloom(Image.open(f).convert('RGB')).resize((480, 300), Image.LANCZOS) for f in sorted(glob.glob(os.path.join(src, 'gif', '*.png')))]
pal = [f.quantize(colors=96, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE) for f in frames]
pal[0].save(os.path.join(docs, 'final_clock_unfold.gif'), save_all=True, append_images=pal[1:], duration=67, loop=0)
for n in ('final_clock_preview.jpg', 'final_clock_unfold.gif'):
    print(n, os.path.getsize(os.path.join(docs, n)) // 1024, 'KB')
