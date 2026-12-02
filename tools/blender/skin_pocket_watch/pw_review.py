# Review renders of the Pocket Watch skin the way the game draws it (tools/blender/runtime_preview.py's maths: HGM +
# HGA skinned in numpy in Unity space, back faces culled) plus the clock hands hung under the Head bone and turned by
# a Python copy of Core/ClockHandsMotion.cs.
#   blender -b -P pw_review.py -- <skin.hgm> <skin.hga> <skin.png> <hands.hgm> <hands.json> <hands.png> <out_dir> <jobs> [views] [res]
# jobs: "Clip:f,f;Clip:f" renders those frames (hands at their start time, 10:10), or
#       "GIF:<seconds>:<fps>:<lastgrain_at>:<hold>" renders gif_000.png.. : Idle by time, Last Grain at <lastgrain_at> s
#       (the Flip twirl plays and the hands rewind, freeze for <hold> s, then tick again).
# views: front back side sideL threequarter top55 face (comma list)
import bpy, sys, os, math, struct, json
import numpy as np
from mathutils import Vector

argv = sys.argv[sys.argv.index('--') + 1:]
HGM, HGA, TEX, HHGM, HJSON, HTEX, OUT = [os.path.abspath(x) for x in argv[:7]]
JOBS = argv[7]
VIEWS = argv[8].split(',') if len(argv) > 8 else ['front', 'back', 'side', 'threequarter']
RES = int(argv[9]) if len(argv) > 9 else 400
os.makedirs(OUT, exist_ok=True)
DT = np.dtype([('p', '<f4', 3), ('n', '<f4', 3), ('uv', '<f4', 2), ('b', '<i4', 4), ('w', '<f4', 4)])


def read_hgm(path):
    d = open(path, 'rb').read(); assert d[:4] == b'HGM1'
    _, nv, ni, nb = struct.unpack_from('<4i', d, 4); o = 20; names = []
    for _ in range(nb):
        l = struct.unpack_from('<i', d, o)[0]; names.append(d[o + 4:o + 4 + l].decode()); o += 4 + l
    V = np.frombuffer(d, dtype=DT, count=nv, offset=o)
    I = np.frombuffer(d, '<i4', ni, o + nv * 64).reshape(-1, 3)
    return names, V, I


names, V, IDX = read_hgm(HGM)
HAS_HANDS = os.path.basename(HHGM) != '-'
if HAS_HANDS:
    hnames, HV, HIDX = read_hgm(HHGM)
    HJ = json.load(open(HJSON))
else:
    hnames, HV, HIDX, HJ = ['HandHour'], np.zeros(0, DT), np.zeros((0, 3), int), {'pivot': [0, 0, 0], 'normal': [0, 0, 1]}
a = open(HGA, 'rb').read(); assert a[:4] == b'HGA1'
_, bc = struct.unpack_from('<ii', a, 4); o = 12; bones = []
for _ in range(bc):
    l = struct.unpack_from('<i', a, o)[0]; name = a[o + 4:o + 4 + l].decode(); o += 4 + l
    parent = struct.unpack_from('<i', a, o)[0]; o += 4
    rp = struct.unpack_from('<3f', a, o); o += 12; rr = struct.unpack_from('<4f', a, o); o += 16
    bp = np.array(struct.unpack_from('<16f', a, o)).reshape(4, 4); o += 64
    bones.append((name, parent, rp, rr, bp))
cc = struct.unpack_from('<i', a, o)[0]; o += 4; clips = {}
for _ in range(cc):
    l = struct.unpack_from('<i', a, o)[0]; name = a[o + 4:o + 4 + l].decode(); o += 4 + l
    fps, frames = struct.unpack_from('<fi', a, o); o += 8; o += 1
    clips[name] = np.frombuffer(a, '<f4', frames * bc * 7, o).reshape(frames, bc, 7); o += frames * bc * 7 * 4
HEAD = [b[0] for b in bones].index('Head')


def trs(p, q):
    x, y, z, w = q
    R = np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)],
                  [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)],
                  [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])
    M = np.eye(4); M[:3, :3] = R; M[:3, 3] = p; return M


