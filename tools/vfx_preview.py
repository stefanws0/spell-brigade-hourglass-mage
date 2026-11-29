"""Turns the Unity preview frames (unity/HourglassVfx/Preview/frames, made by HourglassVfxBuilder.Preview) into
docs/concepts/last-grain/bundle_preview.gif and bundle_preview.jpg (key moments). Our own art only.
Usage: python -I tools/vfx_preview.py"""
import os
from PIL import Image, ImageDraw
src = 'unity/HourglassVfx/Preview/frames'
out = 'docs/concepts/last-grain'
os.makedirs(out, exist_ok=True)
frames = [Image.open(f'{src}/{f}').convert('RGB') for f in sorted(os.listdir(src)) if f.endswith('.png')]
gif = [f.resize((480, 320), Image.LANCZOS).quantize(64) for f in frames[::2]]  # 15 fps keeps it small
gif[0].save(f'{out}/bundle_preview.gif', save_all=True, append_images=gif[1:], duration=66, loop=0, optimize=True)
keys = [(3, 'unfold'), (13, 'tick flash'), (45, 'running backwards'), (110, 'outro: sand sucked in')]
W = Image.new('RGB', (4 * 480, 340), (24, 24, 30))
d = ImageDraw.Draw(W)
for i, (f, label) in enumerate(keys):
    W.paste(frames[f].resize((480, 320), Image.LANCZOS), (i * 480, 20))
    d.text((i * 480 + 8, 4), f'{f / 30:.2f} s  {label}', fill=(235, 225, 255))
W.save(f'{out}/bundle_preview.jpg', quality=90)
print('wrote', f'{out}/bundle_preview.gif', f'{out}/bundle_preview.jpg', len(frames), 'frames')
