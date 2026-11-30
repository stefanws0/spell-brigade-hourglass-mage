# Cuckoo Clock's own select-screen clips, replacing Horatio's clock-hand MenuIdle and twirl Select:
#   MenuIdle (6 s loop, 0.8.3): the woodcarver stands with his thumbs in his belt and sways side to side like a
#     pendulum (one tick a second); half way through, while the bird peeks out (HourglassAnimator), a small wing-flap
#     of the elbows.
#   Select (2.3 s, 0.8.5): a quick Schuhplattler, the Bavarian slap dance, on a bouncy beat: both hands slap the thighs,
#     a clap, the left knee comes up and the left hand slaps it, the same on the right, the left heel kicks up behind
#     and the left hand slaps it, then a hop and a stomp with a clap, when the bird pops out (HourglassAnimator).
#     His arms are short: a hand can only reach the knee or heel on its own side, raised high, never across the body.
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


HIP = {s: HEAD[f'Thigh.{s}'].copy() for s in 'LR'}
D = 0.06                                                # crouch depth of the bouncy stance


def stance(bounce=1.0, **kw):
    """Knees bent, leaning in: the Plattler's ready stance; keyword parts override."""
    s = dict(pelvis_off=Vector((0, 0, -D * bounce)), spine=(5, 0, 0), chest=(3, 0, 0), head=(-10, 0, 0),
             hand_L=Vector((0.26, -0.16, 0.80)), hand_R=Vector((-0.26, -0.16, 0.80)),
             pole_L=Vector((0.9, 0.4, -1)), pole_R=Vector((-0.9, 0.4, -1)), bend_L=(-20, 0, 0), bend_R=(-20, 0, 0))
    s.update(kw); return s


def knee_up(sg):
    """The knee on side sg raised high (thigh near level), the same-side hand slapping its top."""
    s_ = 'L' if sg > 0 else 'R'; o = 'R' if sg > 0 else 'L'
    return stance(**{f'foot_{s_}': Vector((sg * 0.18, -0.24, 0.40)), f'hand_{s_}': Vector((sg * 0.22, -0.24, 0.69)),
                     f'bend_{s_}': (60, 0, 0), f'hand_{o}': Vector((-sg * 0.38, 0.02, 0.74)),
                     f'pole_{o}': Vector((-sg, 0.6, -1)), 'spine': (8, 0, -8 * sg), 'chest': (4, 0, -6 * sg),
                     'pelvis': (0, -4 * sg, 0)})


def heel_back():
    """Left heel kicked up behind, the left hand reaching back and down to slap it."""
    return stance(foot_L=Vector((0.18, 0.24, 0.40)), hand_L=Vector((0.28, 0.12, 0.70)), bend_L=(-40, 0, 0),
                  pole_L=Vector((1, -0.2, -0.6)), hand_R=Vector((-0.36, -0.10, 0.82)),
                  spine=(6, 0, 12), chest=(4, 0, 10), head=(-6, 0, -12), pelvis=(0, 6, 0))


SLAP_THIGHS = stance(1.3, hand_L=Vector((0.25, -0.17, 0.68)), hand_R=Vector((-0.25, -0.17, 0.68)),
                     bend_L=(60, 0, 10), bend_R=(60, 0, -10), spine=(8, 0, 0))
CLAP = stance(0.4, hand_L=Vector((0.07, -0.25, 0.90)), hand_R=Vector((-0.07, -0.25, 0.90)), bend_L=(-15, 0, 25),
              bend_R=(-15, 0, -25), spine=(4, 0, 0), chest=(0, 0, 0), head=(-4, 0, 0))
UP = Vector((0, 0, 0.09))
HOP = stance(0, pelvis_off=UP, foot_L=FOOT['L'] + UP * 0.9, foot_R=FOOT['R'] + UP * 0.9, toe_L=(-12, 0, 0),
             toe_R=(-12, 0, 0), hand_L=Vector((0.34, -0.10, 0.84)), hand_R=Vector((-0.34, -0.10, 0.84)),
             spine=(-4, 0, 0), chest=(-4, 0, 0), head=(-10, 0, 0))
STOMP = stance(1.3, hand_L=Vector((0.06, -0.25, 0.90)), hand_R=Vector((-0.06, -0.25, 0.90)), bend_L=(-15, 0, 25),
               bend_R=(-15, 0, -25), foot_R=FOOT['R'] + Vector((0, -0.03, 0)))
START = mix(menu_idle(0), menu_idle(0), 0)

# (time in s, pose): a slap lands on its key and the next key starts leaving it, so the contacts are sharp
KEYS = [(0.00, START), (0.15, stance()), (0.30, SLAP_THIGHS), (0.42, stance(0.6)), (0.55, CLAP), (0.68, stance(0.7)),
        (0.85, knee_up(1)), (0.95, knee_up(1)), (1.07, stance(0.7)), (1.24, knee_up(-1)), (1.34, knee_up(-1)),
        (1.46, stance(0.7)), (1.62, heel_back()), (1.70, heel_back()), (1.80, stance(1.0)), (1.95, HOP),
        (2.07, STOMP), (2.18, stance(0.5)), (2.30, START)]
SELECT_FRAMES = 69


def select(f):
    t = f / 30.0
    for (t0, a), (t1, b) in zip(KEYS, KEYS[1:]):
        if t0 <= t <= t1: return mix(a, b, ease((t - t0) / (t1 - t0)))
    return KEYS[-1][1]


write_clip('MenuIdle', 180, True, menu_idle)
write_clip('Select', SELECT_FRAMES, False, select)
report('MenuIdle', 180); report('Select', SELECT_FRAMES)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('SAVED', OUT)
