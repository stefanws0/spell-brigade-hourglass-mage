"""Textures for the Last Grain shrine (0.9.1), all made here (no game art):

- ShrineTick.png / ShrineTickGlow.png: one brushed tick stroke (white in alpha) and its soft glow;
- ShrineHand.png / ShrineHandGlow.png: the hand, a tapered brushed stroke with a round hub, and its soft glow;
- ShrinePlate.png / ShrinePlate_em.png: one brass plate (u across the plate, v from its inner to its outer edge),
  warm light brass with a painted bevel, and its emission: the plate's edges glowing.

The strokes are drawn with the game's MagicGlow shader (it reads the mask's alpha); the plate with a copy of the game's
lit MagicCircle shader (base + emission maps).

usage: python tools/make_shrine_masks.py   (writes into assets/)
"""
import numpy as np
from PIL import Image, ImageFilter


def smooth_noise(r, n, k):
    pts = r.uniform(-1, 1, k + 2)
    return np.interp(np.linspace(0, k + 1, n), np.arange(k + 2), pts)


def stroke(w, h, width_at, streaks=20, seed=0, dry_from=0.8, pad=0.06, hub=0.0):
    """A vertical brush stroke from bottom (v=0) to top (v=1); width_at(v) is its half width (0..1 of the canvas)."""
    r = np.random.default_rng(seed)
    v = np.linspace(-pad, 1 + pad, h)[:, None]
    u = np.linspace(-1, 1, w)[None, :]
    vv = np.clip(v, 0, 1)
    half = np.vectorize(lambda x: width_at(float(x)))(vv)
    wob_l = smooth_noise(r, h, 7)[:, None] * 0.03
    wob_r = smooth_noise(r, h, 7)[:, None] * 0.03
    left, right = -half + wob_l, half + wob_r
    body = np.clip(np.minimum(u - left, right - u) / 0.05, 0, 1)
    cap = np.clip(1 - ((u / np.maximum(half, 0.05)) ** 2 + (v / 0.06) ** 2 - 1) * 4, 0, 1)
    body = np.where(v < 0.0, cap * (v > -pad), body)
    if hub > 0:
        # a round hub at the base (the hand's pivot): a disc of radius hub (canvas half-widths) in pixel space
        k = (h / (1 + 2 * pad)) / (w / 2)          # v units -> half-width units
        hv = hub / k
        d = np.sqrt(u ** 2 + ((v - hv) * k) ** 2)
        body = np.where(v < hv, 0, body)
        body = np.maximum(body, np.clip((hub - d) / 0.04, 0, 1))
    lanes = np.zeros((h, w))
    for _ in range(streaks):
        c = r.uniform(-0.9, 0.9)
        wd = r.uniform(0.02, 0.07)
        start, end = r.uniform(0.1, 0.5), r.uniform(0.55, 1.05)
        rel = u / np.maximum(half, 1e-3)
        lane = np.exp(-((rel - c) / wd) ** 2) * np.clip((v - start) / 0.1, 0, 1) * np.clip((end - v) / 0.1, 0, 1)
        lanes = np.maximum(lanes, lane * r.uniform(0.1, 0.3))
    a = body * (1 - lanes)
    fleck = np.asarray(Image.fromarray((r.random((h // 16 + 2, w // 2 + 2)) * 255).astype(np.uint8)).resize((w, h), Image.BILINEAR)) / 255.0
    dry = np.clip((v - dry_from) / (1.0 - dry_from), 0, 1)
    a = a * np.clip(1 - dry * 1.4 + (fleck - 0.5) * 1.6 * dry, 0, 1)
    img = Image.fromarray((np.clip(a, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8))
    return np.asarray(img) / 255.0


def save_mask(a, path):
    h, w = a.shape
    img = np.zeros((h, w, 4), np.uint8)
    img[..., :3] = 255
    img[..., 3] = (a[::-1] * 255).astype(np.uint8)
    Image.fromarray(img, 'RGBA').save(path)
    print(path, w, h)


def glow_of(a, grow):
    """A soft glow around a mask: dilated and blurred, the same canvas."""
    h, w = a.shape
    img = Image.fromarray((a * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(5)).filter(ImageFilter.GaussianBlur(grow))
    g = np.asarray(img) / 255.0
    return np.clip(g * 1.6, 0, 1)


# ticks: a fat dab (3x the 0.9.0 width), full in the middle, tapering to a dry point; drawn on a canvas twice its width
# so the glow has room
def tick_w(v):
    return 0.30 * (0.6 + 0.4 * np.sin(np.pi * min(1.0, 0.2 + v * 0.8)))


tick = stroke(192, 320, tick_w, streaks=8, seed=3, dry_from=0.78)
save_mask(tick, 'assets/ShrineTick.png')
save_mask(glow_of(tick, 9), 'assets/ShrineTickGlow.png')


# the hand: a round hub, then a tapered stroke to a point
def hand_w(v):
    return max(0.02, 0.34 * (1.0 - v) ** 0.85)


hand = stroke(320, 980, hand_w, streaks=14, seed=7, dry_from=0.92, pad=0.03, hub=0.5)
save_mask(hand, 'assets/ShrineHand.png')
save_mask(glow_of(hand, 10), 'assets/ShrineHandGlow.png')

# the plate: warm light brass with a painted bevel (light inner-top edge, darker outer), brush noise along u
W, H = 256, 128
r = np.random.default_rng(11)
u = np.linspace(0, 1, W)[None, :]
v = np.linspace(0, 1, H)[:, None]
edge = np.minimum(np.minimum(u, 1 - u) * 4.0, np.minimum(v, 1 - v) * 2.0)   # 0 at the border, 1 inside
bevel = np.clip(edge / 0.25, 0, 1)
brass = np.array([0.95, 0.78, 0.46])
light = np.array([1.0, 0.93, 0.72])
dark = np.array([0.62, 0.44, 0.20])
streak = np.asarray(Image.fromarray((r.random((H, W // 8)) * 255).astype(np.uint8)).resize((W, H), Image.BILINEAR)) / 255.0
base = brass[None, None, :] * (0.92 + 0.12 * streak[..., None])
rim = light[None, None, :] * (1 - v[..., None]) + dark[None, None, :] * v[..., None]   # lit inner edge, shaded outer
base = base * bevel[..., None] + rim * (1 - bevel[..., None])
img = np.zeros((H, W, 4), np.uint8)
img[..., :3] = (np.clip(base, 0, 1) * 255).astype(np.uint8)[::-1]
img[..., 3] = 255
Image.fromarray(img, 'RGBA').save('assets/ShrinePlate.png')
print('assets/ShrinePlate.png', W, H)
em = np.clip(1 - edge / 0.35, 0, 1) ** 1.5
emi = np.zeros((H, W, 4), np.uint8)
emi[..., :3] = (em[..., None] * 255).astype(np.uint8)[::-1]
emi[..., 3] = 255
Image.fromarray(emi, 'RGBA').save('assets/ShrinePlate_em.png')
print('assets/ShrinePlate_em.png', W, H)
