# Contact sheet: python sheet.py <out.jpg> <cols> <img...>   (label = file name)
import sys
from PIL import Image, ImageDraw
out, cols, files = sys.argv[1], int(sys.argv[2]), sys.argv[3:]
ims = [Image.open(f).convert('RGB') for f in files]
w, h = ims[0].size; rows = (len(ims) + cols - 1) // cols
sh = Image.new('RGB', (cols * w, rows * (h + 16)), (200, 200, 205)); d = ImageDraw.Draw(sh)
for i, (f, im) in enumerate(zip(files, ims)):
    x, y = (i % cols) * w, (i // cols) * (h + 16)
    sh.paste(im, (x, y + 16)); d.text((x + 4, y + 2), __import__('os').path.basename(f).rsplit('.', 1)[0], fill=(0, 0, 0))
sh.save(out, quality=88)
