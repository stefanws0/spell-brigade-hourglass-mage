# Cuckoo Clock's own select-screen clips, replacing Horatio's clock-hand MenuIdle and twirl Select:
#   MenuIdle (6 s loop, 0.8.3): the woodcarver stands with his thumbs in his belt and sways side to side like a
#     pendulum (one tick a second); half way through, while the bird peeks out (HourglassAnimator), a small wing-flap
#     of the elbows.
#   Select (2 s, 0.8.7): Cuckoo bob. The thumbs stay in his belt; the bird pops out and calls twice
#     (HourglassAnimator), and on each call the whole house tips forward and bobs with a small knee dip; then a small
#     proud nod as the bird goes back in. (0.8.3-0.8.6 tried a bird dance and a Schuhplattler: see git history.)
#   blender -b <rigged.blend> -P menu_cuckoo.py -- <out.blend>
# The elbows stay below the shoulders in every frame (printed as ELBOW).
import bpy, sys, os, math
from mathutils import Vector
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'anim_kit.py')).read())
OUT = sys.argv[sys.argv.index('--') + 1]
FOOT = {s: HEAD[f'Foot.{s}'].copy() for s in 'LR'}


def belt(sg):
    return Vector((sg * 0.31, -0.20, 0.78))                 # thumbs at the belt, the gloves just off the hips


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
        elif key.startswith('pole_') or key.startswith('kpole_'):
            d_ = Vector((0, -1, 0.15)) if key.startswith('kpole_') else Vector((0, 0.3, -1))
            va = va if va is not None else d_; vb = vb if vb is not None else d_
            out[key] = va.lerp(vb, k)
        else:
            va = va or (0, 0, 0); vb = vb or (0, 0, 0)
            out[key] = tuple(x + (y - x) * k for x, y in zip(va, vb))
    return out


def ease(x):
    x = min(max(x, 0.0), 1.0); return x * x * (3 - 2 * x)


START = mix(menu_idle(0), menu_idle(0), 0)
SELECT_FRAMES = 60
POP, CALL = 0.10, 1.20          # HourglassAnimator.CuckooSelectPopAt / CuckooSelectCall: out by 0.4 s, two bobs


def hump(t):
    """The bird's calls as Core/CuckooMotion draws them (Bob = max(0, sin(c / CALL * 3 pi)) after the 0.3 s slide:
    two bobs at 0-0.4 s and 0.8-1.2 s), with a quarter-size dip between them for an eased overshoot."""
    c = t - (POP + 0.3)
    if c <= 0 or c >= CALL: return 0.0
    x = math.sin(c / CALL * 3 * math.pi)
    return x if x > 0 else 0.25 * x


def select(f):
    """Cuckoo bob (0.8.7): the thumbs stay in his belt as in his MenuIdle; on each of the bird's two calls the whole
    house tips forward and bobs with a small knee dip, the head trailing the body by 2 frames; as the bird goes back
    in, a small proud nod with the chest puffed."""
    t = f / 30.0
    s = dict(START)
    b = hump(t); bh = hump(t - 2 / 30.0)
    nod = bump(t, 1.55, 2.0, 0.4)
    s['spine'] = (7 * b - 3 * nod, 0, 0)
    s['chest'] = (4 * b - 4 * nod, 0, 0)
    s['head'] = (6 * bh - 7 * nod, 0, 0)
    s['pelvis_off'] = Vector((0, 0, -0.025 * b + 0.01 * nod))
    return s


write_clip('MenuIdle', 180, True, menu_idle)
write_clip('Select', SELECT_FRAMES, False, select)
report('MenuIdle', 180); report('Select', SELECT_FRAMES)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('SAVED', OUT)
