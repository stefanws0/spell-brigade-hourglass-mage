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
from mathutils import Vector, Matrix
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'anim_kit.py')).read())
OUT = sys.argv[sys.argv.index('--') + 1]
FOOT = {s: HEAD[f'Foot.{s}'].copy() for s in 'LR'}


def belt(sg):
    return Vector((sg * 0.31, -0.20, 0.78))                 # thumbs at the belt, the gloves just off the hips


IDLE_FRAMES = 180


def _idle_curves():
    """0.8.12: the pendulum sway drives the hips; the head follows them through a loose spring (lag and a small
    overshoot at each turn) and the chest through a stiffer one, so the sway travels up the body."""
    ts = [f / 30.0 for f in range(IDLE_FRAMES)]
    tick = [wave(t, 2.0) for t in ts]
    chest = spring(tick, freq=1.6, zeta=0.6, loop=True)
    head = spring(tick, freq=1.1, zeta=0.4, loop=True)
    return tick, chest, head


_TICK, _CHEST, _HEAD = _idle_curves()


def menu_idle(f):
    t = f / 30.0
    tick, chest, head = _TICK[f % IDLE_FRAMES], _CHEST[f % IDLE_FRAMES], _HEAD[f % IDLE_FRAMES]
    breath = wave(t, 3.0)
    x = bump(t, 2.8, 4.4, 0.2) * math.sin(math.pi * (t - 2.8) / 0.4) ** 2      # 4 small flaps, smooth at the turns
    flap = x
    pole = lambda sg: Vector((sg * 1.0, 0.7, -0.5 + 0.45 * flap))
    off = Vector((0.015 * tick, 0, 0.003 * breath))
    return dict(
        pelvis_off=off, pelvis=(0, 3.0 * tick, 0),
        spine=(0, -1.5 * chest, 0), chest=(1.0 * breath, -1.0 * chest, 0), head=(0, -2.0 * head, 2.0 * head),
        hand_L=belt(1) + off, hand_R=belt(-1) + off, pole_L=pole(1), pole_R=pole(-1),      # the hands ride the hips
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
    two bobs at 0-0.4 s and 0.8-1.2 s), each with a small lean back just before it (anticipation)."""
    c = t - (POP + 0.3)
    if c <= -0.15 or c >= CALL: return 0.0
    if c < 0: return -0.25 * math.sin(math.pi * (c + 0.15) / 0.15)      # wind-up before the first bob
    x = math.sin(c / CALL * 3 * math.pi)
    return x if x > 0 else 0.3 * x                                       # and a lean back between the bobs


SELECT_FRAMES = 66                                       # 2.2 s


def _select_specs():
    """Cuckoo bob, 0.8.12: the body follows the bird's bobs through a spring (it lags, overshoots, settles), the head
    follows the body through a looser one, the hands ride the belt as the body tips, and the hips shift the weight;
    then a proud nod that settles."""
    n = SELECT_FRAMES; ts = [f / 30.0 for f in range(n)]
    tip_target = [9.0 * hump(t) for t in ts]
    tip = spring(tip_target, freq=2.2, zeta=0.55)                         # the body tips after the bird, with weight
    nod_target = [-8.0 * bump(t, 1.62, 2.12, 0.4) for t in ts]
    head = spring([tp * 1.2 + nd for tp, nd in zip(tip, nod_target)], freq=1.8, zeta=0.35)   # lags more, overshoots
    shift = spring([0.012 * math.sin(2 * math.pi * t / 1.1) * min(1, t / 0.3) * min(1, (2.2 - t) / 0.3) for t in ts], freq=1.5, zeta=0.7)
    specs = []
    piv = HEAD['Spine']
    for f, t in enumerate(ts):
        s_ = dict(START)
        b = tip[f]
        s_['spine'] = (0.6 * b, 2.0 * shift[f] / 0.012, 0)
        s_['chest'] = (0.4 * b, 0, 0)
        s_['head'] = (head[f] - 0.7 * b + 0.25 * nod_target[f], -1.5 * shift[f] / 0.012, 0)   # relative to the chest
        s_['pelvis'] = (0, -1.5 * shift[f] / 0.012, 0)
        s_['pelvis_off'] = Vector((shift[f], 0, -0.003 * max(b, 0) + 0.006 * (-nod_target[f] / 8.0)))
        for side in 'LR':                                                  # thumbs stay in the belt as the body tips
            h_ = START[f'hand_{side}']
            r = Matrix.Rotation(math.radians(0.6 * b), 3, "X")
            s_[f'hand_{side}'] = r @ (h_ - piv) + piv + Vector((shift[f], 0, 0))
        specs.append(s_)
    return specs


_SEL = None


def select(f):
    global _SEL
    if _SEL is None: _SEL = _select_specs()
    return _SEL[f]


write_clip('MenuIdle', IDLE_FRAMES, True, menu_idle)
write_clip('Select', SELECT_FRAMES, False, select)
report('MenuIdle', IDLE_FRAMES); report('Select', SELECT_FRAMES)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('SAVED', OUT)
