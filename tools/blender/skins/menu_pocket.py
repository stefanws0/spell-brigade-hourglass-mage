# Pocket Watch's own Select (0.8.5), replacing Horatio's twirl: he presents his watch face. The right hand comes up
# palm-up beside the face as if showing it off while the clock hands put on their show in game (ClockHandsMotion.Show:
# a fast spin, a snap back onto 12); the head bobs with the spin and nods on the snap; then a short gentleman's bow
# with the hand to the chest and the other arm swept out low. MenuIdle stays Horatio's (menuidle_lower.py).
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


def select(f):
    t = f / 30.0
    up = ease(t / 0.25) * (1 - ease((t - 1.40) / 0.15))           # presenting hand up, then into the bow
    bow_k = bump(t, 1.40, 1.80, 0.45)
    bow = 20 * bow_k
    spin = 0.0 if t < SPIN0 or t > SPIN1 else (t - SPIN0) / (SPIN1 - SPIN0)
    bob = 5 * math.sin(2 * math.pi * (spin * spin * 3.0)) * (1 if SPIN0 < t < SPIN1 else 0)   # speeds up with the hands
    nod = 9 * bump(t, SPIN1, SNAP1 + 0.05, 0.4)
    present = Vector((-0.46, -0.17, 0.78)); rest_r = Vector((-0.28, -0.12, 0.66)); chest_r = Vector((-0.12, -0.33, 0.80))
    hip_l = Vector((0.27, -0.10, 0.63)); sweep_l = Vector((0.44, -0.10, 0.63))
    hr = rest_r.lerp(present, up).lerp(chest_r, bow_k)
    hl = hip_l.lerp(sweep_l, bow_k)
    return dict(
        pelvis_off=Vector((0, 0.01 * bow_k, -0.01 * bow_k)),
        spine=(bow * 0.5 - 2 * up, 0, 0), chest=(bow * 0.5 - 3 * up, 0, 3 * up), neck=(0, 0, 0),
        head=(nod - 4 * up, bob + 5 * up, 0),                     # tilts away from the presenting hand
        hand_R=bowed(hr, bow), hand_L=bowed(hl, bow * 0.5),
        pole_R=Vector((-0.8, 0.4, -1)), pole_L=Vector((0.9, 0.5, -1)),
        bend_R=(-15 * up, 0, 60 * up), bend_L=(0, 0, -15))


write_clip('Select', 54, False, select)
report('Select', 54)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('SAVED', OUT)
