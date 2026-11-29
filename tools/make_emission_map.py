"""Emission map from a baked colour texture, the vanilla way (SawBlade_em): the bright painted highlights white,
the rest black. usage: python tools/make_emission_map.py assets/BorrowedTimeWatch.png [lo hi]
Writes <name>_em.png next to it (greyscale RGB)."""
import sys
from PIL import Image

src = sys.argv[1]
lo, hi = (float(sys.argv[2]), float(sys.argv[3])) if len(sys.argv) > 3 else (0.55, 0.85)
im = Image.open(src).convert('RGB')
lum = im.convert('L')


def ramp(v):
    t = min(1.0, max(0.0, (v / 255 - lo) / (hi - lo)))
    return int(255 * t * t * (3 - 2 * t))


em = lum.point(ramp).convert('RGB')
out = src[:-4] + '_em.png'
em.save(out)
print(out, sum(em.convert('L').getdata()) / (em.width * em.height))