def U(p): return np.stack([-p[:, 0], p[:, 2], -p[:, 1]], 1).astype(float)      # Blender -> Unity
def Bl(u): return np.stack([-u[:, 0], -u[:, 2], u[:, 1]], 1)                    # Unity -> Blender


P_u = U(V['p']); hn = [b[0] for b in bones]
remap = np.array([hn.index(n) for n in names])
Bi = np.where(V['b'] >= 0, remap[np.maximum(V['b'], 0)], 0); Wt = V['w'].astype(float)


def skin_mats(pose):
    world = []
    for k, (name, parent, rp, rr, bp) in enumerate(bones):
        L = trs(pose[k, :3], pose[k, 3:]); world.append(L if parent < 0 else world[parent] @ L)
    return np.array([world[k] @ bones[k][4] for k in range(bc)])


def skin(S):
    h = np.c_[P_u, np.ones(len(P_u))]; out = np.zeros_like(P_u)
    for j in range(4): out += Wt[:, j:j + 1] * np.einsum('nij,nj->ni', S[Bi[:, j]], h)[:, :3]
    return out


# ---- clock hands: Python copy of Core/ClockHandsMotion.cs ----
class Motion:
    STEP, EASE, HOUR_STEP, REWIND, TURNS = 6.0, 0.18, 0.5, 0.6, 2
    START_MIN, START_HOUR = 60.0, 305.0

    def __init__(self):
        self.m0, self.h0 = self.START_MIN, self.START_HOUR
        self.ticks, self.age, self.state, self.t, self.hold = 0, 0.0, 'tick', 0.0, 0.0
        self.minute, self.hour = self.m0, self.h0

    @staticmethod
    def back(x):
        c1 = 1.70158 * 0.6; c3 = c1 + 1; x -= 1; return 1 + c3 * x ** 3 + c1 * x ** 2

    @staticmethod
    def inout(x): return 4 * x ** 3 if x < 0.5 else 1 - (-2 * x + 2) ** 3 / 2

    def rewind(self, hold):
        self.state, self.t, self.hold = 'rewind', 0.0, max(hold, self.REWIND)
        self.f_min, self.f_hour = self.minute, self.hour

    def update(self, dt):
        if self.state == 'tick':
            self.age += dt
            while self.age >= 1.0: self.age -= 1.0; self.ticks += 1
            k = self.ticks - 1 + self.back(min(1.0, self.age / self.EASE)) if self.ticks > 0 else 0.0
            self.minute = (self.m0 + self.STEP * k) % 360; self.hour = (self.h0 + self.HOUR_STEP * k) % 360
        else:
            self.t += dt
            if self.t < self.REWIND:
                s = 360 * self.TURNS * self.inout(self.t / self.REWIND)
                self.minute = (self.f_min - s) % 360; self.hour = (self.f_hour - s) % 360
            else:
                self.minute, self.hour = self.f_min, self.f_hour
                if self.t >= self.hold:
                    self.state, self.m0, self.h0, self.ticks, self.age = 'tick', self.f_min, self.f_hour, 0, 0.0


def show_angles(t, m0=Motion.START_MIN, h0=Motion.START_HOUR):
    """Python copy of ClockHandsMotion.Show (0.8.5): the hands' angles t seconds into the select show."""
    DELAY, SPIN, SNAP, BACK, TURNS = 0.15, 1.0, 0.3, 60.0, 3
    tm, th = 360 * TURNS + (BACK - m0) % 360, 360 * TURNS + (BACK - h0) % 360
    if t < DELAY: return m0, h0
    if t < DELAY + SPIN:
        e = ((t - DELAY) / SPIN) ** 2; return (m0 + tm * e) % 360, (h0 + th * e) % 360
    if t < DELAY + SPIN + SNAP:
        a = (BACK - BACK * Motion.back((t - DELAY - SPIN) / SNAP)) % 360; return a, a
    return 0.0, 0.0


piv = np.array(HJ['pivot']); nrm = np.array(HJ['normal'])
HP_u = U(HV['p']); hgrp = np.array([hnames[b] for b in HV['b'][:, 0]])


