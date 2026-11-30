# Pocket Watch's own select-screen clips:
#   MenuIdle (5.6 s loop, 0.8.8): Horatio's alternating clock-hand idle: one nearly straight arm swings up from the
#     shoulder until the hand is beside the watch (the arm ~130 deg up from hanging: the hand reaches the side of the big watch), holds, and comes all the way
#     back down to his side, then the other arm. Frame 0 and the loop's end are the same pose (right arm up).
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
DOWN_E, UP_E = -52.0, 40.0                              # upper-arm elevation (deg from level): at his side / raised
AZ = 10.0                                               # how far the raise swings forward of straight out sideways


def raise_curve(t, t0):
    """0..1..0 for one arm: eased rise from t0, a short hold at the top, eased fall; 0 the rest of the loop."""
    x = (t - t0) % LOOP
    rise, hold, fall = 0.9, 0.5, 0.9
    if x < rise: u = x / rise; return u * u * (3 - 2 * u)
    if x < rise + hold: return 1.0
    if x < rise + hold + fall: u = (x - rise - hold) / fall; return 1 - u * u * (3 - 2 * u)
    return 0.0


def arm_target(sg, a):
    """Hand target for a nearly straight arm swung up from the shoulder to elevation lerp(DOWN_E, UP_E, a)."""
    S = HEAD[f'UpperArm.{"L" if sg > 0 else "R"}']
    e = math.radians(DOWN_E + (UP_E - DOWN_E) * a); az = math.radians(AZ * a)
    d = Vector((sg * math.cos(e) * math.cos(az), -math.cos(e) * math.sin(az) - 0.12, math.sin(e))).normalized()
    reach = (LEN[f'UpperArm.{"L" if sg > 0 else "R"}'] + LEN[f'LowerArm.{"L" if sg > 0 else "R"}']) * 0.95
    return S + d * reach


def menu_idle(f):
    """Horatio's alternating clock-hand idle: the right arm swings up beside the watch while the left rests, then
    they swap; each loop starts with the right arm at the top."""
    t = f / 30.0
    ar = raise_curve(t, -1.15)                           # right arm: at the top at t = 0 (and at the loop's end)
    al = raise_curve(t, -1.15 + LOOP / 2)                # left arm: the same half a loop later
    breath = math.sin(2 * math.pi * t / (LOOP / 2))
    lean = ar - al                                        # the body leans a touch away from the raised arm
    return dict(pelvis_off=Vector((0, 0, 0.004 * breath)), spine=(0, 1.5 * lean, 0), chest=(1.2 * breath, 1.5 * lean, 0),
                head=(-1.0 * breath, -2.0 * lean, 0),
                hand_L=arm_target(1, al), hand_R=arm_target(-1, ar),
                pole_L=Vector((0.2, 0.6, -1.0)), pole_R=Vector((-0.2, 0.6, -1.0)),
                bend_L=(-8 * al, 0, -10 * al), bend_R=(-8 * ar, 0, 10 * ar))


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
