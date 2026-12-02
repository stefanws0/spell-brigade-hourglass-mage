# Candle Clock's own select-screen clips (0.8.3), replacing Horatio's clock-hand MenuIdle and twirl Select:
#   MenuIdle (6 s loop): the monk holds both mitts cupped in front of him under the candle's dish, as if guarding the
#     flame from a draught; slow breathing, a gentle side sway, and once per loop a small bow.
#   Select (1.2 s): a quick monk's bow with the hands together; the flame flares in game (HourglassAnimator.PlaySelect).
#   blender -b <rigged.blend> -P menu_candle.py -- <out.blend>
# The elbows stay below the shoulders in every frame (printed as ELBOW).
import bpy, sys, os, math
from mathutils import Vector, Matrix
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'anim_kit.py')).read())
OUT = sys.argv[sys.argv.index('--') + 1]

PIV = HEAD['Spine']                       # the bow bends about the waist


def bowed(v, deg):
    return Matrix.Rotation(math.radians(deg), 3, 'X') @ (v - PIV) + PIV


def menu_idle(f):
    t = f / 30.0
    breath = wave(t, 3.0)                 # two breaths per loop
    sway = wave(t, 6.0)
    bow = 14 * bump(t, 3.4, 5.0, 0.35)
    lift = 0.012 * breath
    hand = lambda sg, dx, dz: bowed(Vector((sg * (0.11 + dx), -0.25, 0.99 + dz + lift)), bow * 0.9)
    return dict(
        pelvis_off=Vector((0.012 * sway, 0, 0.004 * breath)), pelvis=(0, 2.0 * sway, 0),
        spine=(bow * 0.45, -1.2 * sway, 0), chest=(1.2 * breath + bow * 0.45, -0.8 * sway, 0),
        neck=(bow * 0.1, 0, 0), head=(-1.0 * breath, 1.0 * sway, 0),
        hand_L=hand(1, 0.006 * breath, 0.0), hand_R=hand(-1, 0.006 * breath, 0.0),
        pole_L=Vector((0.6, 0.3, -1)), pole_R=Vector((-0.6, 0.3, -1)),
        bend_L=(-35, 0, 25), bend_R=(-35, 0, -25))


def select(f):
    t = f / 30.0
    bow = 26 * bump(t, 0.05, 1.15, 0.38)
    hand = lambda sg: bowed(Vector((sg * 0.05, -0.24, 1.0)), bow)
    return dict(
        pelvis_off=Vector((0, 0.02 * bow / 26, -0.015 * bow / 26)),
        spine=(bow * 0.5, 0, 0), chest=(bow * 0.5, 0, 0), neck=(bow * 0.1, 0, 0),
        hand_L=hand(1), hand_R=hand(-1), pole_L=Vector((0.7, 0.4, -1)), pole_R=Vector((-0.7, 0.4, -1)),
        bend_L=(-20, 0, 35), bend_R=(-20, 0, -35))


write_clip('MenuIdle', 180, True, menu_idle)
write_clip('Select', 36, False, select)
report('MenuIdle', 180); report('Select', 36)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('SAVED', OUT)
