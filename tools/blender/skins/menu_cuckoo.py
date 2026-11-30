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
def beaks(t):
    snap = 0.5 + 0.5 * math.cos(2 * math.pi * t / 0.1375)          # 4 snaps in 0.55 s
    h = lambda sg: Vector((sg * 0.17, -0.25, 0.90))
    return dict(hand_L=h(1), hand_R=h(-1), pole_L=Vector((0.8, 0.3, -1)), pole_R=Vector((-0.8, 0.3, -1)),
                bend_L=(-30 + 45 * snap, 0, 0), bend_R=(-30 + 45 * snap, 0, 0), chest=(3, 0, 0))


def wings(t):
    up = abs(math.sin(math.pi * t / 0.1375))                         # 4 flaps
    h = lambda sg: Vector((sg * 0.33, -0.17, 0.88))
    return dict(hand_L=h(1), hand_R=h(-1),
                pole_L=Vector((1.0, 0.2, -0.9 + 0.75 * up)), pole_R=Vector((-1.0, 0.2, -0.9 + 0.75 * up)),
                bend_L=(0, 0, 30), bend_R=(0, 0, -30), chest=(-2 * up, 0, 0), head=(4 * up, 0, 0))


def knees(t):
    d = abs(math.sin(math.pi * t / 0.1375))                          # down 4x
    w = math.sin(2 * math.pi * t / 0.275)
    s = wings(0)
    s.update(pelvis_off=Vector((0.02 * w, 0, -0.055 * d)), pelvis=(0, 0, 9 * w), spine=(4 * d, 0, -6 * w),
             chest=(0, 0, -3 * w), head=(0, 0, 3 * w))
    return s


def clap(t):
    together = bump(t, 0.0, 0.30, 0.4)
    hop = bump(t, 0.12, 0.40, 0.5)
    h = lambda sg: Vector((sg * (0.09 + 0.10 * (1 - together)), -0.24, 0.92))
    up = Vector((0, 0, 0.06 * hop))
    return dict(hand_L=h(1), hand_R=h(-1), pole_L=Vector((0.8, 0.3, -1)), pole_R=Vector((-0.8, 0.3, -1)),
                bend_L=(-20, 0, 20), bend_R=(-20, 0, -20), pelvis_off=up,
                foot_L=FOOT['L'] + up * 0.8, foot_R=FOOT['R'] + up * 0.8, chest=(-4 * hop, 0, 0), head=(-6 * hop, 0, 0))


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
