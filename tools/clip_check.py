# How close each glove comes to the rest of the skin, every frame of every clip, skinned the way the game does it
# (tools/stretch_check.py's maths): the head (Head bone) and the body and legs (torso, leg and flap bones).
#   python tools/clip_check.py assets/HourglassMage_<Key>.hgm assets/HourglassMage_<Key>.hga [clip,clip] [--frames]
#          [--arms] [--chain <texture.png>]
# --arms (0.8.18): the forearms (LowerArm-weighted vertices past ELBOW from the elbow) count too, not only the gloves.
# --chain <png> (0.8.18, Pocket Watch): the gold chain from the shoulder across the chest (gold texels, see chain_mask)
#   is its own group, taken out of head and body.
# --cross (0.8.18): also counts, per frame, the edges of each group that pass right through a forearm's or glove's
#   triangles (segment-triangle intersection). Thin parts like the chain are crossed without any vertex sinking under
#   them, which the signed distance misses. Arms resting against the coat cross a few dozen coat edges in every clip
#   (Idle too); the chain should never be crossed.
# The distance is signed by the surface's triangles: positive = outside (a gap), negative = the glove has sunk under
# that surface by so much (only counted within 3 cm of a triangle's plane, where the sign means something). Per clip it prints the smallest value for each pair and the frame it is at.
import sys
import numpy as np
from stretch_check import read_hgm, read_hga, quat_mat

WRIST = 0.07
ELBOW = 0.06
GROUPS = {'head': ('Head',),
          'body': ('Pelvis', 'Spine', 'Chest', 'Neck', 'Thigh.L', 'Shin.L', 'Foot.L', 'Thigh.R', 'Shin.R', 'Foot.R',
                   'FlapFront', 'FlapBack')}


def skin_mats(bones, pose, remap):
    world = []
    for i, (_, par, _) in enumerate(bones):
        L = np.eye(4); L[:3, :3] = quat_mat(pose[i, 3:].astype(float)); L[:3, 3] = pose[i, :3]
        world.append(world[par] @ L if par >= 0 else L)
    return np.stack([w @ b[2] for w, b in zip(world, bones)])[remap], world


def skin(V, S):
    M = np.einsum('vk,vkij->vij', V['w'], S[V['b']])
    q, n = V['p'], V['n']
    p = np.c_[-q[:, 0], q[:, 2], -q[:, 1], np.ones(len(V))]      # HGM is in Blender axes, the HGA in Unity's
    nn = np.c_[-n[:, 0], n[:, 2], -n[:, 1]]
    P = np.einsum('vij,vj->vi', M, p)[:, :3]
    N = np.einsum('vij,vj->vi', M[:, :3, :3], nn)
    return P, N / np.maximum(np.linalg.norm(N, axis=1, keepdims=True), 1e-9)


def signed_min(G, T, TN, tris, near=0.03):
    """Smallest signed distance from points G to the triangles tris (indices into T, oriented by the normals TN):
    where a point projects inside a triangle within <near> of its plane, the plane distance with its sign (negative =
    under the surface); otherwise the distance to the nearest vertex, unsigned."""
    A, B, C = T[tris[:, 0]], T[tris[:, 1]], T[tris[:, 2]]
    n = np.cross(B - A, C - A); ln = np.linalg.norm(n, axis=1); ok = ln > 1e-12
    A, B, C, n = A[ok], B[ok], C[ok], n[ok] / ln[ok, None]
    flip = np.einsum('ij,ij->i', n, TN[tris[ok]].sum(1)) < 0; n[flip] *= -1      # outward, as the vertex normals say
    v0, v1 = B - A, C - A
    d00, d01, d11 = (v0 * v0).sum(1), (v0 * v1).sum(1), (v1 * v1).sum(1); den = d00 * d11 - d01 * d01
    best = np.inf
    for i in range(0, len(G), 64):
        g = G[i:i + 64]
        w = g[:, None, :] - A[None]                                   # (g, t, 3)
        dp = np.einsum('gtk,tk->gt', w, n)
        q = w - dp[..., None] * n[None]
        d20, d21 = np.einsum('gtk,tk->gt', q, v0), np.einsum('gtk,tk->gt', q, v1)
        bv = (d11 * d20 - d01 * d21) / den; bw = (d00 * d21 - d01 * d20) / den
        inside = (bv >= 0) & (bw >= 0) & (bv + bw <= 1) & (np.abs(dp) < near)
        plane = np.where(inside, dp, np.inf)
        k = np.abs(plane).argmin(1); pv = plane[np.arange(len(g)), k]
        vd = np.linalg.norm(g[:, None, :] - T[None], axis=2).min(1)
        val = np.where(np.isfinite(pv) & (np.abs(pv) <= vd), pv, vd)
        best = min(best, float(val.min()))
    return best


def chain_mask(V, png, dom):
    """The Pocket Watch's chain below the watch: gold texels (not the navy coat or cream face) in the rest pose's
    chain region, from the crown's side down past the shoulder and across the chest (Blender axes, front = -y)."""
    from PIL import Image
    tex = np.asarray(Image.open(png).convert('RGB')).astype(float) / 255; h, w = tex.shape[:2]
    uv = V['uv']
    c = tex[np.clip(((1 - uv[:, 1]) * h).astype(int), 0, h - 1), np.clip((uv[:, 0] * w).astype(int), 0, w - 1)]
    gold = (c[:, 0] > 0.5) & (c[:, 1] > 0.35) & (c[:, 2] < 0.35) & (c[:, 0] - c[:, 2] > 0.35)
    P = V['p']
    arm = np.array([d.split('.')[0] in ('UpperArm', 'LowerArm', 'Hand') for d in dom])
    return gold & ~arm & (P[:, 0] > -0.5) & (P[:, 0] < 0.1) & (P[:, 2] > 0.55) & (P[:, 2] < 1.3) & (P[:, 1] < 0.05)


