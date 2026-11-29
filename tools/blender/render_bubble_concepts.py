# Concept renders for alternative Last Grain slow-area designs (no game assets; all geometry and shading procedural).
#   blender -b HourglassMage_rigged_v6.blend -P render_bubble_concepts.py -- <out_dir>
# Steep top-down camera like the game, painted-looking swamp ground, the Hourglass Mage (rig v6, Idle pose) in the
# middle, four placeholder enemies inside the 6 m area and one outside for scale. Writes <n>_<name>_raw.png per design;
# tools/finish_concepts.py adds bloom, labels and the contact sheet.
import bpy, bmesh, sys, os, math, random
from mathutils import Vector, Matrix
OUT = sys.argv[sys.argv.index('--') + 1]; os.makedirs(OUT, exist_ok=True)
R = 6.0
VIOLET = (0.55, 0.2, 1.0, 1); GOLD = (1.0, 0.66, 0.12, 1)
EMIT = 0.38   # emission scale: keeps the colours saturated under the Standard view; the glow comes from the bloom pass; WHITE = (1, 1, 1, 1)
random.seed(4)
sc = bpy.context.scene
for o in list(bpy.data.objects):
    if o.type == 'MESH' and o.name != 'HourglassMage': bpy.data.objects.remove(o)
rig = bpy.data.objects['HourglassRig']
if 'Idle' in bpy.data.actions:
    rig.animation_data.action = bpy.data.actions['Idle']
    if hasattr(rig.animation_data, 'action_slot') and bpy.data.actions['Idle'].slots: rig.animation_data.action_slot = bpy.data.actions['Idle'].slots[0]
sc.frame_set(0)

eng = [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items]
sc.render.engine = 'BLENDER_EEVEE' if 'BLENDER_EEVEE' in eng else 'BLENDER_EEVEE_NEXT'
sc.render.resolution_x, sc.render.resolution_y = 1600, 1000
sc.view_settings.view_transform = 'Standard'; sc.view_settings.look = 'None'
try: sc.eevee.taa_render_samples = 48
except Exception: pass

# ---------- materials ----------
def nodes(mat):
    mat.use_nodes = True; nt = mat.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    return nt, nt.nodes.new('ShaderNodeOutputMaterial')
def blended(mat):
    for attr, val in (('surface_render_method', 'BLENDED'), ('blend_method', 'BLEND')):
        try: setattr(mat, attr, val)
        except Exception: pass
    try: mat.use_backface_culling = False
    except Exception: pass
def emissive(name, color, strength=4.0, alpha=1.0, fresnel=None):
    """Glowing material; alpha < 1 blends; fresnel=(blend) brightens and solidifies the rim (for domes)."""
    m = bpy.data.materials.new(name); nt, out = nodes(m)
    em = nt.nodes.new('ShaderNodeEmission'); em.inputs[0].default_value = color; em.inputs[1].default_value = strength * EMIT
    if alpha >= 1 and fresnel is None:
        nt.links.new(em.outputs[0], out.inputs[0]); return m
    tr = nt.nodes.new('ShaderNodeBsdfTransparent'); mix = nt.nodes.new('ShaderNodeMixShader')
    if fresnel is not None:
        lw = nt.nodes.new('ShaderNodeLayerWeight'); lw.inputs[0].default_value = fresnel
        mul = nt.nodes.new('ShaderNodeMath'); mul.operation = 'MULTIPLY_ADD'; mul.inputs[1].default_value = 1 - alpha; mul.inputs[2].default_value = alpha
        nt.links.new(lw.outputs['Facing'], mul.inputs[0]); nt.links.new(mul.outputs[0], mix.inputs[0])
    else: mix.inputs[0].default_value = alpha
    nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2]); nt.links.new(mix.outputs[0], out.inputs[0])
    blended(m); return m
