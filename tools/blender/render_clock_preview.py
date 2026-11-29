# Preview of the in-game Last Grain clock dial (0.4.0) with the same scene as the concepts and the same textures and
# timing as Game/ClockVisual.cs.   blender -b HourglassMage_rigged_v6.blend -P render_clock_preview.py -- <assets> <out>
# Writes <out>/final_clock_preview_raw.png (1600x1000, fully open) and <out>/gif/NNN.png (640x400, 4 s at 15 fps).
import bpy, sys, os, math
argv = sys.argv[sys.argv.index('--') + 1:]
ASSETS, OUT = argv[0], argv[1]
os.environ['CONCEPTS_BASE_ONLY'] = '1'
sys.argv = [sys.argv[0], '--', OUT]
exec(open(os.path.join(os.path.dirname(__file__), 'render_bubble_concepts.py'), encoding='utf-8').read())

R6 = 6.0; DUR = 4.0; UNFOLD = 0.4; OUTRO = 1.0; MIN_SPEED = 150; HOUR_SPEED = 40
coll = bpy.data.collections.new('Clock'); sc.collection.children.link(coll)
def tex_mat(name, png, queue_bias=0):
    m = bpy.data.materials.new(name); nt, out = nodes(m)
    im = nt.nodes.new('ShaderNodeTexImage'); im.image = bpy.data.images.load(os.path.join(ASSETS, png)); im.extension = 'CLIP'
    em = nt.nodes.new('ShaderNodeEmission'); em.inputs[1].default_value = 1.0
    tint = nt.nodes.new('ShaderNodeMixRGB'); tint.blend_type = 'MULTIPLY'; tint.inputs[0].default_value = 1; tint.inputs[2].default_value = (1, 1, 1, 1)
    av = nt.nodes.new('ShaderNodeValue'); av.name = 'Alpha'; av.outputs[0].default_value = 1
    mul = nt.nodes.new('ShaderNodeMath'); mul.operation = 'MULTIPLY'
    tr = nt.nodes.new('ShaderNodeBsdfTransparent'); mix = nt.nodes.new('ShaderNodeMixShader')
    nt.links.new(im.outputs['Color'], tint.inputs[1]); nt.links.new(tint.outputs[0], em.inputs[0])
    nt.links.new(im.outputs['Alpha'], mul.inputs[0]); nt.links.new(av.outputs[0], mul.inputs[1])
    nt.links.new(mul.outputs[0], mix.inputs[0]); nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2])
    nt.links.new(mix.outputs[0], out.inputs[0]); blended(m)
    m['tint'] = tint.name; return m
def set_alpha(m, a, tint=None):
    m.node_tree.nodes['Alpha'].outputs[0].default_value = max(0, a)
    if tint: m.node_tree.nodes[m['tint']].inputs[2].default_value = tint
def quad(name, png):
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    vs = [bm.verts.new(p) for p in ((-0.5, -0.5, 0), (0.5, -0.5, 0), (0.5, 0.5, 0), (-0.5, 0.5, 0))]
    f = bm.faces.new(vs); uv = bm.loops.layers.uv.new()
    for l, c in zip(f.loops, ((0, 0), (1, 0), (1, 1), (0, 1))): l[uv].uv = c
    bm.to_mesh(me); bm.free()
    m = tex_mat(name, png); o = obj(name, me, m, coll); return o, m
# Blender is Z-up and the camera looks from -Y: Unity +Z (screen up) is Blender +Y here.
face, fm = quad('Face', 'ClockFace.png'); rim, rm = quad('Rim', 'ClockRim.png'); gear, gm = quad('Gear', 'ClockGear.png')
nums = [quad(f'N{i}', f'Numeral{(12 if i == 0 else i):02d}.png') for i in range(12)]
def hand(name, png):
    piv = bpy.data.objects.new(name + 'Pivot', None); coll.objects.link(piv)
    q, m = quad(name, png); q.parent = piv; return piv, q, m
