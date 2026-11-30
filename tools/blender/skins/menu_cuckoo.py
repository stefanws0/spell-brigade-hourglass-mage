# Cuckoo Clock's own select-screen clips (0.8.3), replacing Horatio's clock-hand MenuIdle and twirl Select:
#   MenuIdle (6 s loop): the woodcarver stands with his thumbs in his belt and sways side to side like a pendulum
#     (one tick a second); half way through, while the bird peeks out (HourglassAnimator), a small wing-flap of the
#     elbows as a hint of the bird dance.
#   Select (2.4 s): the bird dance (Vogeltanz), short version, while the cuckoo pops out and calls: beaks (hands in
#     front, snapping 4x), wings (thumbs at the armpits, elbows flapping 4x), knees bend with a hip wiggle 4x, then a
#     clap with a small hop.
#   blender -b <rigged.blend> -P menu_cuckoo.py -- <out.blend>
# The elbows stay below the shoulders in every frame (printed as ELBOW).
import bpy, sys, os, math
from mathutils import Vector
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'anim_kit.py')).read())
OUT = sys.argv[sys.argv.index('--') + 1]
FOOT = {s: HEAD[f'Foot.{s}'].copy() for s in 'LR'}


def belt(sg):
    return Vector((sg * 0.29, -0.15, 0.76))


def menu_idle(f):
    t = f / 30.0
    tick = wave(t, 2.0)                                  # pendulum: 3 swings per loop
    breath = wave(t, 3.0)
    flap = bump(t, 2.8, 4.4, 0.2) * abs(math.sin(math.pi * (t - 2.8) / 0.4))   # 4 small flaps
    pole = lambda sg: Vector((sg * 1.0, 0.7, -0.5 + 0.45 * flap))
    return dict(
        pelvis_off=Vector((0.015 * tick, 0, 0.003 * breath)), pelvis=(0, 3.0 * tick, 0),
        spine=(0, -1.5 * tick, 0), chest=(1.0 * breath, -1.0 * tick, 0), head=(0, -1.5 * tick, 2.0 * tick),
        hand_L=belt(1), hand_R=belt(-1), pole_L=pole(1), pole_R=pole(-1),
        bend_L=(10, 0, -20), bend_R=(10, 0, 20))


# --- the bird dance: four phases of 0.55 s, blended ---
def snappy(x):
    """-1..1 wave -> 0..1 with quick moves and short holds (reads at game size better than a sine)."""
    return 0.5 + 0.5 * math.tanh(3.0 * x) / math.tanh(3.0)


def beaks(t):
    snap = snappy(math.cos(2 * math.pi * t / 0.1375))                  # 4 snaps in 0.55 s, beaks open/shut
    h = lambda sg: Vector((sg * 0.19, -0.27, 0.90))                     # chest height, well in front
    return dict(hand_L=h(1), hand_R=h(-1), pole_L=Vector((0.9, 0.3, -1)), pole_R=Vector((-0.9, 0.3, -1)),
                bend_L=(-45 + 75 * snap, 0, 0), bend_R=(-45 + 75 * snap, 0, 0), chest=(4, 0, 0), head=(3 * snap, 0, 0))


def wings(t, drop=0.0):
    up = snappy(-math.cos(2 * math.pi * t / 0.1375))                   # 4 flaps: elbows out to the sides and back in
    h = lambda sg: Vector((sg * (0.30 + 0.15 * up), -0.09 + 0.06 * up, 0.83 + 0.03 * up - drop))   # fists at the armpits, flung out on each flap
    pole = lambda sg: Vector((sg * (0.2 + 0.8 * up), 0.35 * (1 - up) + 0.1 * up, -1.0 + 0.85 * up))
    return dict(hand_L=h(1), hand_R=h(-1), pole_L=pole(1), pole_R=pole(-1),
                bend_L=(30, 0, 20 + 30 * up), bend_R=(30, 0, -20 - 30 * up), chest=(-3 * up, 0, 0), head=(6 * up, 0, 0),
                pelvis_off=Vector((0, 0, 0.02 * up)))


