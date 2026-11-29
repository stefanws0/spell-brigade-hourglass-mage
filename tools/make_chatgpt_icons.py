"""Turns Stefan's ChatGPT icon sources (art/chatgpt_icons, 1254x1254 RGBA) into the mod's sprites, framed like the
vanilla ones (tools: python -I tools/make_chatgpt_icons.py):
  * stickers (miniIcon / emotes): cropped to the drawing with a 2 px transparent margin, 243 px tall (Spud's size);
  * spell icons (SpellIconContainer): the disc + ring centred in a 342x342 square, ~3 px margin like Orb's 341x343.
Ring colours were matched to the vanilla Orb element icons (hue of the ring): Default 57deg -> yellow_b (50deg, the
hourglass coin), Fire 38 -> orange (38), Ice 198 pale -> cyan_a (193, sat .44 vs cyan_b .55), Lightning 203 blue ->
blue (201), Acid 76 -> green (76), Dark 265 -> purple (270).
"""
import os
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, 'art', 'chatgpt_icons')
OUT = os.path.join(ROOT, 'assets')

STICKERS = {'TraitIcon.png': 'sticker_neutral.png', 'EmoteHappy.png': 'sticker_happy.png',
            'EmoteExcited.png': 'sticker_happy_sparkle.png'}
SPELLS = {'BorrowedTimeIcon.png': 'spell_yellow_b.png', 'BorrowedTimeIcon_Fire.png': 'spell_orange.png',
          'BorrowedTimeIcon_Ice.png': 'spell_cyan_a.png', 'BorrowedTimeIcon_Lightning.png': 'spell_blue.png',
          'BorrowedTimeIcon_Acid.png': 'spell_green.png', 'BorrowedTimeIcon_Dark.png': 'spell_purple.png'}


def bbox(im, cut):
    return im.getchannel('A').point(lambda v: 255 if v > cut else 0).getbbox()


def sticker(src, dst, height=243, pad=2):
    im = Image.open(src).convert('RGBA')
    im = im.crop(bbox(im, 8))
    h = height - 2 * pad
    w = round(im.width * h / im.height)
    im = im.resize((w, h), Image.LANCZOS)
    out = Image.new('RGBA', (w + 2 * pad, height), (0, 0, 0, 0)); out.paste(im, (pad, pad), im)
    out.save(dst, optimize=True)
    return out.size


def spell(src, dst, size=342, pad=3):
    im = Image.open(src).convert('RGBA')
    l, t, r, b = bbox(im, 128)                 # the disc and its ring (the soft outer glow is fainter)
    cx, cy, half = (l + r) / 2, (t + b) / 2, max(r - l, b - t) / 2 * 1.04
    im = im.crop((round(cx - half), round(cy - half), round(cx + half), round(cy + half)))
    s = size - 2 * pad
    im = im.resize((s, s), Image.LANCZOS)
    out = Image.new('RGBA', (size, size), (0, 0, 0, 0)); out.paste(im, (pad, pad), im)
    out.save(dst, optimize=True)
    return out.size


if __name__ == '__main__':
    for dst, src in STICKERS.items():
        print(dst, sticker(os.path.join(SRC, src), os.path.join(OUT, dst)))
    for dst, src in SPELLS.items():
        print(dst, spell(os.path.join(SRC, src), os.path.join(OUT, dst)))