def axis_rot(axis, deg):
    t = math.radians(deg); x, y, z = axis; c, s = math.cos(t), math.sin(t)
    # Unity's Quaternion.AngleAxis as a matrix (numerically the right-handed formula)
    return np.array([[c + x * x * (1 - c), x * y * (1 - c) - z * s, x * z * (1 - c) + y * s],
                     [y * x * (1 - c) + z * s, c + y * y * (1 - c), y * z * (1 - c) - x * s],
                     [z * x * (1 - c) - y * s, z * y * (1 - c) + x * s, c + z * z * (1 - c)]])


def hands_world(S, minute, hour):
    out = HP_u.copy()
    for g, ang in (('HandHour', hour), ('HandMinute', minute)):
        m = hgrp == g
        out[m] = (HP_u[m] - piv) @ axis_rot(nrm, ang).T + piv
    h = np.c_[out, np.ones(len(out))]
    return (h @ S[HEAD].T)[:, :3]


# ---- scene ----
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = 'BLENDER_EEVEE'; sc.view_settings.view_transform = 'Standard'
world = bpy.data.worlds.new('W'); sc.world = world; world.use_nodes = True
world.node_tree.nodes['Background'].inputs[0].default_value = (0.25, 0.32, 0.22, 1)
sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); sc.collection.objects.link(sun)
sun.data.energy = 3; sun.rotation_euler = (math.radians(50), 0, math.radians(-30))
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); sc.collection.objects.link(cam); sc.camera = cam
cam.data.type = 'ORTHO'; sc.render.resolution_x = sc.render.resolution_y = RES


def make(name, Vx, I, tex_path):
    mat = bpy.data.materials.new(name); mat.use_nodes = True; mat.use_backface_culling = True
    nt = mat.node_tree; tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = bpy.data.images.load(tex_path)
    tx.interpolation = 'Closest' if name == 'Hands' else 'Linear'
    nt.links.new(tx.outputs['Color'], nt.nodes['Principled BSDF'].inputs['Base Color'])
    nt.nodes['Principled BSDF'].inputs['Roughness'].default_value = 0.8
    me = bpy.data.meshes.new(name); me.from_pydata([tuple(p) for p in Vx['p']], [], [tuple(t) for t in I]); me.update()
    uvl = me.uv_layers.new()
    for poly in me.polygons:
        for li in poly.loop_indices: uvl.data[li].uv = tuple(Vx['uv'][me.loops[li].vertex_index])
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me); sc.collection.objects.link(ob); return me


body = make('Body', V, IDX, TEX)
hands = make('Hands', HV, HIDX, HTEX) if HAS_HANDS else None
PRESET = {'front': (0, 8, (0, 0, 1.0), 2.4), 'back': (180, 8, (0, 0, 1.0), 2.4), 'side': (90, 8, (0, 0, 1.0), 2.4),
          'sideL': (-90, 8, (0, 0, 1.0), 2.4), 'threequarter': (-35, 15, (0, 0, 1.0), 2.4),
          'top55': (-20, 55, (0, 0, 0.9), 2.6), 'face': (0, 4, (0, -0.2, 1.38), 1.0),
          'shoulderL': (-30, 15, (0.4, 0, 0.9), 1.0), 'shoulderR': (30, 15, (-0.4, 0, 0.9), 1.0),
          'portrait': (-18, 6, (0, 0, 1.55), 1.3)}
# 0.8.15 outfit portraits: REVIEW_PORTRAIT="yaw,pitch,x,y,z,ortho" frames the head and bust per skin;
# REVIEW_TRANSPARENT=1 renders on a transparent background (the backdrop is painted on afterwards)
if os.environ.get('REVIEW_PORTRAIT'):
    _p = [float(x) for x in os.environ['REVIEW_PORTRAIT'].split(',')]
    PRESET['portrait'] = (_p[0], _p[1], (_p[2], _p[3], _p[4]), _p[5])
if os.environ.get('REVIEW_TRANSPARENT'):
    sc.render.film_transparent = True; sc.render.image_settings.color_mode = 'RGBA'