def knees(t):
    d = snappy(-math.cos(2 * math.pi * t / 0.1375))                    # down 4x, deep
    w = math.sin(2 * math.pi * t / 0.275)                               # hips wiggle
    s = wings(0, drop=0.08 * d)                                         # the hands ride down with the body
    s.update(pelvis_off=Vector((0.035 * w, 0, -0.09 * d)), pelvis=(0, 4 * w, 14 * w), spine=(2 * d, -3 * w, -9 * w),
             chest=(0, -2 * w, -4 * w), head=(0, 3 * w, 4 * w))
    return s


def clap(t):
    together = bump(t, 0.0, 0.32, 0.35)
    crouch = bump(t, 0.0, 0.16, 0.5)                                    # dip, then the hop
    hop = bump(t, 0.12, 0.42, 0.5)
    h = lambda sg: Vector((sg * (0.08 + 0.13 * (1 - together)), -0.27, 0.92))
    up = Vector((0, 0, 0.10 * hop - 0.04 * crouch))
    feet = Vector((0, 0, 0.10 * hop * 0.85))
    return dict(hand_L=h(1), hand_R=h(-1), pole_L=Vector((0.9, 0.3, -1)), pole_R=Vector((-0.9, 0.3, -1)),
                bend_L=(-20, 0, 25), bend_R=(-20, 0, -25), pelvis_off=up,
                foot_L=FOOT['L'] + feet, foot_R=FOOT['R'] + feet, toe_L=(-15 * hop, 0, 0), toe_R=(-15 * hop, 0, 0),
                chest=(-6 * hop, 0, 0), head=(-8 * hop, 0, 0))


REST_SPEC = dict(hand_L=None, hand_R=None)


def mix(a, b, k):
    out = {}
    for key in set(a) | set(b):
        va, vb = a.get(key), b.get(key)
        if key.startswith('hand_') or key.startswith('foot_') or key == 'pelvis_off':
            dflt = FOOT[key[-1]] if key.startswith('foot_') else Vector()
            if va is None and vb is None: continue
            if key.startswith('hand_') and (va is None or vb is None):
                out[key] = va if vb is None else vb; continue
            va = va if va is not None else dflt; vb = vb if vb is not None else dflt
            out[key] = va.lerp(vb, k)
        elif key.startswith('pole_'):
            va = va if va is not None else Vector((0, 0.3, -1)); vb = vb if vb is not None else Vector((0, 0.3, -1))
            out[key] = va.lerp(vb, k)
        else:
            va = va or (0, 0, 0); vb = vb or (0, 0, 0)
            out[key] = tuple(x + (y - x) * k for x, y in zip(va, vb))
    return out


def ease(x):
    x = min(max(x, 0.0), 1.0); return x * x * (3 - 2 * x)


PH = 0.55
PHASES = [beaks, wings, knees, clap]


def select(f):
    t = f / 30.0
    start = mix(menu_idle(0), menu_idle(0), 0)
    if t < 0.15:                                         # from the idle pose into the first phase
        return mix(start, beaks(0), ease(t / 0.15))
    t -= 0.15
    i = min(int(t / PH), 3); u = t - i * PH
    s = PHASES[i](u)
    if i < 3 and u > PH - 0.08:                         # short blend into the next phase
        s = mix(s, PHASES[i + 1](0), ease((u - (PH - 0.08)) / 0.08))
    if i == 3 and u > 0.40:                             # settle back towards the idle pose
        s = mix(s, start, ease((u - 0.40) / 0.15))
    return s


write_clip('MenuIdle', 180, True, menu_idle)
write_clip('Select', 72, False, select)
report('MenuIdle', 180); report('Select', 72)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('SAVED', OUT)
