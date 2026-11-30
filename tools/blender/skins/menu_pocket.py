# Pocket Watch's own select-screen clips:
#   MenuIdle (5.6 s loop, 0.8.10): Horatio's own clock-hand idle: his clip is read from the rig and each arm follows
#     it round like a clock hand in ticks (the left from 12 down through 3 to about 5 o'clock, the right from 7 up
#     through 9 to about 11, each swinging back in one sweep, alternating), squeezed into the elevations the coat and
#     gloves can take (nearly straight arms). Frame 0 and the loop's end are the same pose, as in his.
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
LO_E, HI_E = -48.0, 30.0                                # the safe range of the arm's elevation (deg from level)
SRC_LO, SRC_HI = -62.0, 86.0                            # the range Horatio's own MenuIdle uses (6 o'clock-ish to 12)


def horatio_elevations():
    """Elevation of each arm (shoulder to wrist, degrees above level, measured outwards in the front plane) in every
    frame of Horatio's own MenuIdle, read from the rig's action before it is replaced. His arms go round like clock
    hands in ticks: the left (the viewer's right) from 12 down through 3 to about 5 o'clock, the right from 7 up
    through 9 to about 11, each then swinging back in one sweep, alternating."""
    act = bpy.data.actions['MenuIdle']; rig.animation_data.action = act
    if act.slots: rig.animation_data.action_slot = act.slots[0]
    out = {'L': [], 'R': []}
    for f in range(IDLE_FRAMES):
        bpy.context.scene.frame_set(f)
        for s_, sg in (('L', 1), ('R', -1)):
            d = rig.pose.bones[f'LowerArm.{s_}'].tail - rig.pose.bones[f'UpperArm.{s_}'].head
            out[s_].append(math.degrees(math.atan2(d.z, sg * d.x)))
    return out


SRC = horatio_elevations()


def arm_target(sg, e_deg):
    """Hand target for a nearly straight arm at elevation e_deg in the front plane (a touch forward)."""
    s_ = 'L' if sg > 0 else 'R'
    S = HEAD[f'UpperArm.{s_}']; e = math.radians(e_deg)
    d = Vector((sg * math.cos(e), -0.10, math.sin(e))).normalized()
    return S + d * (LEN[f'UpperArm.{s_}'] + LEN[f'LowerArm.{s_}']) * 0.95


def mapped(e):
    """Horatio's elevation squeezed into the safe range: same ticks and timing, a smaller sweep at the top."""
    k = min(max((e - SRC_LO) / (SRC_HI - SRC_LO), 0.0), 1.0)
    return LO_E + (HI_E - LO_E) * k


def menu_idle(f):
    """Horatio's own clock-hand idle on the Pocket Watch: both arms go round in ticks exactly as his do (his clip is
    the timing source), within the elevations the coat and gloves can take."""
    t = f / 30.0
    el, er = mapped(SRC['L'][f]), mapped(SRC['R'][f])
    breath = math.sin(2 * math.pi * t / (LOOP / 2))
    return dict(pelvis_off=Vector((0, 0, 0.004 * breath)), chest=(1.2 * breath, 0, 0), head=(-1.0 * breath, 0, 0),
                hand_L=arm_target(1, el), hand_R=arm_target(-1, er),
                pole_L=Vector((0.2, 0.6, -1.0)), pole_R=Vector((-0.2, 0.6, -1.0)),
                bend_L=(0, 0, -6), bend_R=(0, 0, 6))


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
