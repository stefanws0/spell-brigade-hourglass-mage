# Pocket Watch skin, step 4: the two clock hands (+ centre cap) as their own little mesh, painted matte warm gold
# (#F0B030) with an orange-brown shadow edge.
#   blender -b pw_3_rigged.blend -P pw_4_hands.py -- <out.blend> <assets_dir>
# Writes <assets_dir>/PocketWatchHands.hgm (vertex groups HandHour, HandMinute; the cap belongs to the minute hand),
# PocketWatchHands.png and PocketWatchHands.json (pivot and face normal in Unity model space, the same space as the
# skin's mesh). The mod hangs the hands under the Head bone and turns them about the pivot (Game/ClockHands).
# Hands are modelled pointing at 12 o'clock; flat, a few millimetres thick, just in front of the cream face and
# behind the bezel's front edge.
import bpy, sys, os, json, math, numpy as np
argv = sys.argv[sys.argv.index('--') + 1:]
OUT, ASSETS = argv[0], argv[1]
# optional third argument: a json for another clock face {"object", "prefix", "center": [x, y, z] (Blender), "radius"}
DIAL = json.load(open(argv[2])) if len(argv) > 2 else None
PREFIX = DIAL['prefix'] if DIAL else 'PocketWatchHands'
pw = bpy.data.objects[DIAL['object'] if DIAL else 'PocketWatch']
P = np.array([v.co[:] for v in pw.data.vertices])   # rest pose == mesh coordinates (the armature is in rest)
# pivot: centre of the watch (same measurement as pw_3_rig.py, from the head's bezel extent)
img = next(n.image for n in pw.data.materials[0].node_tree.nodes if n.type == 'TEX_IMAGE')
Wd, Hd = img.size; px = np.array(img.pixels[:]).reshape(Hd, Wd, 4)
uv = np.zeros((len(P), 2)); uvl = pw.data.uv_layers.active.data
for l in pw.data.loops: uv[l.vertex_index] = uvl[l.index].uv
C = px[np.clip((uv[:, 1] * Hd).astype(int), 0, Hd - 1), np.clip((uv[:, 0] * Wd).astype(int), 0, Wd - 1), :3]
gold = (C[:, 0] > 0.45) & (C[:, 1] > 0.3) & (C[:, 2] < 0.25) & (C[:, 0] > C[:, 2] * 2.5)
Bz = P[gold & (P[:, 1] < -0.15) & (P[:, 2] > 0.95) & (P[:, 2] < 1.85) & (P[:, 0] > -0.36)]
wz0, wz1 = Bz[:, 2].min(), Bz[:, 2].max(); wr = 0.5 * (wz1 - wz0)
cx, cz = Bz[:, 0].max() - wr, 0.5 * (wz0 + wz1)
cream = (C.min(1) > 0.5)
near = P[cream & (np.abs(P[:, 0] - cx) < 0.25) & (np.abs(P[:, 2] - cz) < 0.25) & (P[:, 1] < -0.1)]
yface = float(np.median(near[:, 1]))                 # the face surface (dents behind, bezel in front)
# inner radius of the cream face: cream vertices on the face plane, farthest from the centre
fr = np.hypot(near[:, 0] - cx, near[:, 2] - cz); rface = float(np.percentile(fr, 98))
if DIAL:
    cx, yface, cz = DIAL['center']; rface = DIAL['radius']; wr = rface
print('PIVOT', round(cx, 4), round(yface, 4), round(cz, 4), 'face radius', round(rface, 3), 'bezel radius', round(wr, 3))
K = rface / 0.294 if DIAL else 1.0   # a smaller dial gets proportionally smaller hands
KW = max(K, 0.55)               # ...but not so thin they vanish at game size

MIN_LEN = 0.74 * rface          # the minute hand ends just inside the hour dots
HOUR_LEN = 0.50 * rface
T = 0.008 * max(K, 0.6)        # thickness
EDGE = 0.006 * max(K, 0.6)      # width of the shadow edge


def outline_minute(L):
    return [(u * KW, v * KW if v <= 0 else v) for u, v in [(-0.017, -0.055), (0.017, -0.055), (0.021, 0.0), (0.013, L * 0.86), (0.0, L), (-0.013, L * 0.86), (-0.021, 0.0)]]


def outline_hour(L):
    return [(u * KW, v * KW if v <= 0 else v) for u, v in [(-0.022, -0.045), (0.022, -0.045), (0.026, 0.0), (0.018, L * 0.55), (0.036, L * 0.68), (0.0, L), (-0.036, L * 0.68), (-0.018, L * 0.55), (-0.026, 0.0)]]


def inset(poly, e):
    """Each corner moved inwards along its bisector so every edge moves by e (convex-ish outlines)."""
    n = len(poly); out = []
    pts = [np.array(p, float) for p in poly]
    area = sum(pts[i][0] * pts[(i + 1) % n][1] - pts[(i + 1) % n][0] * pts[i][1] for i in range(n))
    sgn = 1 if area > 0 else -1
    for i in range(n):
        a, b, c = pts[i - 1], pts[i], pts[(i + 1) % n]
        def nrm(d): d = d / np.linalg.norm(d); return np.array([-d[1], d[0]]) * sgn   # inward normal
        n1, n2 = nrm(b - a), nrm(c - b)
        bis = n1 + n2; bis /= np.linalg.norm(bis)
        out.append(tuple(b + bis * e / max(0.35, float(np.dot(bis, n1)))))
    return out