def radial(name, inner, outer, strength, alpha_in, alpha_out, scale=R):
    """Flat disc glow: colour and alpha from the centre (inner) to the edge (outer)."""
    m = bpy.data.materials.new(name); nt, out = nodes(m)
    tc = nt.nodes.new('ShaderNodeTexCoord'); mp = nt.nodes.new('ShaderNodeMapping'); mp.inputs['Scale'].default_value = (1 / scale, 1 / scale, 1 / scale)
    gr = nt.nodes.new('ShaderNodeTexGradient'); gr.gradient_type = 'SPHERICAL'
    inv = nt.nodes.new('ShaderNodeMath'); inv.operation = 'SUBTRACT'; inv.inputs[0].default_value = 1
    cr = nt.nodes.new('ShaderNodeValToRGB'); cr.color_ramp.elements[0].color = inner; cr.color_ramp.elements[1].color = outer
    ar = nt.nodes.new('ShaderNodeMapRange'); ar.inputs[3].default_value = alpha_in; ar.inputs[4].default_value = alpha_out
    em = nt.nodes.new('ShaderNodeEmission'); em.inputs[1].default_value = strength * EMIT
    tr = nt.nodes.new('ShaderNodeBsdfTransparent'); mix = nt.nodes.new('ShaderNodeMixShader')
    nt.links.new(tc.outputs['Object'], mp.inputs[0]); nt.links.new(mp.outputs[0], gr.inputs[0])
    nt.links.new(gr.outputs['Fac'], inv.inputs[1]); nt.links.new(inv.outputs[0], cr.inputs[0]); nt.links.new(inv.outputs[0], ar.inputs[0])
    nt.links.new(cr.outputs[0], em.inputs[0]); nt.links.new(ar.outputs[0], mix.inputs[0])
    nt.links.new(tr.outputs[0], mix.inputs[1]); nt.links.new(em.outputs[0], mix.inputs[2]); nt.links.new(mix.outputs[0], out.inputs[0])
    blended(m); return m
def solid(name, color, rough=0.6, metal=0.0, emit=None, emit_strength=0.0):
    m = bpy.data.materials.new(name); nt, out = nodes(m)
    b = nt.nodes.new('ShaderNodeBsdfPrincipled'); b.inputs['Base Color'].default_value = color
    b.inputs['Roughness'].default_value = rough; b.inputs['Metallic'].default_value = metal
    if emit is not None:
        b.inputs['Emission Color'].default_value = emit; b.inputs['Emission Strength'].default_value = emit_strength
    nt.links.new(b.outputs[0], out.inputs[0]); return m

def ground_material():
    m = bpy.data.materials.new('Swamp'); nt, out = nodes(m)
    tc = nt.nodes.new('ShaderNodeTexCoord')
    n1 = nt.nodes.new('ShaderNodeTexNoise'); n1.inputs['Scale'].default_value = 0.12; n1.inputs['Detail'].default_value = 6
    n2 = nt.nodes.new('ShaderNodeTexNoise'); n2.inputs['Scale'].default_value = 1.6; n2.inputs['Detail'].default_value = 3
    vo = nt.nodes.new('ShaderNodeTexVoronoi'); vo.inputs['Scale'].default_value = 0.9
    cr = nt.nodes.new('ShaderNodeValToRGB'); e = cr.color_ramp.elements
    e[0].position = 0.38; e[0].color = (0.035, 0.07, 0.04, 1); e[1].position = 0.62; e[1].color = (0.13, 0.22, 0.07, 1)
    e.new(0.5).color = (0.07, 0.14, 0.06, 1); e.new(0.30).color = (0.08, 0.07, 0.04, 1)   # mud patches
    mix = nt.nodes.new('ShaderNodeMath'); mix.operation = 'MULTIPLY_ADD'; mix.inputs[1].default_value = 0.25
    mix2 = nt.nodes.new('ShaderNodeMath'); mix2.operation = 'MULTIPLY_ADD'; mix2.inputs[1].default_value = 0.12
    b = nt.nodes.new('ShaderNodeBsdfPrincipled'); b.inputs['Roughness'].default_value = 0.9
    nt.links.new(tc.outputs['Object'], n1.inputs[0]); nt.links.new(tc.outputs['Object'], n2.inputs[0]); nt.links.new(tc.outputs['Object'], vo.inputs[0])
    nt.links.new(n2.outputs['Fac'], mix.inputs[0]); nt.links.new(n1.outputs['Fac'], mix.inputs[2])
    nt.links.new(vo.outputs['Distance'], mix2.inputs[0]); nt.links.new(mix.outputs[0], mix2.inputs[2])
    nt.links.new(mix2.outputs[0], cr.inputs[0]); nt.links.new(cr.outputs[0], b.inputs['Base Color']); nt.links.new(b.outputs[0], out.inputs[0])
    return m

