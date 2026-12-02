# Pocket Watch's own select-screen clips:
#   MenuIdle (5.6 s loop, 0.8.11): Horatio's own clock-hand idle: his clip is read from the rig and each nearly
#     straight arm follows it round like a clock hand in his ticks and timing (the left from the top down through 3 to
#     about 5 o'clock, the right from 7 up through 9 to the top, each swinging back in one sweep, alternating). His full
#     range, stopped only where the glove would come within 3 cm of the watch rim (about 1:50 o'clock) or the coat.
#   Select (2.5 s, 0.8.5; slowed 0.8.12): he presents his watch face. The right hand comes up palm-up beside it while the clock hands put
#     on their show in game (ClockHandsMotion.Show: a fast spin, a snap back onto 12); a small nod on the snap (0.8.7:
#     no head tilt, it pulled the collar); then a short gentleman's bow with both arms swept out low (0.8.18: the
#     right hand no longer comes in to the lapel, under the chain).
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
LO_E, HI_E = -54.0, 36.0                                # his range, stopped where the glove clears the rim and coat by 3 cm
SRC_LO, SRC_HI = -62.0, 86.0                            # the range Horatio's own MenuIdle uses (about 5 to 12:30 o'clock)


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
    """Horatio's elevation as it is (0.8.11: his full range), only stopped at HI_E, where the glove would reach the rim."""
    return min(max(e, LO_E), HI_E)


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
HEAD_COUNTER = 0.6
SELECT_FRAMES = 75                                       # 2.5 s (0.8.12; was 1.8 s): Horatio's Select pace
# 0.8.18: the chain hangs in front of the right shoulder (x -0.39..-0.47, y -0.10..-0.27 from the shoulder up) and
# across the chest (front at y -0.36, z 0.65-0.80). The presenting hand used to rise through its strand (0.8.17: the
# forearm crossed the chain in 63 of 75 frames) and the bow put the hand on the chest under it. Now the elbow stays
# down at the side and the forearm comes forward low and outside the strand, and the bow sweeps this hand out low like
# the other one: tools/clip_check.py --arms --chain finds no arm edge through the chain in any frame.
PRESENT = Vector((-0.66, -0.24, 0.76))                  # palm up, out to the side and forward, under the strand's foot
REST_R = Vector((-0.46, -0.12, 0.60))                   # where it starts and ends: far enough out that the path up
SWEEP_R = Vector((-0.50, -0.08, 0.62))                  #   and over into the bow never comes in across the chest
POLE_R = Vector((-1, 0.3, -1))                          # the elbow down and out


def select(f):
    """0.8.12: slowed to Horatio's Select pace (peak arm speed at or under his, no arm move shorter than 6 frames):
    the presenting hand rises over 0.6 s, stays up through the hands' show, and the bow eases in over 0.5 s, holds a
    beat and eases back up."""
    t = f / 30.0
    up = ease(t / 0.6) * (1 - ease((t - 1.55) / 0.5))              # presenting hand up, then over into the bow
    bow_k = bump(t, 1.55, 2.5, 0.42)
    bow = 18 * bow_k
    nod = 5 * bump(t, SPIN1 - 0.05, SNAP1 + 0.25, 0.4)
    hr = REST_R.lerp(PRESENT, up).lerp(SWEEP_R, bow_k)
    hip_l = Vector((0.38, -0.14, 0.64)); sweep_l = Vector((0.46, -0.10, 0.64))
    hl = hip_l.lerp(sweep_l, bow_k)
    return dict(
        pelvis_off=Vector((0, 0.01 * bow_k, 0)),               # 0.8.13: no sink (kept the watch above 4 cm of drop)
        spine=(bow * 0.5 - 2 * up, 0, 0), chest=(bow * 0.5 - 3 * up, 0, 0),
        # 0.8.13: the head leans back against half the bow, so the watch tips at most ~9 deg in the world and stays
        # above the collar (the full 18 deg read as the face sunk and squashed from the lobby camera)
        head=(nod - 3 * up - HEAD_COUNTER * bow, 0, 0),             # nod only: a tilt dragged the collar along
        hand_R=bowed(hr, bow), hand_L=bowed(hl, bow * 0.5),
        pole_R=POLE_R, pole_L=Vector((0.9, 0.5, -1)),
        bend_R=(-15 * up, 0, 60 * up), bend_L=(0, 0, -10))


write_clip('MenuIdle', IDLE_FRAMES, True, menu_idle)
write_clip('Select', SELECT_FRAMES, False, select)
report('MenuIdle', IDLE_FRAMES); report('Select', SELECT_FRAMES)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('SAVED', OUT)