def edges_of(I, m):
    """The unique edges of the triangles whose three corners are all in the mask m."""
    t = I[m[I].all(1)]; e = np.r_[t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]; e.sort(1)
    return np.unique(e, axis=0)


def crossings(P, E, T):
    """How many of the edges E (vertex pairs into P) pass through one of the triangles T (Moller-Trumbore)."""
    if len(E) == 0 or len(T) == 0: return 0
    O = P[E[:, 0]]; D = P[E[:, 1]] - O
    A, B, C = P[T[:, 0]], P[T[:, 1]], P[T[:, 2]]; e1, e2 = B - A, C - A
    hit = np.zeros(len(E), bool)
    for i in range(0, len(E), 256):
        o, d = O[i:i + 256, None], D[i:i + 256, None]
        pv = np.cross(d, e2[None]); det = (e1[None] * pv).sum(-1); ok = np.abs(det) > 1e-12
        inv = np.where(ok, 1 / np.where(ok, det, 1), 0); tv = o - A[None]
        u = (tv * pv).sum(-1) * inv; q = np.cross(tv, e1[None]); v = (d * q).sum(-1) * inv; t = (e2[None] * q).sum(-1) * inv
        hit[i:i + 256] = (ok & (u > 0) & (v > 0) & (u + v < 1) & (t > 0) & (t < 1)).any(1)
    return int(hit.sum())


def main():
    hgm, hga = sys.argv[1], sys.argv[2]
    want = sys.argv[3].split(',') if len(sys.argv) > 3 and not sys.argv[3].startswith('--') else None
    per_frame = '--frames' in sys.argv
    cross = '--cross' in sys.argv
    arms = '--arms' in sys.argv
    chain_png = sys.argv[sys.argv.index('--chain') + 1] if '--chain' in sys.argv else None
    names, V, I = read_hgm(hgm); bones, clips = read_hga(hga)
    bn = [b[0] for b in bones]; remap = np.array([bn.index(n) for n in names])
    dom = np.array(names)[V['b'][np.arange(len(V)), V['w'].argmax(1)]]
    gloves = {s: dom == f'Hand.{s}' for s in 'LR'}
    hand_i = {s: bn.index(f'Hand.{s}') for s in 'LR'}
    sets = {g: np.isin(dom, bs) for g, bs in GROUPS.items()}
    if chain_png:
        ch = chain_mask(V, chain_png, dom)
        sets = {g: m & ~ch for g, m in sets.items()}; sets['chain'] = ch
    forearms = {s: dom == f'LowerArm.{s}' for s in 'LR'}
    edges = {g: edges_of(I, m) for g, m in sets.items()}
    arm_tris = {s: I[np.isin(dom, [f'LowerArm.{s}', f'Hand.{s}'])[I].all(1)] for s in 'LR'}
    elbow_i = {s: bn.index(f'LowerArm.{s}') for s in 'LR'}
    tri_sets = {}
    for g, m in sets.items():
        idx = -np.ones(len(V), int); idx[m] = np.arange(m.sum())
        tri_sets[g] = idx[I[m[I].all(1)]]
    for cname, frames in clips.items():
        if want and cname not in want: continue
        worst = {g: (np.inf, -1) for g in sets}; rows = []; xrows = []
        for f in range(len(frames)):
            S, world = skin_mats(bones, frames[f], remap)
            P, N = skin(V, S)
            # the glove's own wrist opening sits inside the cuff, against the sleeve and coat: only the hand past
            # WRIST from the wrist joint (palm and fingers) counts
            gl = {s: gloves[s] & (np.linalg.norm(P - world[hand_i[s]][:3, 3], axis=1) > WRIST) for s in 'LR'}
            if arms:
                gl = {s: gl[s] | (forearms[s] & (np.linalg.norm(P - world[elbow_i[s]][:3, 3], axis=1) > ELBOW)) for s in 'LR'}
            row = {}
            for g, m in sets.items():
                d = min(signed_min(P[gl[s]], P[m], N[m], tri_sets[g]) for s in 'LR')
                row[g] = d
                if d < worst[g][0]: worst[g] = (d, f)
            rows.append(row)
            if cross:
                xrows.append({g: sum(crossings(P, edges[g], arm_tris[s]) for s in 'LR') for g in sets})
        print(f'{cname:9s} frames {len(frames):3d}  ' + '  '.join(
            f'{"arm" if arms else "glove"}-{g}: min {v * 100:6.1f} cm at frame {f:3d}' for g, (v, f) in worst.items()))
        if cross:
            print(f'{"":9s} edges through a forearm or glove: ' + '  '.join(
                f'{g}: max {max(r[g] for r in xrows):3d}, in {sum(r[g] > 0 for r in xrows):3d} frames' for g in sets))
        if per_frame:
            if cross:
                for g in sets: print(f'   {g} crossed: ' + ' '.join(f'{i}:{r[g]}' for i, r in enumerate(xrows)))
            for g in sets: print(f'   {g}: ' + ' '.join(f'{i}:{r[g] * 100:.1f}' for i, r in enumerate(rows)))


if __name__ == '__main__':
    main()