# ---------- mesh helpers ----------
def obj(name, me, mat=None, coll=None):
    o = bpy.data.objects.new(name, me); (coll or sc.collection).objects.link(o)
    if mat: o.data.materials.append(mat)
    return o
def bm_obj(name, bm, mat, coll):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); return obj(name, me, mat, coll)
def disc(name, r, mat, coll, z=0.02, segs=128):
    bm = bmesh.new(); bmesh.ops.create_circle(bm, cap_ends=True, radius=r, segments=segs)
    for v in bm.verts: v.co.z = z
    return bm_obj(name, bm, mat, coll)
def ring(name, r, w, mat, coll, z=0.03, segs=160):
    bm = bmesh.new(); outer = []; inner = []
    for i in range(segs):
        a = 2 * math.pi * i / segs
        outer.append(bm.verts.new((math.cos(a) * (r + w / 2), math.sin(a) * (r + w / 2), z)))
        inner.append(bm.verts.new((math.cos(a) * (r - w / 2), math.sin(a) * (r - w / 2), z)))
    for i in range(segs):
        j = (i + 1) % segs; bm.faces.new((inner[i], outer[i], outer[j], inner[j]))
    return bm_obj(name, bm, mat, coll)
def dome(name, r, h, mat, coll, sub=4):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < -0.02], context='VERTS')
    for v in bm.verts: v.co = Vector((v.co.x * r, v.co.y * r, v.co.z * h))
    return bm_obj(name, bm, mat, coll)
def box(name, size, loc, rot_z, mat, coll):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts: v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2]))
    o = bm_obj(name, bm, mat, coll); o.location = loc; o.rotation_euler = (0, 0, rot_z); return o
def grains(name, pts, size, mat, coll):
    bm = bmesh.new()
    for p, s in pts:
        g = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=size * s)
        bmesh.ops.translate(bm, verts=g['verts'], vec=Vector(p))
    return bm_obj(name, bm, mat, coll)
def text(name, body, size, loc, rot_z, mat, coll):
    cu = bpy.data.curves.new(name, 'FONT'); cu.body = body; cu.size = size; cu.align_x = 'CENTER'; cu.align_y = 'CENTER'; cu.extrude = 0.02
    o = bpy.data.objects.new(name, cu); coll.objects.link(o); o.data.materials.append(mat)
    o.location = loc; o.rotation_euler = (0, 0, rot_z); return o
def gear(name, r, teeth, mat, coll, thick=0.18, z=0.12):
    bm = bmesh.new(); pts = []
    for i in range(teeth * 4):
        a = 2 * math.pi * i / (teeth * 4); rr = r * (1.0 if (i % 4) in (1, 2) else 0.82)
        pts.append(bm.verts.new((math.cos(a) * rr, math.sin(a) * rr, 0)))
    f = bm.faces.new(pts)
    ex = bmesh.ops.extrude_face_region(bm, geom=[f]); bmesh.ops.translate(bm, verts=[v for v in ex['geom'] if isinstance(v, bmesh.types.BMVert)], vec=(0, 0, thick))
    hole = bmesh.ops.create_circle(bm, cap_ends=True, radius=r * 0.25, segments=16)
    bmesh.ops.translate(bm, verts=hole['verts'], vec=(0, 0, thick + 0.005))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    o = bm_obj(name, bm, mat, coll); o.location.z = z; return o
def cone(name, r_bottom, r_top, z0, z1, mat, coll, segs=96):
    bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=False, segments=segs, radius1=r_bottom, radius2=r_top, depth=z1 - z0)
    bmesh.ops.translate(bm, verts=bm.verts, vec=(0, 0, (z0 + z1) / 2))
    return bm_obj(name, bm, mat, coll)

