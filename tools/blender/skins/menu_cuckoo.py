# Cuckoo Clock's own select-screen clips, replacing Horatio's clock-hand MenuIdle and twirl Select:
#   MenuIdle (6 s loop, 0.8.3): the woodcarver stands with his thumbs in his belt and sways side to side like a
#     pendulum (one tick a second); half way through, while the bird peeks out (HourglassAnimator), a small wing-flap
#     of the elbows.
#   Select (2.3 s, 0.8.5): a quick Schuhplattler, the Bavarian slap dance, on a bouncy beat: both hands slap the thighs,
#     a clap, the left knee comes up and the left hand slaps it, the same on the right, the left boot is lifted out to the
#     side (knee turned out) and the left hand slaps its outside (0.8.6), then a hop and a stomp with a clap, when the bird pops out (HourglassAnimator).
#     His arms are short: a hand can only reach the knee or boot on its own side, raised high, never across the body.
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


HIP = {s: HEAD[f'Thigh.{s}'].copy() for s in 'LR'}
D = 0.06                                                # crouch depth of the bouncy stance


def stance(bounce=1.0, **kw):
    """Knees bent, leaning in: the Plattler's ready stance; keyword parts override."""
    s = dict(pelvis_off=Vector((0, 0, -D * bounce)), spine=(5, 0, 0), chest=(3, 0, 0), head=(-10, 0, 0),
             hand_L=Vector((0.28, -0.25, 0.80)), hand_R=Vector((-0.28, -0.25, 0.80)),
             pole_L=Vector((0.9, 0.4, -1)), pole_R=Vector((-0.9, 0.4, -1)), bend_L=(-20, 0, 0), bend_R=(-20, 0, 0))
    s.update(kw); return s


def knee_up(sg):
    """The knee on side sg raised high (thigh near level), the same-side hand slapping its top."""
    s_ = 'L' if sg > 0 else 'R'; o = 'R' if sg > 0 else 'L'
    return stance(**{f'foot_{s_}': Vector((sg * 0.18, -0.24, 0.40)), f'hand_{s_}': Vector((sg * 0.22, -0.24, 0.72)),
                     f'bend_{s_}': (60, 0, 0), f'hand_{o}': Vector((-sg * 0.38, 0.02, 0.74)),
                     f'pole_{o}': Vector((-sg, 0.6, -1)), 'spine': (8, 0, -8 * sg), 'chest': (4, 0, -6 * sg),
                     'pelvis': (0, -4 * sg, 0)})


def boot_slap():
    """The left foot lifted out to the side, knee turned out, the boot up near belt height; leaning over to it, the
    left hand slaps the outside of the boot (the Plattler's shoe slap)."""
    return stance(0.8, foot_L=Vector((0.40, -0.12, 0.47)), kpole_L=Vector((1, -0.5, 0.3)),
                  hand_L=Vector((0.43, -0.13, 0.66)), bend_L=(20, 0, 60), pole_L=Vector((1, 0.5, -0.6)),
                  hand_R=Vector((-0.30, -0.16, 0.80)), spine=(4, 14, 0), chest=(2, 8, 0), head=(-6, -10, 0),
                  pelvis_off=Vector((-0.03, 0, -0.05)))


SLAP_THIGHS = stance(1.3, hand_L=Vector((0.25, -0.17, 0.68)), hand_R=Vector((-0.25, -0.17, 0.68)),
                     bend_L=(60, 0, 10), bend_R=(60, 0, -10), spine=(8, 0, 0))
CLAP = stance(0.4, hand_L=Vector((0.07, -0.32, 0.81)), hand_R=Vector((-0.07, -0.32, 0.81)), bend_L=(-15, 0, 25),
              bend_R=(-15, 0, -25), spine=(4, 0, 0), chest=(0, 0, 0), head=(-4, 0, 0))
UP = Vector((0, 0, 0.09))
HOP = stance(0, pelvis_off=UP, foot_L=FOOT['L'] + UP * 0.9, foot_R=FOOT['R'] + UP * 0.9, toe_L=(-12, 0, 0),
             toe_R=(-12, 0, 0), hand_L=Vector((0.34, -0.10, 0.84)), hand_R=Vector((-0.34, -0.10, 0.84)),
             spine=(-4, 0, 0), chest=(-4, 0, 0), head=(-10, 0, 0))
STOMP = stance(1.3, hand_L=Vector((0.06, -0.33, 0.79)), hand_R=Vector((-0.06, -0.33, 0.79)), bend_L=(-15, 0, 25),
               bend_R=(-15, 0, -25), foot_R=FOOT['R'] + Vector((0, -0.03, 0)))
START = mix(menu_idle(0), menu_idle(0), 0)

def lift(pose, dz=0.05, dout=0.03):
    """Anticipation / follow-through around a slap: both hands a little up and out from where they hit."""
    q = dict(pose)
    for s_, sg in (('L', 1), ('R', -1)):
        if q.get(f'hand_{s_}') is not None: q[f'hand_{s_}'] = q[f'hand_{s_}'] + Vector((sg * dout, 0, dz))
    return q


