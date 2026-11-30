# Pocket Watch's own select-screen clips:
#   MenuIdle (5.6 s loop, 0.8.7): the clock-hand idle redone with the arms doing the moving. Both hands start up beside
#     the watch, tick down in clock-hand steps to his sides (each arm swinging at the shoulder and unbending at the
#     elbow, the left a moment behind the right), rest there with a breath, then tick back up beside the watch. The
#     elbows stay below the shoulders; the wrists hardly turn. Frame 0 and the loop's end are the same pose.
#   Select (1.8 s, 0.8.5): he presents his watch face. The right hand comes up palm-up beside it while the clock hands put
#     on their show in game (ClockHandsMotion.Show: a fast spin, a snap back onto 12); a small nod on the snap (0.8.7:
#     no head tilt, it pulled the collar); then a short gentleman's bow with the hand stopping just in front of the
#     lapel and the other arm swept out low.
#   blender -b <rigged.blend> -P menu_pocket.py -- <out.blend>
import bpy, sys, os, math
from mathutils import Vector, Matrix
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'anim_kit.py')).read())
OUT = sys.argv[sys.argv.index('--') + 1]
PIV = HEAD['Spine']
SPIN0, SPIN1, SNAP1 = 0.15, 1.15, 1.45          # Core/ClockHandsMotion: ShowDelay, + ShowSpinTime, + ShowSnapTime


def bowed(v, deg):
    return Matrix.Rotation(math.radians(deg), 3, 'X') @ (v - PIV) + PIV


def ease(x):
    x = min(max(x, 0.0), 1.0); return x * x * (3 - 2 * x)


# ---------------- MenuIdle ----------------
IDLE_FRAMES = 168
LOOP = IDLE_FRAMES / 30.0
UP = lambda sg: Vector((sg * 0.56, -0.06, 0.96))        # beside the watch rim, elbow bent, a gap to the rim
DOWN = lambda sg: Vector((sg * 0.40, -0.12, 0.60))      # at his side
TICKS = 5


def ticked(x):
    """0..1 in TICKS clock-hand steps: each step eases in quickly and settles with a small overshoot."""
    x = min(max(x, 0.0), 1.0) * TICKS
    k = min(int(x), TICKS - 1); u = x - k
    step = min(u / 0.45, 1.0)
    c1 = 1.70158 * 0.5; c3 = c1 + 1; s = step - 1
    return (k + 1 + c3 * s ** 3 + c1 * s * s) / TICKS


def arm_phase(t):
    """1 = up beside the head, 0 = down at the side; up at both ends of the loop."""
    a, b, c, d = 0.25, 2.05, 3.35, 5.15                  # start down, reach the bottom, start up, reach the top
    if t < a or t >= d: return 1.0
    if t < b: return 1.0 - ticked((t - a) / (b - a))
    if t < c: return 0.0
    return ticked((t - c) / (d - c))


def arm(sg, p):
    h = DOWN(sg).lerp(UP(sg), p) + Vector((sg * 0.07 * math.sin(math.pi * p), -0.04 * math.sin(math.pi * p), 0))
    pole = Vector((sg * 1.0, 0.2, -1.0))
    return h, pole


def menu_idle(f):
    t = f / 30.0
    pr = arm_phase(t); pl = arm_phase((t - 0.12) % LOOP)  # the left a moment behind the right
    hr, polr = arm(-1, pr); hl, poll = arm(1, pl)
    breath = math.sin(2 * math.pi * t / (LOOP / 2))
    sway = math.sin(2 * math.pi * t / LOOP)
    return dict(pelvis_off=Vector((0.006 * sway, 0, 0.004 * breath)), pelvis=(0, 1.5 * sway, 0),
                spine=(0, -1.0 * sway, 0), chest=(1.2 * breath, 0, 0), head=(-1.0 * breath, 0, 0),
                hand_L=hl, hand_R=hr, pole_L=poll, pole_R=polr,
                bend_L=(-10 * pl, 0, 0), bend_R=(-10 * pr, 0, 0))


# ---------------- Select ----------------
def select(f):
    t = f / 30.0
    up = ease(t / 0.25) * (1 - ease((t - 1.40) / 0.15))           # presenting hand up, then into the bow
    bow_k = bump(t, 1.40, 1.80, 0.45)
    bow = 20 * bow_k
    nod = 5 * bump(t, SPIN1, SNAP1 + 0.05, 0.4)
    present = Vector((-0.46, -0.17, 0.78)); rest_r = Vector((-0.38, -0.14, 0.64)); chest_r = Vector((-0.12, -0.38, 0.80))
    hip_l = Vector((0.38, -0.14, 0.64)); sweep_l = Vector((0.46, -0.10, 0.64))
    hr = rest_r.lerp(present, up).lerp(chest_r, bow_k)
    hl = hip_l.lerp(sweep_l, bow_k)
    return dict(
        pelvis_off=Vector((0, 0.01 * bow_k, -0.01 * bow_k)),
        spine=(bow * 0.5 - 2 * up, 0, 0), chest=(bow * 0.5 - 3 * up, 0, 0),
        head=(nod - 3 * up, 0, 0),                                  # nod only: a tilt dragged the collar along
        hand_R=bowed(hr, bow), hand_L=bowed(hl, bow * 0.5),
        pole_R=Vector((-0.8, 0.4, -1)), pole_L=Vector((0.9, 0.5, -1)),
        bend_R=(-15 * up, 0, 60 * up), bend_L=(0, 0, -10))


write_clip('MenuIdle', IDLE_FRAMES, True, menu_idle)
write_clip('Select', 54, False, select)
report('MenuIdle', IDLE_FRAMES); report('Select', 54)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('SAVED', OUT)