# ---------- base scene ----------
base = bpy.data.collections.new('Base'); sc.collection.children.link(base)
gp = disc('Ground', 40, ground_material(), base, z=0, segs=64)
# a dim swamp: darker beyond the action, like the game's vignette
obj('Vignette', bpy.data.meshes.new('v'), None, base)
w = sc.world or bpy.data.worlds.new('W'); sc.world = w; w.use_nodes = True
w.node_tree.nodes['Background'].inputs[0].default_value = (0.10, 0.14, 0.18, 1); w.node_tree.nodes['Background'].inputs[1].default_value = 0.45
sun = bpy.data.objects.new('Sun', bpy.data.lights.new('Sun', 'SUN')); base.objects.link(sun)
sun.data.energy = 2.2; sun.data.color = (1.0, 0.93, 0.82); sun.rotation_euler = (math.radians(40), 0, math.radians(-35))
skin = solid('EnemySkin', (0.55, 0.12, 0.18, 1), 0.45)
eye = emissive('EnemyEye', (1, 0.85, 0.2, 1), 6)
ENEMIES = [(3.2, 1.4), (-2.8, 3.0), (-3.4, -2.2), (1.8, -4.0), (9.0, 3.4)]
enemy_objs = []
for i, (x, y) in enumerate(ENEMIES):
    bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=24, v_segments=12, radius=0.6)
    for v in bm.verts: v.co.z = v.co.z * 0.75 + 0.45
    for k in range(5):   # little back spikes
        a = math.pi * (0.3 + 0.1 * k); c = bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=0.12, radius2=0, depth=0.35)
        bmesh.ops.rotate(bm, verts=c['verts'], cent=(0, 0, 0), matrix=Matrix.Rotation(-0.5, 3, 'X'))
        bmesh.ops.translate(bm, verts=c['verts'], vec=(math.cos(a) * 0.25 - 0.25, 0.3, 0.95 - 0.05 * k))
    o = bm_obj(f'Enemy{i}', bm, skin, base); o.location = (x, y, 0)
    o.rotation_euler = (0, 0, math.atan2(-y, -x) - math.pi / 2)
    for sx in (-0.18, 0.18):
        e = grains(f'Eye{i}', [((sx, -0.5, 0.65), 1)], 0.09, eye, base); e.parent = o
    enemy_objs.append(o)
cam = bpy.data.objects.new('Cam', bpy.data.cameras.new('Cam')); base.objects.link(cam); sc.camera = cam
cam.data.lens = 32; target = Vector((0, -0.9, 0.6)); el = math.radians(58); d = 19.5
cam.location = target + Vector((0, -math.cos(el) * d, math.sin(el) * d))
cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()

# ---------- designs ----------
def d1(c):  # Clock Dial
    disc('DialGlow', R, radial('DialMat', (0.35, 0.12, 0.8, 1), (0.6, 0.25, 1, 1), 2.0, 0.06, 0.35), c, z=0.02)
    gold = emissive('Gold1', GOLD, 5)
    ring('Rim', R, 0.22, gold, c); ring('Rim2', R - 0.55, 0.06, gold, c, z=0.035)
    for i in range(60):
        a = math.pi / 2 - 2 * math.pi * i / 60; long = i % 5 == 0
        box(f'Tick{i}', (0.06 if not long else 0.12, 0.28 if not long else 0.5, 0.02), (math.cos(a) * (R - 0.35), math.sin(a) * (R - 0.35), 0.04), a - math.pi / 2, gold, c)
    for i, num in enumerate(['XII', 'I', 'II', 'III', 'IV', 'V', 'VI', 'VII', 'VIII', 'IX', 'X', 'XI']):
        a = math.pi / 2 - 2 * math.pi * i / 12
        text(f'N{i}', num, 0.62, (math.cos(a) * (R - 1.25), math.sin(a) * (R - 1.25), 0.05), a - math.pi / 2, gold, c)
    hand = emissive('Hand', (1.0, 0.86, 0.45, 1), 7)
    for L, wdt, ang in ((4.6, 0.22, math.radians(130)), (3.1, 0.32, math.radians(-30))):
        box('HandLong' if L > 4 else 'HandShort', (wdt, L, 0.03), (math.cos(ang + math.pi / 2) * L / 2, math.sin(ang + math.pi / 2) * L / 2, 0.07), ang, hand, c)
        # motion smear: the hands sweep backwards (counter-clockwise)
        for k in range(1, 6):
            sm = emissive(f'Smear{k}', VIOLET, 3, 0.35 - 0.06 * k)
            a2 = ang - math.radians(5 * k)
            box(f'Smear{L}{k}', (wdt * 0.9, L, 0.01), (math.cos(a2 + math.pi / 2) * L / 2, math.sin(a2 + math.pi / 2) * L / 2, 0.06), a2, sm, c)
    grains('Hub', [((0, 0, 0.1), 1)], 0.3, hand, c)
    dome('DialDome', R, 3.2, emissive('DomeEdge1', VIOLET, 3, 0.02, fresnel=0.12), c)