# (time in s, pose). Each slap has a wind-up just before it and a small rebound after it; the whole thing is played
# through a Catmull-Rom spline, so it eases and overshoots a little instead of moving key to key in straight lines
KEYS = [(0.00, START), (0.12, stance(0.6)), (0.22, lift(SLAP_THIGHS, 0.07)), (0.30, SLAP_THIGHS),
        (0.38, lift(SLAP_THIGHS, 0.03)), (0.47, lift(CLAP, 0.0, 0.06)), (0.55, CLAP), (0.64, lift(CLAP, 0.02, 0.03)),
        (0.77, lift(knee_up(1), 0.07)), (0.86, knee_up(1)), (0.95, lift(knee_up(1), 0.03)), (1.06, stance(0.7)),
        (1.16, lift(knee_up(-1), 0.07)), (1.25, knee_up(-1)), (1.34, lift(knee_up(-1), 0.03)), (1.46, stance(0.7)),
        (1.58, lift(boot_slap(), 0.07)), (1.68, boot_slap()), (1.77, lift(boot_slap(), 0.03)), (1.87, stance(1.0)),
        (2.00, HOP), (2.12, STOMP), (2.20, stance(0.9)), (2.36, START)]
SELECT_FRAMES = 71
TORSO_KEYS = ('pelvis_off', 'pelvis', 'spine', 'chest', 'foot_L', 'foot_R', 'kpole_L', 'kpole_R', 'toe_L', 'toe_R')
ARM_KEYS = {s_: (f'hand_{s_}', f'pole_{s_}', f'bend_{s_}') for s_ in 'LR'}


def spline(t):
    """Catmull-Rom through KEYS at time t (uniform in the key index)."""
    t = min(max(t, 0.0), KEYS[-1][0])
    i = max(j for j in range(len(KEYS) - 1) if KEYS[j][0] <= t) if t < KEYS[-1][0] else len(KEYS) - 2
    t0, t1 = KEYS[i][0], KEYS[i + 1][0]; u = (t - t0) / (t1 - t0)
    P = [KEYS[max(i - 1, 0)][1], KEYS[i][1], KEYS[i + 1][1], KEYS[min(i + 2, len(KEYS) - 1)][1]]
    b = [(-u ** 3 + 2 * u * u - u) / 2, (3 * u ** 3 - 5 * u * u + 2) / 2, (-3 * u ** 3 + 4 * u * u + u) / 2, (u ** 3 - u * u) / 2]
    # mix() interpolates, so do the 4-point sum as two lerps of pairs and a lerp between them (exact for linear parts)
    left = mix(P[0], P[1], b[1] / (b[0] + b[1])) if abs(b[0] + b[1]) > 1e-6 else P[1]
    right = mix(P[2], P[3], b[3] / (b[2] + b[3])) if abs(b[2] + b[3]) > 1e-6 else P[2]
    return mix(left, right, (b[2] + b[3]))


def select(f):
    """The hips and torso lead; the left arm follows 2 frames later, the right 3 (no two limbs land on the same frame
    except the claps), the head lags 4 frames and overshoots through the spline. On top: a continuous bounce on the
    beat with a dip on each landing, the hips swaying side to side and the head tilting with the beats."""
    t = f / 30.0
    body = spline(t); arm_l = spline(t - 2 / 30.0); arm_r = spline(t - 3 / 30.0); head = spline(t - 4 / 30.0)
    s = dict(body)
    for k_ in ARM_KEYS['L']:
        if k_ in arm_l: s[k_] = arm_l[k_]
    for k_ in ARM_KEYS['R']:
        if k_ in arm_r: s[k_] = arm_r[k_]
    for k_ in ('neck', 'head'):
        if k_ in head: s[k_] = head[k_]
    live = min(1.0, t / 0.12) * min(1.0, max(0.0, (KEYS[-1][0] - t) / 0.12))     # fade in/out of the idle pose
    beat = 0.3
    bounce = -0.014 * abs(math.sin(math.pi * t / beat)) * live
    sway = 3.5 * math.sin(2 * math.pi * t / (2 * beat)) * live
    tilt = 4.0 * math.sin(2 * math.pi * t / (2 * beat) + 0.8) * live
    off = Vector((0.008 * math.sin(2 * math.pi * t / (2 * beat)) * live, 0, bounce))
    po = s.get('pelvis_off', Vector()); s['pelvis_off'] = po + off
    for s_ in 'LR':                                    # the hands ride the bounce, so it never pushes a slap deeper
        if s.get(f'hand_{s_}') is not None:
            h_ = s[f'hand_{s_}'] + off
            # the spline may overshoot a hand up under the house's front: keep the fists below its carved bottom
            if abs(h_.x) < 0.36 and h_.y < -0.12: h_.z = min(h_.z, 0.80 + off.z)
            s[f'hand_{s_}'] = h_
    pv = s.get('pelvis', (0, 0, 0)); s['pelvis'] = (pv[0], pv[1] + sway, pv[2])
    hd = s.get('head', (0, 0, 0)); s['head'] = (hd[0], hd[1] + tilt, hd[2])
    return s


write_clip('MenuIdle', 180, True, menu_idle)
write_clip('Select', SELECT_FRAMES, False, select)
report('MenuIdle', 180); report('Select', SELECT_FRAMES)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('SAVED', OUT)