minute = hand('Minute', 'HandMinute.png'); hour = hand('Hour', 'HandHour.png')
smears = [(hand(f'MS{k}', 'HandMinute.png'), k * 7, True, k) for k in range(1, 5)] + [(hand(f'HS{k}', 'HandHour.png'), k * 5, False, k) for k in range(1, 5)]
def ease_back(t):
    t = min(1, max(0, t)); c1 = 1.70158; c3 = c1 + 1; return 1 + c3 * (t - 1) ** 3 + c1 * (t - 1) ** 2
def size_hand(piv_q, length, aspect, pfb, z):
    piv, q, _ = piv_q; q.scale = (length * aspect, length, 1); q.location = (0, (0.5 - pfb) * length, z)
def pose(e, now, face_alpha=0.7):
    rem = DUR - e; u = min(1, e / UNFOLD); outro = min(1, max(0, 1 - rem / OUTRO))
    fade = (1 - outro) * min(1, e / 0.08); r = R6 * max(0.01, ease_back(u)) * (1 - 0.15 * outro)
    face.scale = (r * 2, r * 2, 1); face.location.z = 0.05; set_alpha(fm, face_alpha * fade)
    tick = math.exp(-(e - UNFOLD) * 7) if e > UNFOLD else 0; pulse = 0.55 + 0.2 * math.sin(now * 4) + 0.6 * tick
    rim.scale = (r * 2.1 * (1 + 0.04 * tick),) * 2 + (1,); rim.location.z = 0.07; set_alpha(rm, min(1, pulse) * fade)
    nh = r * 0.13
    for i, (o, m) in enumerate(nums):
        a = math.radians(i * 30); o.location = (math.sin(a) * r * 0.7, math.cos(a) * r * 0.7, 0.08)
        o.scale = (nh * 220 / 160, nh, 1); set_alpha(m, min(1, max(0, u * 13 - i)) * fade)
    t = e + 1.5 * outro * outro * OUTRO; mi = -MIN_SPEED * t; ho = 180 - HOUR_SPEED * t
    hand_a = min(1, u * 2) * fade
    for piv_q, length, asp, pfb, z, ang in ((minute, r * 0.86, 96 / 640, 48 / 640, 0.10, mi), (hour, r * 0.58, 128 / 512, 64 / 512, 0.11, ho)):
        size_hand(piv_q, length, asp, pfb, z); piv_q[0].rotation_euler = (0, 0, math.radians(-ang)); set_alpha(piv_q[2], hand_a)
    for piv_q, lag, is_min, k in smears:
        if is_min: size_hand(piv_q, r * 0.86, 96 / 640, 48 / 640, 0.09)
        else: size_hand(piv_q, r * 0.58, 128 / 512, 64 / 512, 0.09)
        piv_q[0].rotation_euler = (0, 0, math.radians(-((mi if is_min else ho) + lag * (1 + 2 * outro))))
        set_alpha(piv_q[2], (0.32 - 0.07 * k) * hand_a, (0.75, 0.5, 1, 1))
    gear.scale = (r * 0.17, r * 0.17, 1); gear.location.z = 0.13; gear.rotation_euler = (0, 0, math.radians(now * 90)); set_alpha(gm, hand_a)
# Unity's left-handed yaw (clockwise from above) is a negative Blender Z rotation: hence the minus signs above.
pose(2.0, 2.0)
sc.render.filepath = os.path.join(OUT, 'final_clock_preview_raw.png'); bpy.ops.render.render(write_still=True); print('PREVIEW done')
sc.render.resolution_x, sc.render.resolution_y = 640, 400
try: sc.eevee.taa_render_samples = 16
except Exception: pass
os.makedirs(os.path.join(OUT, 'gif'), exist_ok=True)
for f in range(60):
    e = f / 15 + 0.001; pose(e, e)
    sc.render.filepath = os.path.join(OUT, 'gif', f'{f:03d}.png'); bpy.ops.render.render(write_still=True)
print('GIF frames done')