def d2(c):  # Sand Vortex
    sand = emissive('Sand', GOLD, 6); sand_dim = emissive('SandDim', (1.0, 0.7, 0.35, 1), 2.5)
    pts = []
    for arm in range(5):
        for k in range(160):
            t = k / 160; rr = R * (1 - 0.85 * t); a = arm * 2 * math.pi / 5 + t * 3.4
            z = 0.15 + 2.6 * (0.5 + 0.5 * math.sin(t * math.pi)) * random.random() ** 2
            pts.append(((math.cos(a) * rr + random.gauss(0, 0.18), math.sin(a) * rr + random.gauss(0, 0.18), z), 0.5 + random.random()))
    grains('Vortex', pts, 0.06, sand, c)
    for ex, ey in ENEMIES[:4]:   # grains frozen mid-air above each enemy
        grains('Frozen', [((ex + random.gauss(0, 0.5), ey + random.gauss(0, 0.5), 1.4 + random.random() * 1.2), 0.8 + random.random()) for _ in range(40)], 0.06, sand, c)
    dune = solid('Dune', (0.62, 0.46, 0.25, 1), 0.85, emit=(0.9, 0.6, 0.3, 1), emit_strength=0.15)
    for i, rr in enumerate([1.6, 2.6, 3.6, 4.6, 5.5]):
        bm = bmesh.new(); segs = 160; outer = []; inner = []
        for s in range(segs):
            a = 2 * math.pi * s / segs; wob = 0.18 * math.sin(a * 5 + i * 1.3) + rr
            outer.append(bm.verts.new((math.cos(a) * (wob + 0.22), math.sin(a) * (wob + 0.22), 0.02)))
            inner.append(bm.verts.new((math.cos(a) * (wob - 0.22), math.sin(a) * (wob - 0.22), 0.02)))
            bm.verts.new((math.cos(a) * wob, math.sin(a) * wob, 0.12))
        bm.verts.ensure_lookup_table()
        for s in range(segs):
            j = (s + 1) % segs; a0, b0, m0 = bm.verts[s * 3], bm.verts[s * 3 + 1], bm.verts[s * 3 + 2]
            a1, b1, m1 = bm.verts[j * 3], bm.verts[j * 3 + 1], bm.verts[j * 3 + 2]
            bm.faces.new((b0, m0, m1, b1)); bm.faces.new((m0, a0, a1, m1))
        bm_obj(f'Dune{i}', bm, dune, c)
    disc('VortexGlow', R, radial('VG', (0.9, 0.6, 0.3, 1), (0.6, 0.35, 1, 1), 1.2, 0.05, 0.35), c, z=0.01)
    ring('VortexRim', R, 0.12, sand_dim, c)

def d3(c):  # Glass Bubble
    glass = emissive('Glass', (0.78, 0.62, 1.0, 1), 2.2, 0.03, fresnel=0.18)
    dome('Bubble', R, R * 0.8, glass, c, sub=4)
    facets = dome('Facets', R * 1.002, R * 0.8 * 1.002, emissive('Facet', (0.85, 0.75, 1, 1), 2.5, 0.35), c, sub=3)
    wf = facets.modifiers.new('wf', 'WIREFRAME'); wf.thickness = 0.03; wf.use_replace = True
    ring('GlassRim', R, 0.3, emissive('RimBright', (1, 0.92, 1, 1), 9), c)
    motes = emissive('Mote', VIOLET, 8)
    pts = [((math.cos(a) * rr, math.sin(a) * rr, 0.3 + random.random() * 3.6), 0.5 + random.random()) for a, rr in
           ((random.random() * 6.283, R * math.sqrt(random.random()) * 0.9) for _ in range(120))]
    grains('Motes', pts, 0.07, motes, c)
    disc('Inner', R, radial('GI', (0.55, 0.35, 1, 1), (0.8, 0.6, 1, 1), 1.0, 0.04, 0.25), c, z=0.015)

