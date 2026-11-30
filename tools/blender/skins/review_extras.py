# Extra moving parts for skin_pocket_watch/pw_review.py (exec'd into its namespace when REVIEW_EXTRA points here):
#   REVIEW_FLAME=<CandleFlame.json>:<FlameMask.png>  the Candle Clock's flame cards (Python copy of Core/FlameMotion)
#   REVIEW_BIRD=<CuckooBird.hgm>:<CuckooBird.json>:<CuckooBird.png>  the Cuckoo's bird (copy of Core/CuckooMotion)
# In GIF mode both react to the Last Grain moment like the game: the flame flares for the hold, the bird pops out.
import os, json, math
import numpy as np

T_NOW, LG_AT, LG_HOLD = 0.0, None, 6.0


def _rot_y(deg):
    c, s_ = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return np.array([[c, 0, s_], [0, 1, 0], [-s_, 0, c]])


def _rot_x(deg):
    c, s_ = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return np.array([[1, 0, 0], [0, c, -s_], [0, s_, c]])


def _rot_z(deg):
    c, s_ = math.cos(math.radians(deg)), math.sin(math.radians(deg))
    return np.array([[c, -s_, 0], [s_, c, 0], [0, 0, 1]])


def _head(S, pts):
    h = np.c_[pts, np.ones(len(pts))]
    return (h @ S[HEAD].T)[:, :3]


_parts = []

if os.environ.get('REVIEW_FLAME'):
    fj, ftex = os.environ['REVIEW_FLAME'].split('|')
    FL = json.load(open(fj)); FP = np.array(FL['pivot']); FH = FL['height']
    fmat = bpy.data.materials.new('Flame'); fmat.use_nodes = True
    if hasattr(fmat, 'surface_render_method'): fmat.surface_render_method = 'BLENDED'
    nt = fmat.node_tree; nt.nodes.clear()
    tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = bpy.data.images.load(ftex)
    em = nt.nodes.new('ShaderNodeEmission'); tr = nt.nodes.new('ShaderNodeBsdfTransparent'); mix = nt.nodes.new('ShaderNodeMixShader')
    rgb = nt.nodes.new('ShaderNodeRGB'); out = nt.nodes.new('ShaderNodeOutputMaterial')
    nt.links.new(rgb.outputs[0], em.inputs['Color']); em.inputs['Strength'].default_value = 2.5
    nt.links.new(tx.outputs['Alpha'], mix.inputs[0]); nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs[0])
    FLAME_RGB = rgb
    cards = []
    for k, (w, h) in enumerate([(0.42, 1.0)] * 3 + [(0.24, 0.62)] * 3):
        me_ = bpy.data.meshes.new(f'card{k}')
        me_.from_pydata([(0, 0, 0)] * 4, [], [(0, 1, 2, 3), (3, 2, 1, 0)]); me_.update()
        uvl_ = me_.uv_layers.new()
        for poly in me_.polygons:
            for li in poly.loop_indices:
                vi = me_.loops[li].vertex_index; uvl_.data[li].uv = [(0, 0), (1, 0), (1, 1), (0, 1)][vi]
        me_.materials.append(fmat)
        ob_ = bpy.data.objects.new(f'card{k}', me_); sc.collection.objects.link(ob_)
        cards.append((me_, w, h, (k % 3) * 60))

    class _Flame:
        t, age, left = 0.0, -1.0, 0.0

        def update(self, dt, flare_now):
            self.t += dt
            if flare_now: self.age, self.left = 0.0, LG_HOLD
            amt = 0.0
            if self.age >= 0:
                self.age += dt
                up = min(1, self.age / 0.2); down = 1 if self.age <= self.left else max(0, 1 - (self.age - self.left) / 0.5)
                x = min(up, down); amt = x * x * (3 - 2 * x)
            n1 = math.sin(self.t * 11.3) * 0.5 + math.sin(self.t * 17.9 + 1.3) * 0.3 + math.sin(self.t * 5.1 + 0.4) * 0.2
            n2 = math.sin(self.t * 7.7 + 2.1) * 0.6 + math.sin(self.t * 13.1) * 0.4
            big = 1 + 0.8 * amt
            return big * (1 - 0.06 * n1), big * (1 + 0.12 * n1), 6 * n2, 5 * math.sin(self.t * 3.3 + 0.7), amt

    _fm = _Flame(); _fstate = {'last': None, 'fired': False}

    def _flame(S):
        dt = 0.1 if _fstate['last'] is not None else 0.0
        fire = LG_AT is not None and T_NOW >= LG_AT and not _fstate['fired']
        if fire: _fstate['fired'] = True
        _fstate['last'] = T_NOW
        sx, sy, ax, az, amt = _fm.update(dt, fire)
        gold, flare = np.array([1.0, 0.78, 0.30]), np.array([1.0, 0.90, 0.45])
        c = gold + (flare - gold) * amt
        FLAME_RGB.outputs[0].default_value = (*c, 1)
        R = _rot_x(ax) @ _rot_z(az)
        for me_, w, h, yaw in cards:
            loc = np.array([[-0.5, 0, 0], [0.5, 0, 0], [0.5, 1, 0], [-0.5, 1, 0]]) * np.array([FH * w, FH * h, 1])
            loc = loc @ _rot_y(yaw).T
            loc = loc * np.array([sx, sy, sx])
            pts = (loc @ R.T) + FP
            Bp = Bl(_head(S, pts))
            for i, v in enumerate(me_.vertices): v.co = Bp[i]
            me_.update()
    _parts.append(_flame)

