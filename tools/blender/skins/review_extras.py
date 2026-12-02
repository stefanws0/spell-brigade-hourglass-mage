# Extra moving parts for skin_pocket_watch/pw_review.py (exec'd into its namespace when REVIEW_EXTRA points here):
#   REVIEW_FLAME=<CandleFlame.json>|<FlameSheet.png>  the Candle Clock's flame cards (Python copy of Core/FlameMotion);
#     0.8.18: the sheet's 4x2 frames stepped at FlameMotion.Fps like the game, the texture's own colours times the
#     tints (the halo particle and the light are not drawn here); an older FlameMask.png is drawn as before
#   REVIEW_BIRD=<CuckooBird.hgm>:<CuckooBird.json>:<CuckooBird.png>  the Cuckoo's bird (copy of Core/CuckooMotion)
# In GIF mode both react to the Last Grain moment like the game: the flame flares for the hold, the bird pops out.
import os, json, math
import numpy as np

T_NOW, LG_AT, LG_HOLD, LG_CALL = 0.0, None, 6.0, 1.2   # LG_CALL: the bird's call time (Core/CuckooMotion)
FLARE_SCALE = 1.2   # Core/FlameMotion.FlareScale
SHEET_COLS, SHEET_ROWS, SHEET_FPS, INNER_OFFSET = 4, 2, 12.0, 3   # Core/FlameMotion.Columns/Rows/Fps/InnerOffset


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
    SHEET = os.path.basename(ftex).startswith('FlameSheet')
    def _flame_mat(name, rgb_):
        # emission at strength 1 under the Standard view transform: the colour reads as gold / orange instead of
        # clipping to white like an HDR glow without bloom would
        m_ = bpy.data.materials.new(name); m_.use_nodes = True
        if hasattr(m_, 'surface_render_method'): m_.surface_render_method = 'BLENDED'
        nt = m_.node_tree; nt.nodes.clear()
        tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = bpy.data.images.load(ftex)
        em = nt.nodes.new('ShaderNodeEmission'); tr = nt.nodes.new('ShaderNodeBsdfTransparent'); mix = nt.nodes.new('ShaderNodeMixShader')
        rgb = nt.nodes.new('ShaderNodeRGB'); out = nt.nodes.new('ShaderNodeOutputMaterial'); rgb.outputs[0].default_value = (*rgb_, 1)
        if SHEET:      # the sheet carries the colour; the tint multiplies it (Particles/Unlit: _BaseMap * _BaseColor)
            mul = nt.nodes.new('ShaderNodeMix'); mul.data_type = 'RGBA'; mul.blend_type = 'MULTIPLY'; mul.inputs[0].default_value = 1.0
            nt.links.new(tx.outputs['Color'], mul.inputs[6]); nt.links.new(rgb.outputs[0], mul.inputs[7])
            nt.links.new(mul.outputs[2], em.inputs['Color'])
        else:
            nt.links.new(rgb.outputs[0], em.inputs['Color'])
        em.inputs['Strength'].default_value = 1.0
        nt.links.new(tx.outputs['Alpha'], mix.inputs[0]); nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2])
        nt.links.new(mix.outputs[0], out.inputs[0])
        return m_, rgb
    # the game's colours (Game/HourglassAnimator: FlameGold outer, FlameOrange inner; both towards FlareGold on a flare)
    GOLD, ORANGE, FLARE = np.array([1.0, 0.62, 0.14]), np.array([1.0, 0.34, 0.05]), np.array([1.0, 0.80, 0.22])
    if SHEET:   # 0.8.18 (HourglassAnimator: FlameOuterTint, FlameInnerTint, towards FlareGold on a flare)
        GOLD, ORANGE, FLARE = np.array([1.0, 1.0, 1.0]), np.array([1.0, 0.92, 0.72]), np.array([1.0, 0.70, 0.17])
    fmat_out, RGB_OUT = _flame_mat('FlameOuter', GOLD)
    fmat_in, RGB_IN = _flame_mat('FlameInner', ORANGE)
    cards = []
    for k, (w, h) in enumerate([(0.6, 1.0)] * 3 + [(0.34, 0.62)] * 3):
        me_ = bpy.data.meshes.new(f'card{k}')
        me_.from_pydata([(0, 0, 0)] * 4, [], [(0, 1, 2, 3), (3, 2, 1, 0)]); me_.update()
        uvl_ = me_.uv_layers.new()
        for poly in me_.polygons:
            for li in poly.loop_indices:
                vi = me_.loops[li].vertex_index; uvl_.data[li].uv = [(0, 0), (1, 0), (1, 1), (0, 1)][vi]
        me_.materials.append(fmat_out if k < 3 else fmat_in)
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
            big = 1 + (FLARE_SCALE - 1) * amt
            return big * (1 - 0.06 * n1), big * (1 + 0.12 * n1), 6 * n2, 5 * math.sin(self.t * 3.3 + 0.7), amt

    _fm = _Flame(); _fstate = {'last': None, 'fired': False}

    def _flame(S):
        dt = (T_NOW - _fstate['last']) if _fstate['last'] is not None else 0.0
        fire = LG_AT is not None and T_NOW >= LG_AT and not _fstate['fired']
        if fire: _fstate['fired'] = True
        _fstate['last'] = T_NOW
        sx, sy, ax, az, amt = _fm.update(dt, fire)
        if os.environ.get('REVIEW_FLAME_FLARE'):      # a still of the full Last Grain flare
            amt = 1.0; sx, sy = sx * FLARE_SCALE, sy * FLARE_SCALE
        RGB_OUT.outputs[0].default_value = (*(GOLD + (FLARE - GOLD) * amt), 1)
        RGB_IN.outputs[0].default_value = (*(ORANGE + ((FLARE if SHEET else GOLD) - ORANGE) * amt), 1)
        fr = int(_fm.t * SHEET_FPS)
        R = _rot_x(ax) @ _rot_z(az)
        for k_, (me_, w, h, yaw) in enumerate(cards):
            if SHEET:
                i_ = (fr + (INNER_OFFSET if k_ >= 3 else 0)) % (SHEET_COLS * SHEET_ROWS); c_, r_ = i_ % SHEET_COLS, i_ // SHEET_COLS
                u0_, v0_ = c_ / SHEET_COLS, 1 - (r_ + 1) / SHEET_ROWS
                uvs_ = [(u0_, v0_), (u0_ + 1 / SHEET_COLS, v0_), (u0_ + 1 / SHEET_COLS, v0_ + 1 / SHEET_ROWS), (u0_, v0_ + 1 / SHEET_ROWS)]
                for poly in me_.polygons:
                    for li in poly.loop_indices: me_.uv_layers[0].data[li].uv = uvs_[me_.loops[li].vertex_index]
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

        call = 1.2

        def pop(self, call=1.2):
            if self.t < 0: self.t = 0.0; self.call = max(call, 0.2)
            elif 0.3 <= self.t <= 0.3 + self.call: self.t = 0.3

        def update(self, dt):
            if self.t < 0: return 0.0, 0.0, False
            self.t += dt
            k = self.call
            if self.t >= 0.6 + k: self.t = -1.0; return 0.0, 0.0, False
            e = lambda x: 1 - (1 - min(max(x, 0), 1)) ** 2
            o = e(self.t / 0.3) if self.t < 0.3 else 1.0 if self.t < 0.3 + k else 1 - e((self.t - 0.3 - k) / 0.3)
            c = self.t - 0.3; calls = max(1.0, round(k / 0.4))
            bob = 25 * max(0.0, math.sin(c / k * calls * math.pi)) if 0 < c < k else 0.0
            return o, bob, True

    _cm = _Cuckoo(); _cstate = {'last': None, 'fired': False}
    FORCE_OUT = float(os.environ.get('REVIEW_BIRD_OUT', '-1'))

    def _bird(S):
        dt = (T_NOW - _cstate['last']) if _cstate['last'] is not None else 0.0
        if LG_AT is not None and T_NOW >= LG_AT and not _cstate['fired']: _cstate['fired'] = True; _cm.pop(LG_CALL)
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