def d4(c):  # Giant Hourglass of light
    waist = 1.3
    cone('LowerCone', R, 0.35, 0.0, waist, emissive('ConeLo', VIOLET, 2.6, 0.05, fresnel=0.25), c)
    cone('UpperCone', 0.35, R * 0.8, waist, 5.2, emissive('ConeHi', (0.78, 0.5, 1, 1), 2.2, 0.04, fresnel=0.25), c)
    gold = emissive('GoldRing', GOLD, 6)
    ring('BaseRing', R, 0.2, gold, c); r2 = ring('TopRing', R * 0.8, 0.16, gold, c); r2.location.z = 5.2
    ring('WaistRing', 0.45, 0.08, gold, c).location.z = waist
    sand = emissive('Trickle', GOLD, 8)
    grains('Stream', [((random.gauss(0, 0.05), random.gauss(0, 0.05), waist + random.random() * 3.6), 0.6 + random.random() * 0.6) for _ in range(160)], 0.05, sand, c)
    grains('Pile', [((math.cos(a) * rr, math.sin(a) * rr, 0.05 + 0.25 * (1 - rr / 1.2)), 0.8) for a, rr in
                    ((random.random() * 6.283, 1.2 * math.sqrt(random.random())) for _ in range(160))], 0.06, sand, c)
    disc('HGGlow', R, radial('HG', (0.75, 0.5, 1, 1), (0.5, 0.25, 0.9, 1), 1.3, 0.08, 0.45), c, z=0.01)

def d5(c):  # Clockwork Ring
    brass = solid('Brass', (0.85, 0.62, 0.25, 1), 0.35, 1.0, emit=(1, 0.7, 0.3, 1), emit_strength=0.35)
    leak = emissive('Leak', VIOLET, 7)
    ring('LeakRing', R, 0.9, leak, c, z=0.04)
    n = 14
    for i in range(n):
        a = 2 * math.pi * i / n; big = i % 2 == 0; r = 0.95 if big else 0.7
        g = gear(f'Gear{i}', r, 12 if big else 9, brass, c, z=0.08 if big else 0.14)
        g.location.x, g.location.y = math.cos(a) * R, math.sin(a) * R; g.rotation_euler.z = random.random()
    spark = emissive('Spark', (1, 0.9, 0.5, 1), 12)
    sp = []
    for i in range(n):
        a = 2 * math.pi * (i + 0.5) / n
        for _ in range(8): sp.append(((math.cos(a) * R + random.gauss(0, 0.2), math.sin(a) * R + random.gauss(0, 0.2), 0.3 + random.random() * 0.9), 0.4 + random.random() * 0.5))
    grains('Sparks', sp, 0.05, spark, c)
    disc('CWGlow', R - 0.5, radial('CW', (0.4, 0.2, 0.8, 1), (0.6, 0.35, 1, 1), 0.9, 0.04, 0.3, scale=R - 0.5), c, z=0.01)

def d6(c):  # Time Echo
    for i, (rr, a) in enumerate(((1.8, 0.75), (3.2, 0.55), (4.6, 0.38), (6.0, 0.25))):
        ring(f'Echo{i}', rr, 0.25 + 0.05 * i, emissive(f'EchoM{i}', (0.75, 0.5, 1, 1), 5, a), c, z=0.03 + 0.005 * i)
    disc('EchoGlow', R, radial('EG', (0.6, 0.4, 1, 1), (0.4, 0.2, 0.9, 1), 1.0, 0.06, 0.2), c, z=0.01)
    for k, (ex, ey) in enumerate(ENEMIES[:4]):
        src = enemy_objs[k]; back = Vector((ex, ey, 0)).normalized()
        for j in range(1, 5):
            ghost = src.copy(); ghost.data = src.data.copy(); c.objects.link(ghost)
            ghost.data.materials.clear(); ghost.data.materials.append(emissive(f'Ghost{k}{j}', VIOLET, 3, 0.45 - 0.09 * j))
            ghost.location = src.location + back * 0.55 * j

if os.environ.get('CONCEPTS_BASE_ONLY'):
    DESIGNS_RUN = False
else:
    DESIGNS_RUN = True
DESIGNS = [('1_clock_dial', d1), ('2_sand_vortex', d2), ('3_glass_bubble', d3), ('4_giant_hourglass', d4), ('5_clockwork_ring', d5), ('6_time_echo', d6)]
for name, fn in (DESIGNS if DESIGNS_RUN else []):
    c = bpy.data.collections.new(name); sc.collection.children.link(c)
    fn(c)
    sc.render.filepath = os.path.join(OUT, f'{name}_raw.png'); bpy.ops.render.render(write_still=True)
    print('CONCEPT', name, flush=True)
    for o in list(c.objects): bpy.data.objects.remove(o)
    bpy.data.collections.remove(c)