def place(view):
    yaw, pitch, tgt, ortho = PRESET[view]
    pad = float(os.environ.get('REVIEW_HEADROOM', '0'))   # taller skins (the candle's flame): widen and raise the frame
    if view not in ('face', 'top55') and pad: tgt, ortho = (tgt[0], tgt[1], tgt[2] + pad / 2), ortho + pad
    yw, pt = math.radians(yaw), math.radians(pitch); c = Vector(tgt); dist = 8
    cam.location = c + Vector((math.sin(yw) * math.cos(pt) * dist, -math.cos(yw) * math.cos(pt) * dist, math.sin(pt) * dist))
    cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler(); cam.data.ortho_scale = ortho


EXTRA = None          # skins with other moving parts (flame, bird) hook in here (see skins/review_extras.py)
if os.environ.get('REVIEW_EXTRA'):
    exec(open(os.environ['REVIEW_EXTRA']).read())


def pose_and_render(pose, minute, hour, tag):
    S = skin_mats(pose)
    Bp = Bl(skin(S))
    for k, v in enumerate(body.vertices): v.co = Bp[k]
    body.update()
    if hands is not None:
        Hb = Bl(hands_world(S, minute, hour))
        for k, v in enumerate(hands.vertices): v.co = Hb[k]
        hands.update()
    if EXTRA: EXTRA(S, minute, hour)
    for view in VIEWS:
        place(view); sc.render.filepath = os.path.join(OUT, f'{view}_{tag}.png'); bpy.ops.render.render(write_still=True)


if JOBS.startswith('GIF:'):
    _, secs, fps, at, hold = JOBS.split(':'); secs, fps, at, hold = float(secs), float(fps), float(at), float(hold)
    m = Motion(); n = int(secs * fps); globals()['MOTION'] = m; dt = 1.0 / fps; fired = False
    idle, flip = clips['Idle'], clips['Flip']
    for i in range(n):
        t = i * dt
        if not fired and t >= at: m.rewind(hold); fired = True
        globals().update(T_NOW=t, LG_AT=at, LG_HOLD=hold)
        m.update(dt if i else 0.0)
        pose = idle[int(t * 30) % len(idle)].copy()
        ft = (t - at) * 30
        if fired and ft < len(flip):
            w = min(1.0, ft / 3, (len(flip) - ft) / 3)          # short crossfade in and out, like ClipMixer
            fpose = flip[int(ft)]
            pose[:, :3] = pose[:, :3] * (1 - w) + fpose[:, :3] * w
            q0, q1 = pose[:, 3:], fpose[:, 3:].copy()
            q1[(q0 * q1).sum(1) < 0] *= -1
            q = q0 * (1 - w) + q1 * w; pose[:, 3:] = q / np.linalg.norm(q, axis=1, keepdims=True)
        pose_and_render(pose, m.minute, m.hour, f'gif_{i:03d}')
        print('GIF', i, round(t, 2), m.state, round(m.minute, 1), round(m.hour, 1))
elif JOBS.startswith('SEQ:'):
    # every frame of one clip at 30 fps, the moving parts fired at <fire_at> s (-1: never) like the game does
    _, clip, at, hold, call = JOBS.split(':'); at, hold, call = float(at), float(hold), float(call)
    for f in range(len(clips[clip])):
        globals().update(T_NOW=f / 30.0, LG_AT=at if at >= 0 else None, LG_HOLD=hold, LG_CALL=call)
        mi, hr = show_angles(f / 30.0) if (clip == 'Select' and os.environ.get('REVIEW_HANDS_SHOW')) else (Motion.START_MIN, Motion.START_HOUR)
        pose_and_render(clips[clip][f], mi, hr, f'{clip}_seq_{f:03d}')
else:
    for job in JOBS.split(';'):
        clip, frs = job.split(':')
        for f in (int(x) for x in frs.split(',')):
            mi, hr = show_angles(f / 30.0) if (clip == 'Select' and os.environ.get('REVIEW_HANDS_SHOW')) else (Motion.START_MIN, Motion.START_HOUR)
            pose_and_render(clips[clip][f % len(clips[clip])], mi, hr, f'{clip}_{f:03d}')
print('REVIEW done', OUT)