verts, faces, uvs, group = [], [], [], []
U_EDGE, U_GOLD = 0.12, 0.88


def to3(u, v, depth):            # (across, along 12 o'clock) in the face plane, depth in front of the face
    return (cx + u, yface - depth, cz + v)


def add_plate(poly, d0, d1, grp):
    """A flat plate between depths d0 (back) and d1 (front): front = edge ring + gold inset, sides, back."""
    inn = inset(poly, EDGE)
    base = len(verts); n = len(poly)
    for p in poly: verts.append(to3(*p, d1)); uvs.append((U_EDGE, 0.5)); group.append(grp)
    for p in inn: verts.append(to3(*p, d1)); uvs.append((U_GOLD, 0.5)); group.append(grp)
    ci = len(verts); cxy = np.mean(np.array(inn), 0); verts.append(to3(*cxy, d1)); uvs.append((U_GOLD, 0.5)); group.append(grp)
    for i in range(n):
        j = (i + 1) % n
        faces.append((base + i, base + j, base + n + j, base + n + i))      # edge band
        faces.append((base + n + i, base + n + j, ci))                      # gold
    bb = len(verts)
    for p in poly: verts.append(to3(*p, d0)); uvs.append((U_EDGE, 0.5)); group.append(grp)
    for i in range(n):
        j = (i + 1) % n
        faces.append((bb + i, bb + j, base + j, base + i))                  # side wall
    cb = len(verts); verts.append(to3(*np.mean(np.array(poly), 0), d0)); uvs.append((U_EDGE, 0.5)); group.append(grp)
    for i in range(n):
        faces.append((bb + (i + 1) % n, bb + i, cb))                        # back


def circle(r, k=20): return [(r * math.cos(2 * math.pi * i / k), r * math.sin(2 * math.pi * i / k)) for i in range(k)]


G0 = 0.004 * max(K, 0.6)
add_plate(outline_hour(HOUR_LEN), G0, G0 + T, 'HandHour')
add_plate(outline_minute(MIN_LEN), G0 + T + 0.002, G0 + 2 * T + 0.002, 'HandMinute')
add_plate(circle(0.034 * KW), G0 + 2 * T + 0.004, G0 + 3 * T + 0.004, 'HandMinute')     # centre cap

me = bpy.data.meshes.new('ClockHands'); me.from_pydata(verts, [], faces); me.update()
# winding: every face's normal must point away from the face's plate centre (front faces towards -Y)
me.validate(); me.normals_split_custom_set_from_vertices if False else None
bpy.ops.object.select_all(action='DESELECT')
ob = bpy.data.objects.new('ClockHands', me); bpy.context.scene.collection.objects.link(ob)
bpy.context.view_layer.objects.active = ob; ob.select_set(True)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.normals_make_consistent(inside=False)
bpy.ops.object.mode_set(mode='OBJECT')
for p in me.polygons: p.use_smooth = False
front = [p.normal.y for p in me.polygons if abs(p.normal.y) > 0.9]
print('HANDS faces', len(me.polygons), 'front-facing (-Y) share of flat faces', round(sum(1 for f in front if f < 0) / len(front), 2))
uvl = me.uv_layers.new(name='UV')
for poly in me.polygons:
    for li in poly.loop_indices: uvl.data[li].uv = uvs[me.loops[li].vertex_index]
for gname in ('HandHour', 'HandMinute'):
    vg = ob.vertex_groups.new(name=gname)
    vg.add([i for i, g_ in enumerate(group) if g_ == gname], 1.0, 'REPLACE')
# texture: shadow edge on the left, matte warm gold on the right
W, H = 64, 8
tex = bpy.data.images.new(PREFIX, W, H, alpha=False)
gold_c = (0xF0 / 255, 0xB0 / 255, 0x30 / 255); edge_c = (0x9A / 255, 0x52 / 255, 0x1C / 255)
pix = []
for yy in range(H):
    for xx in range(W):
        t = min(1, max(0, (xx / (W - 1) - 0.40) / 0.12))
        c = [e + (g_ - e) * t for e, g_ in zip(edge_c, gold_c)]
        pix += [c[0], c[1], c[2], 1.0]                  # byte image: the values go to the PNG as they are
tex.pixels = pix
mat = bpy.data.materials.new('ClockHandsMat'); mat.use_nodes = True
tn = mat.node_tree.nodes.new('ShaderNodeTexImage'); tn.image = tex
mat.node_tree.links.new(tn.outputs['Color'], mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
me.materials.append(mat)
ob.parent = bpy.data.objects['HourglassRig']
ob.name = 'ClockHands'
tex.filepath_raw = os.path.join(ASSETS, PREFIX + '.png'); tex.file_format = 'PNG'; tex.save()
tex.pack()
json.dump({'pivot': [-cx, cz, -yface], 'normal': [0.0, 0.0, 1.0], 'up': [0.0, 1.0, 0.0],
           'faceRadius': rface, 'note': 'Unity model space (x, y, z) = Blender (-x, z, -y); hands point to 12 o\'clock at rest; '
                                         'a positive angle about normal turns them clockwise as seen from the front'},
          open(os.path.join(ASSETS, PREFIX + '.json'), 'w'), indent=1)
bpy.ops.wm.save_as_mainfile(filepath=OUT)
print('HANDS saved', OUT)