if os.environ.get('REVIEW_BIRD'):
    bh, bj, btex = os.environ['REVIEW_BIRD'].split('|')
    _bn, BV, BI = read_hgm(bh); BJ = json.load(open(bj))
    bird_me = make('Bird', BV, BI, btex)
    BPU = U(BV['p']); BHID = np.array(BJ['hidden']); BOUT = np.array(BJ['out'])

    class _Cuckoo:
        t = -1.0

        def pop(self):
            if self.t < 0: self.t = 0.0
            elif 0.3 <= self.t <= 1.5: self.t = 0.3

        def update(self, dt):
            if self.t < 0: return 0.0, 0.0, False
            self.t += dt
            if self.t >= 1.8: self.t = -1.0; return 0.0, 0.0, False
            e = lambda x: 1 - (1 - min(max(x, 0), 1)) ** 2
            o = e(self.t / 0.3) if self.t < 0.3 else 1.0 if self.t < 1.5 else 1 - e((self.t - 1.5) / 0.3)
            c = self.t - 0.3
            bob = 25 * max(0.0, math.sin(c / 1.2 * 3 * math.pi)) if 0 < c < 1.2 else 0.0
            return o, bob, True

    _cm = _Cuckoo(); _cstate = {'last': None, 'fired': False}
    FORCE_OUT = float(os.environ.get('REVIEW_BIRD_OUT', '-1'))

    def _bird(S):
        dt = 0.1 if _cstate['last'] is not None else 0.0
        if LG_AT is not None and T_NOW >= LG_AT and not _cstate['fired']: _cstate['fired'] = True; _cm.pop()
        _cstate['last'] = T_NOW
        o, bob, vis = _cm.update(dt)
        if FORCE_OUT >= 0: o, bob, vis = FORCE_OUT, 0.0, True
        pts = BPU @ _rot_x(bob).T + BHID + BOUT * o
        Bp = Bl(_head(S, pts)) if vis else np.full((len(BPU), 3), -50.0)
        for i, v in enumerate(bird_me.vertices): v.co = Bp[i]
        bird_me.update()
    _parts.append(_bird)


def EXTRA(S, minute, hour):
    for p in _parts: p(S)
