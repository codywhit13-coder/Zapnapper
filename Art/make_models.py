"""Sculpts the thief and the storm cloud, and saves them for the game.

Shapes are described as distances ("how far is this point from the surface"), which can be
blended like clay, wrinkled like cloth and then turned into a mesh. Everything is original.
Run: python Art/make_models.py      (needs numpy, scipy, numba; about a minute)
Writes Game/Assets/Resources/Models/*.bytes
"""
import os, struct, sys, time
import numpy as np
from numba import njit
from scipy.ndimage import gaussian_filter, map_coordinates

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Game', 'Assets', 'Resources', 'Models')
V = lambda *a: np.array(a, np.float32)

# ---------------------------------------------------------------- noise

def volume(seed, blur):
    n = gaussian_filter(np.random.default_rng(seed).standard_normal((64, 64, 64)).astype(np.float32), blur, mode='wrap')
    return n / n.std()
SOFT = volume(1, 2.0)

def noise(p, scale, move=(0, 0, 0)):
    """Soft noise, roughly -1 to 1. scale = how many bumps per metre, per axis or for all."""
    q = (p * np.asarray(scale, np.float32) + np.asarray(move, np.float32)) * 6.0
    return map_coordinates(SOFT, [q[..., 0], q[..., 1], q[..., 2]], order=1, mode='grid-wrap') * 0.5

def folds(p, scale, move=(0, 0, 0)):
    """Creases in cloth: rounded ridges with sharp valleys that wander, split and fade. About -1 to 1."""
    bend = noise(p, 5.0, (2, 7, 4))[..., None] * 0.35
    b = noise(p, np.asarray(scale, np.float32) * 1.9, (9, 3, 6))
    a = noise(p + bend * 0.12, scale, move)
    return 1 - 2.6 * np.abs(a) + 0.45 * (1 - 2.6 * np.abs(b))

# ---------------------------------------------------------------- solids (distance to the surface)

def length(a): return np.sqrt((a * a).sum(-1))

def cone(p, a, b, ra, rb):
    """A limb from a to b, with a round end of its own size at each."""
    a, b = V(*a), V(*b); ab = b - a
    t = np.clip(((p - a) @ ab) / (ab @ ab), 0, 1)
    return length(p - a - t[..., None] * ab) - (ra + (rb - ra) * t)

def egg(p, c, r):
    q = (p - V(*c)) / V(*r); k = length(q)
    g = length(q / V(*r))
    return np.where(k < 1e-4, -min(r), k * (k - 1) / np.maximum(g, 1e-4))

def box(p, c, half, soft=0.0, turn=None):
    q = p - V(*c)
    if turn is not None: q = q @ turn
    d = np.abs(q) - (V(*half) - soft)
    return length(np.maximum(d, 0)) + np.minimum(d.max(-1), 0) - soft

def ring(p, c, big, small, axis=1):
    q = p - V(*c); o = [i for i in range(3) if i != axis]
    return np.sqrt((np.sqrt((q[..., o[0]] / big[0]) ** 2 + (q[..., o[1]] / big[1]) ** 2) * min(big) - min(big)) ** 2 + q[..., axis] ** 2) - small

def blend(a, b, k):
    h = np.clip(0.5 + 0.5 * (b - a) / k, 0, 1)
    return b + (a - b) * h - k * h * (1 - h)
def carve(a, b, k): return -blend(-a, b, k)
def turned(x=0, y=0, z=0):
    x, y, z = np.radians([x, y, z]); cx, sx, cy, sy, cz, sz = np.cos(x), np.sin(x), np.cos(y), np.sin(y), np.cos(z), np.sin(z)
    return (np.array([[cy, 0, sy], [0, 1, 0], [-sy, 0, cy]]) @ np.array([[1, 0, 0], [0, cx, -sx], [0, sx, cx]]) @ np.array([[cz, -sz, 0], [sz, cz, 0], [0, 0, 1]])).astype(np.float32)
def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

# ---------------------------------------------------------------- from distances to a mesh

@njit(cache=True)
def nets(d):
    nx, ny, nz = d.shape
    at = np.full((nx, ny, nz), -1, np.int32); pts = []; tri = []
    for x in range(nx - 1):
        for y in range(ny - 1):
            for z in range(nz - 1):
                n = 0; sx = sy = sz = 0.0
                for e in range(12):
                    ax = e // 4; u = e % 4 & 1; v = e % 4 >> 1
                    if ax == 0: a = (x, y + u, z + v); b = (x + 1, y + u, z + v)
                    elif ax == 1: a = (x + u, y, z + v); b = (x + u, y + 1, z + v)
                    else: a = (x + u, y + v, z); b = (x + u, y + v, z + 1)
                    da = d[a]; db = d[b]
                    if (da < 0) != (db < 0):
                        t = da / (da - db); n += 1
                        sx += a[0] + (b[0] - a[0]) * t; sy += a[1] + (b[1] - a[1]) * t; sz += a[2] + (b[2] - a[2]) * t
                if n:
                    at[x, y, z] = len(pts); pts.append((sx / n, sy / n, sz / n))
    for x in range(1, nx - 1):
        for y in range(1, ny - 1):
            for z in range(1, nz - 1):
                a = d[x, y, z] < 0
                for ax in range(3):
                    if ax == 0: b = d[x + 1, y, z] < 0; q = (at[x, y - 1, z - 1], at[x, y, z - 1], at[x, y, z], at[x, y - 1, z])
                    elif ax == 1: b = d[x, y + 1, z] < 0; q = (at[x - 1, y, z - 1], at[x - 1, y, z], at[x, y, z], at[x, y, z - 1])
                    else: b = d[x, y, z + 1] < 0; q = (at[x - 1, y - 1, z], at[x, y - 1, z], at[x, y, z], at[x - 1, y, z])
                    if a == b or min(q) < 0: continue
                    # Unity: clockwise seen from outside
                    if a: tri.append((q[0], q[2], q[1])); tri.append((q[0], q[3], q[2]))
                    else: tri.append((q[0], q[1], q[2])); tri.append((q[0], q[2], q[3]))
    return pts, tri

def mesh(shape, low, high, step):
    """shape(points) gives distances. Returns corners, normals, triangles and how open each corner is to the sky."""
    low, high = V(*low), V(*high); n = np.ceil((high - low) / step).astype(int) + 1
    g = np.stack(np.meshgrid(*[low[i] + np.arange(n[i], dtype=np.float32) * step for i in range(3)], indexing='ij'), -1)
    d = shape(g).astype(np.float32)
    pts, tri = nets(d)
    p = (np.array(pts, np.float32) * step + low).astype(np.float32); t = np.array(tri, np.int32)
    used = np.unique(t); back = np.full(len(p), -1); back[used] = np.arange(len(used)); p = p[used]; t = back[t]
    e = step * 0.45
    nrm = np.stack([shape(p + V(*(e if i == k else 0 for k in range(3)))) - shape(p - V(*(e if i == k else 0 for k in range(3)))) for i in range(3)], -1)
    nrm /= np.maximum(length(nrm), 1e-6)[:, None]
    # Unity's winding check: the triangles must face the way the normals do
    f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]); wrong = (f * nrm[t].mean(1)).sum(-1) < 0
    if wrong.mean() > 0.5: t = t[:, [0, 2, 1]]
    return p, nrm.astype(np.float32), t

def openness(shape, p, n, reach):
    o = np.zeros(len(p), np.float32); total = 0
    for k, r in enumerate((0.25, 0.5, 1.0)):
        w = 0.6 ** k; total += w; o += w * np.clip(shape(p + n * (reach * r)) / (reach * r), 0, 1)
    return o / total

def colour(hexes): return np.array([[int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)] for h in hexes], np.float32)

def save(name, parts):
    """Each part: corners, normals, triangles, colours (rgba 0-1), bone numbers (4) and weights (4)."""
    p, n, t, c, b, w = [], [], [], [], [], []; base = 0
    for q in parts:
        p.append(q[0]); n.append(q[1]); t.append(q[2] + base); c.append(q[3]); b.append(q[4]); w.append(q[5]); base += len(q[0])
    p, n, t, c, b, w = map(np.concatenate, (p, n, t, c, b, w))
    assert len(p) < 65000 and np.isfinite(p).all() and np.isfinite(n).all()
    os.makedirs(OUT, exist_ok=True)
    with open(os.path.join(OUT, name + '.bytes'), 'wb') as f:
        f.write(struct.pack('<iii', 1, len(p), len(t) * 3))
        f.write(p.astype('<f4').tobytes()); f.write((np.clip(n, -1, 1) * 127).round().astype(np.int8).tobytes())
        f.write((np.clip(c, 0, 1) * 255).round().astype(np.uint8).tobytes()); f.write(b.astype(np.uint8).tobytes())
        f.write((w * 255).round().astype(np.uint8).tobytes()); f.write(t.astype('<u2').tobytes())
    print('%-6s %6d corners %6d triangles' % (name, len(p), len(t)))

def pick(weights):
    """The four strongest bones of each corner."""
    order = np.argsort(-weights, 1)[:, :4]; w = np.take_along_axis(weights, order, 1)
    return order, w / w.sum(1, keepdims=True)

# ---------------------------------------------------------------- the thief
# Bones, in the order HeroView lists them. Modelled standing, arms lifted 60 degrees to the sides.
HIPS, TORSO, HEAD, THIGH_L, SHIN_L, THIGH_R, SHIN_R, ARM_L, FORE_L, ARM_R, FORE_R, TAIL, TAIL_END = range(13)
SHOULDER, SPREAD = (0.195, 1.42, 0.0), np.radians(60)
OUTWARD = np.array([np.sin(SPREAD), -np.cos(SPREAD), 0], np.float32)
def along(side, s): return np.array([side * (SHOULDER[0] + OUTWARD[0] * s), SHOULDER[1] + OUTWARD[1] * s, 0], np.float32)

COAT, TROUSERS, BOOT, BELT, SCARF, GLOVE, MASK, SKIN, HOOD, SOLE, METAL, EYE, LINING = range(13)
CLOTH = colour(['5d574d', '35332f', '4d3626', '5e4029', '8e1f19', '4a3322', '22211f', '7d5a44', '4e4a43', '17130f', '8d836d', '8f9290', '1d1b19'])
SHINE = np.array([0.20, 0.18, 0.50, 0.52, 0.18, 0.46, 0.15, 0.36, 0.20, 0.35, 0.78, 0.90, 0.10], np.float32)

def nearest(parts):
    """Joins {material: distance} and says which material each point belongs to."""
    keys = list(parts); d = np.stack([parts[k] for k in keys]); i = d.argmin(0)
    return d.min(0), np.array(keys)[i]

def trunk(p):
    t = blend(egg(p, (0, 1.00, -0.005), (0.158, 0.15, 0.112)), egg(p, (0, 1.12, 0.0), (0.142, 0.17, 0.10)), 0.06)
    t = blend(t, egg(p, (0, 1.29, -0.012), (0.172, 0.17, 0.122)), 0.07)
    t = blend(t, cone(p, (-0.15, 1.415, -0.012), (0.15, 1.415, -0.012), 0.066, 0.066), 0.06)
    return blend(t, cone(p, (0, 1.42, -0.01), (0, 1.52, 0.0), 0.075, 0.058), 0.04)

def tails(p):
    """The long skirt of the coat: open in front, split behind, with folds that deepen towards the hem."""
    x, y, z = p[..., 0], p[..., 1], p[..., 2]
    low = np.clip((1.06 - y) / 0.52, 0, 1.15)
    angle = np.arctan2(x, -z - 0.005)                   # 0 = straight back
    fold = np.cos(angle * 8 + 1.6 * noise(p, (0.8, 0.5, 0.8))) * 0.6 + np.cos(angle * 15 + 2) * 0.25
    rx, rz = 0.150 + 0.115 * low, 0.108 + 0.105 * low
    r = np.sqrt((x / rx) ** 2 + (z / rz) ** 2)
    d = np.abs((r - 1) * np.minimum(rx, rz) - fold * 0.022 * low) - 0.0135
    hem = 0.53 + 0.02 * noise(p, 1.5)
    d = np.maximum(d, np.maximum(hem - y, y - 1.07))
    d = np.maximum(d, (np.abs(angle) - 2.15) * 0.16)    # open front
    split = (0.012 + 0.05 * np.clip((0.86 - y) / 0.33, 0, 1)) - np.abs(x)
    return np.maximum(d, np.where((y < 0.87) & (z < 0), split, -1.0))

def body(p):
    x, y, z = p[..., 0], p[..., 1], p[..., 2]; m = {}
    crease = noise(p, (1.7, 3.6, 1.7)); fine = noise(p, (5, 8, 5), (3, 1, 2))
    coat = trunk(p) - 0.016
    for s in (-1, 1):
        sh, el, wr = along(s, 0.0), along(s, 0.29), along(s, 0.535)
        arm = blend(cone(p, sh, el, 0.066, 0.050), cone(p, el, wr, 0.051, 0.041), 0.025)
        t = (p - sh) @ np.array([s * OUTWARD[0], OUTWARD[1], 0], np.float32)
        # creases run round the sleeve and bunch up at the elbow and wrist
        bunch = 0.45 + 0.9 * np.exp(-((t - 0.28) / 0.07) ** 2) + 0.7 * np.exp(-((t - 0.49) / 0.06) ** 2)
        round_ = np.stack([t, (p - sh) @ np.array([-OUTWARD[1], s * OUTWARD[0], 0], np.float32) + 3 * s, z], -1)
        arm = arm - 0.0062 * bunch * folds(round_, (15, 5, 5))
        coat = blend(coat, arm, 0.045)
        m[METAL + 100 * (s + 2)] = np.maximum(np.abs(arm) - 0.006, np.abs(t - 0.505) - 0.007)
    waist = np.exp(-((y - 1.05) / 0.09) ** 2)
    chest = smooth(0.24, 0.17, np.abs(x))
    coat = coat - chest * 0.0055 * (0.6 + waist) * folds(p, (6, 9, 6), (4, 0, 2)) - 0.0025 * fine
    # it hangs open over a waistcoat, with wide lapels
    gap = 0.012 + 0.30 * np.clip(y - 1.13, 0, 0.3)
    lapel = (z > 0) * (np.abs(x) > gap) * smooth(0.055, 0.045, np.abs(x) - gap) * smooth(1.12, 1.18, y) * smooth(1.44, 1.40, y)
    coat = carve(coat - 0.011 * lapel, np.maximum(np.maximum(np.abs(x) - gap, 1.08 - y), 0.02 - z), 0.006)
    coat = coat + 0.004 * np.exp(-(x / 0.006) ** 2) * (z < 0)       # seam down the back
    m[COAT] = np.minimum(np.maximum(coat, 0.99 - y), tails(p))
    base = trunk(p)
    m[BELT] = np.maximum(base - 0.029, np.abs(y - 1.055) - 0.024)
    across = p @ (V(0.62, 0.78, 0.0) / np.hypot(0.62, 0.78)) - 1.005       # the strap of the bag, over the right shoulder
    m[BELT] = np.minimum(m[BELT], np.maximum(np.maximum(base - 0.031, np.abs(across) - 0.017), 1.02 - y))
    m[METAL] = np.minimum(box(p, (0, 1.055, 0.138), (0.030, 0.024, 0.012), 0.005), box(p, (0.052, 1.245, -0.160), (0.020, 0.018, 0.010), 0.004))
    # the bag on the left hip, with a flap
    bag = box(p, (-0.205, 0.955, -0.035), (0.045, 0.095, 0.105), 0.022) - 0.005 * crease
    bag = np.minimum(bag, box(p, (-0.216, 0.985, -0.035), (0.045, 0.068, 0.109), 0.018))
    m[GLOVE] = bag
    legs = egg(p, (0, 0.955, -0.008), (0.150, 0.115, 0.108))
    boots, soles, straps = [], [], []
    for s in (-1, 1):
        leg = blend(cone(p, (s * 0.088, 0.90, -0.008), (s * 0.098, 0.51, 0.006), 0.088, 0.061), cone(p, (s * 0.098, 0.51, 0.006), (s * 0.1, 0.30, -0.012), 0.062, 0.058), 0.03)
        knee = np.exp(-((y - 0.50) / 0.07) ** 2) + 0.9 * np.exp(-((y - 0.37) / 0.05) ** 2) + 0.3
        leg = leg - 0.0058 * knee * folds(p, (6, 15, 6), (s, 0, 0)) * smooth(0.90, 0.82, y)
        legs = blend(legs, leg, 0.05)
        b = blend(cone(p, (s * 0.1, 0.345, -0.012), (s * 0.1, 0.12, -0.008), 0.069, 0.050), egg(p, (s * 0.102, 0.062, 0.050), (0.050, 0.056, 0.132)), 0.045)
        b = blend(b, egg(p, (s * 0.1, 0.065, -0.030), (0.047, 0.062, 0.055)), 0.03)
        b = b - 0.0045 * (np.exp(-((y - 0.15) / 0.05) ** 2) + 0.2) * folds(p, (7, 17, 7), (0, s, 5))
        b = np.minimum(np.maximum(b, y - 0.365), ring(p, (s * 0.1, 0.358, -0.012), (0.070, 0.070), 0.0125))
        boots.append(np.maximum(b, 0.022 - y))
        foot = np.maximum(np.minimum(egg(p, (s * 0.102, 0.062, 0.050), (0.056, 0.2, 0.139)), egg(p, (s * 0.1, 0.065, -0.030), (0.053, 0.2, 0.062))), y - 0.026)
        soles.append(np.maximum(foot, np.maximum(-y, 0.012 - y - 0.02 * (z < -0.015) - 0.02 * (z > 0.03))))
        for h in (0.275, 0.125): straps.append(np.maximum(np.abs(b) - 0.007, np.abs(y - h + 0.15 * z) - 0.012))
    buttons = np.minimum.reduce([egg(p, (0, h, 0.118 - 0.10 * abs(h - 1.24)), (0.009, 0.009, 0.007)) for h in (1.13, 1.20, 1.27)])
    m[TROUSERS] = np.minimum(np.maximum(legs, y - 1.05), np.maximum(base - 0.002, np.maximum(1.0 - y, y - 1.44)))
    m[METAL] = np.minimum(m[METAL], buttons)
    m[BOOT], m[SOLE] = np.minimum(*boots), np.minimum(*soles)
    m[BELT] = np.minimum(m[BELT], np.minimum.reduce(straps))
    return m

def body_whole(p):
    d, who = nearest(body(p)); return d, who % 100
def body_weights(p, who):
    x, y, z = p.T; w = np.zeros((len(p), 13), np.float32); s = np.where(x < 0, 0, 1)
    row = np.arange(len(p)); sh = np.stack([along(-1, 0), along(1, 0)])[s]
    t = (p - sh) @ np.array([0, OUTWARD[1], 0], np.float32) + np.abs(p[:, 0] - sh[:, 0]) * OUTWARD[0] * np.where(np.abs(x) > SHOULDER[0], 1, -1)
    # only what lies close round the arm goes with it: the sides of the chest belong to the chest
    way = np.stack([along(-1, 1) - along(-1, 0), along(1, 1) - along(1, 0)])[s]; off = p - sh
    round_arm = length(off - (off * way).sum(-1, keepdims=True) * way)
    out = smooth(-0.055, 0.075, t) * smooth(0.120, 0.082, round_arm); fore = smooth(0.235, 0.345, t)
    up = smooth(0.95, 1.08, y); leg = smooth(0.97, 0.83, y); shin = smooth(0.565, 0.455, y)
    w[row, TORSO] = up * (1 - out); w[row, HIPS] = (1 - up) * (1 - leg)
    w[row, np.array([ARM_L, ARM_R])[s]] = up * out * (1 - fore); w[row, np.array([FORE_L, FORE_R])[s]] = up * out * fore
    w[row, np.array([THIGH_L, THIGH_R])[s]] = (1 - up) * leg * (1 - shin); w[row, np.array([SHIN_L, SHIN_R])[s]] = (1 - up) * leg * shin
    skirt = (who == COAT) & (y < 1.075) & (tails(p) < 0.006)
    top, end = smooth(1.06, 0.97, y), smooth(0.84, 0.70, y)
    w[skirt] = 0; w[skirt, TORSO] = (1 - top)[skirt]; w[skirt, TAIL] = (top * (1 - end))[skirt]; w[skirt, TAIL_END] = (top * end)[skirt]
    bag = who == GLOVE; w[bag] = 0; w[bag, TORSO] = 0.35; w[bag, HIPS] = 0.65
    return w

def head(p):
    x, y, z = p[..., 0], p[..., 1], p[..., 2]; m = {}
    crease = noise(p, (3.0, 4.2, 3.0), (5, 2, 1)); fine = noise(p, (9, 12, 9))
    skull = blend(egg(p, (0, 1.655, 0.000), (0.076, 0.098, 0.092)), egg(p, (0, 1.605, 0.030), (0.055, 0.066, 0.062)), 0.04)
    skull = blend(skull, cone(p, (0, 1.672, 0.084), (0, 1.632, 0.105), 0.010, 0.015), 0.012)                    # nose
    skull = blend(skull, cone(p, (-0.036, 1.688, 0.078), (0.036, 1.688, 0.078), 0.013, 0.013), 0.018)            # brow
    for s in (-1, 1): skull = carve(skull, egg(p, (s * 0.030, 1.667, 0.097), (0.017, 0.0075, 0.018)), 0.008)
    m[SKIN] = skull
    m[EYE] = np.minimum(egg(p, (-0.030, 1.667, 0.076), (0.0135, 0.0135, 0.0135)), egg(p, (0.030, 1.667, 0.076), (0.0135, 0.0135, 0.0135)))
    # cloth tied over nose and mouth
    cloth = blend(egg(p, (0, 1.598, 0.030), (0.068, 0.072, 0.078)), cone(p, (0, 1.652, 0.080), (0, 1.625, 0.102), 0.014, 0.020), 0.03) - 0.003 * crease
    m[MASK] = np.maximum(cloth, y - 1.654 + 0.22 * np.abs(x))
    # the hood: a deep shell with a soft point behind and folds falling onto the shoulders
    outer = blend(egg(p, (0, 1.668, -0.022), (0.112, 0.128, 0.128)), cone(p, (0, 1.735, -0.075), (0, 1.690, -0.165), 0.060, 0.022), 0.06)
    cowl = blend(egg(p, (0, 1.500, -0.020), (0.135, 0.085, 0.118)), egg(p, (0, 1.425, -0.022), (0.235, 0.068, 0.142)), 0.05)
    fall = blend(outer, cowl, 0.055)
    angle = np.arctan2(x, -z)
    drape = smooth(1.62, 1.42, y)
    fall = fall - 0.008 * drape * folds(p, (9, 4, 9)) - 0.0045 * (1 - drape) * folds(p, (6, 7, 6), (1, 2, 8)) - 0.0015 * fine
    fall = fall + 0.003 * np.exp(-(x / 0.004) ** 2) * (z < 0.02) * (y > 1.55)          # seam over the crown
    hollow = blend(egg(p, (0, 1.655, 0.020), (0.090, 0.112, 0.112)), egg(p, (0, 1.640, 0.130), (0.082, 0.112, 0.10)), 0.03)
    hood = carve(fall, hollow, 0.012)
    m[HOOD] = np.maximum(hood, 1.395 + 0.012 * np.cos(angle * 7) - y)
    m[LINING] = np.maximum(np.maximum(np.abs(hollow) - 0.004, fall + 0.004), 1.54 - y)
    wrap = blend(ring(p, (0, 1.520, 0.018), (0.088, 0.088), 0.030), ring(p, (0, 1.478, 0.025), (0.110, 0.106), 0.031), 0.012)
    m[SCARF] = wrap - 0.0065 * folds(p, (7, 19, 7), (3, 1, 0))
    return m
def head_whole(p): return nearest(head(p))
def head_weights(p, who):
    w = np.zeros((len(p), 13), np.float32); up = smooth(1.50, 1.60, p[:, 1]); up = np.where(who == SCARF, up * 0.4, up)
    w[:, HEAD] = up; w[:, TORSO] = 1 - up; return w

def hand(side, fist):
    c = along(side, 0.60); right = np.array([side * OUTWARD[0], OUTWARD[1], 0], np.float32); fwd = V(0, 0, 1); palm = np.cross(right, fwd)
    frame = np.stack([right, palm * -side, fwd], 1)     # along the arm, away from the palm, thumb forwards
    def shape(p):
        q = (p - c) @ frame; m = {}
        g = blend(box(q, (-0.005, 0, 0), (0.042, 0.018, 0.040), 0.016), cone(q, (-0.085, 0, 0), (-0.03, 0, 0), 0.034, 0.026), 0.02)
        for i in range(4):
            z = 0.030 - i * 0.0195; a = (0.034, 0.002, z); r = 0.0105 - 0.0006 * abs(i - 1.2)
            if fist: b, d, e = (0.062, -0.014, z), (0.050, -0.040, z), (0.020, -0.042, z)
            else: b, d, e = (0.070, -0.006 - 0.003 * i, z * 1.1), (0.094, -0.022 - 0.003 * i, z * 1.12), (0.106, -0.040, z * 1.1)
            f = np.minimum(np.minimum(cone(q, a, b, r, r), cone(q, b, d, r, r * 0.92)), cone(q, d, e, r * 0.92, r * 0.8))
            g = blend(g, f, 0.006)
        t = ((-0.020, -0.006, 0.036), (0.018, -0.026, 0.056), (0.044, -0.045, 0.036)) if fist else ((-0.020, -0.006, 0.036), (0.022, -0.020, 0.062), (0.050, -0.030, 0.066))
        g = blend(g, np.minimum(cone(q, t[0], t[1], 0.0135, 0.0125), cone(q, t[1], t[2], 0.0125, 0.010)), 0.008)
        g = g - 0.0018 * noise(p, 14)
        m[GLOVE] = g
        cuff = np.maximum(cone(q, (-0.115, 0, 0), (-0.055, 0, 0), 0.046, 0.036) - 0.002 * np.sin(q[..., 0] * 260), np.maximum(-0.112 - q[..., 0], q[..., 0] + 0.055))
        m[GLOVE] = np.minimum(g, cuff)
        m[METAL] = np.maximum(np.abs(cuff) - 0.004, np.abs(q[..., 0] + 0.072) - 0.005)
        return m
    return shape, c

def ease_seams(p, n, t, c, who):
    """Where two materials meet, such as a strap on the coat, the grid leaves saw teeth. Evens them out."""
    e = np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]); e = np.concatenate([e, e[:, ::-1]])
    many = np.bincount(e[:, 0], minlength=len(p)).astype(np.float32)[:, None]
    def around(v):
        s = np.zeros_like(v)
        for k in range(v.shape[1]): s[:, k] = np.bincount(e[:, 0], v[e[:, 1], k], len(v))
        return s / np.maximum(many, 1)
    seam = np.zeros(len(p), np.float32); np.maximum.at(seam, e[:, 0], (who[e[:, 0]] != who[e[:, 1]]).astype(np.float32))
    seam = np.maximum(seam, 0.6 * (around(seam[:, None])[:, 0] > 0))[:, None]
    for k in range(4): p = p + (around(p) - p) * seam * 0.6; n = n + (around(n) - n) * seam * 0.6
    c = c + (around(c) - c) * seam * 0.35
    return p, n / np.maximum(length(n), 1e-6)[:, None], c

def dressed(parts, low, high, step, weigh, reach=0.10):
    whole = lambda p: parts(p)
    p, n, t = mesh(lambda q: whole(q)[0], low, high, step)
    who = whole(p)[1]
    o = openness(lambda q: whole(q)[0], p, n, reach)
    # dirt and rain: darker low down and in the creases, worn paler on the edges
    worn = 1 + 0.22 * noise(p, 5.0) + 0.14 * noise(p, 22)
    c = CLOTH[who] * ((0.30 + 0.78 * o) * worn)[:, None]
    c = np.concatenate([c, SHINE[who][:, None]], 1)
    if parts is head_whole:         # iris and pupil
        d = length(p[:, :2] - np.where(p[:, :1] < 0, V(-0.030, 1.667), V(0.030, 1.667))); eye = who == EYE
        c[eye & (d < 0.0068), :3] = (0.16, 0.27, 0.32); c[eye & (d < 0.0034), :3] = 0.01
    b, w = pick(weigh(p, who))
    if parts is body_whole: p, n, c = ease_seams(p, n, t, c, who)
    return p, n, t, c, b, w

def thief():
    parts = [dressed(body_whole, (-0.80, -0.02, -0.33), (0.80, 1.60, 0.30), 0.0140, body_weights),
             dressed(head_whole, (-0.27, 1.37, -0.22), (0.27, 1.84, 0.17), 0.0112, head_weights, 0.07)]
    for side, bone in ((-1, FORE_L), (1, FORE_R)):
        shape, c = hand(side, side > 0)
        def one(p, bone=bone): return np.eye(13, dtype=np.float32)[np.full(len(p), bone)]
        parts.append(dressed(lambda p, s=shape: nearest(s(p)), c - 0.15, c + 0.15, 0.0080, lambda p, who, o=one: o(p), 0.03))
    # nothing below the coat and hood is needed where they cover it, but it costs little and never shows gaps
    save('thief', parts)

# ---------------------------------------------------------------- the cloud

def puffs(seed, count):
    d = np.random.default_rng(seed); out = []
    for i in range(count):
        a = d.uniform(0, 2 * np.pi); r = d.uniform(0.25, 1.0) ** 0.6; x, z = np.cos(a) * r * 1.95, np.sin(a) * r * 0.75 + 0.30
        top = (1 - (abs(x) / 2.5) ** 2) * 0.95
        out.append((x, d.uniform(-0.45, top * 0.75), z, d.uniform(0.42, 0.72) * (1.1 - 0.25 * abs(x))))
    return out
HEAP = puffs(12, 40)
CELLS = np.random.default_rng(4).random((16, 16, 16, 3)).astype(np.float32)

@njit(cache=True)
def cauliflower(p, scale, cells):
    """How far to the nearest scattered point: round bumps with sharp creases, like the top of a thundercloud."""
    out = np.empty(len(p), np.float32)
    for i in range(len(p)):
        qx, qy, qz = p[i, 0] * scale, p[i, 1] * scale, p[i, 2] * scale; ix, iy, iz = int(np.floor(qx)), int(np.floor(qy)), int(np.floor(qz)); best = 9.0
        for a in range(-1, 2):
            for b in range(-1, 2):
                for c in range(-1, 2):
                    o = cells[(ix + a) % 16, (iy + b) % 16, (iz + c) % 16]
                    e = (ix + a + o[0] - qx) ** 2 + (iy + b + o[1] - qy) ** 2 + (iz + c + o[2] - qz) ** 2
                    if e < best: best = e
        out[i] = best
    return np.sqrt(out)
def bumps(p, scale): return cauliflower(p.reshape(-1, 3).astype(np.float32), scale, CELLS).reshape(p.shape[:-1])

def cloud_shape(p):
    d = egg(p, (0, 0, 0.25), (1.75, 0.95, 0.95))
    for x, y, z, r in HEAP: d = blend(d, egg(p, (x, y, z), (r * 1.1, r * 0.95, r)), 0.16)
    calm = np.exp(-((p[..., 0] / 0.85) ** 2 + ((p[..., 1] + 0.02) / 0.62) ** 2)) * (p[..., 2] < 0.1)      # the face stays readable
    d = blend(d, egg(p, (0, 0.0, 0.02), (1.05, 0.80, 0.80)), 0.25)
    rough = 1 - 0.8 * calm
    d = d + (0.20 * (bumps(p, 1.7) - 0.45) + 0.095 * (bumps(p + 5, 3.7) - 0.45) + 0.04 * (bumps(p + 9, 8.0) - 0.45)) * rough
    under = p[..., 1] + 0.78 + 0.10 * noise(p, 0.5) + 0.05 * noise(p, 1.6)      # ragged, flatter underside
    return -blend(-d, under, 0.22)

def fist_shape(p):
    d = blend(egg(p, (0, 0, 0), (0.25, 0.24, 0.22)), egg(p, (0, -0.24, 0.10), (0.19, 0.22, 0.18)), 0.12)
    for x, y, z, r in ((-0.20, 0.20, -0.08, 0.10), (-0.02, 0.27, -0.10, 0.11), (0.17, 0.21, -0.08, 0.10), (0.27, -0.02, -0.10, 0.09)):
        d = blend(d, cone(p, (x * 0.6, y * 0.5, z * 0.4), (x, y, z), r * 1.1, r * 0.85), 0.07)
        d = blend(d, cone(p, (x, y, z), (x * 0.95, y * 0.92, z - 0.12), r * 0.8, r * 0.45), 0.05)
    return d + 0.06 * (bumps(p, 6.0) - 0.45) + 0.025 * (bumps(p + 3, 13.0) - 0.45)

def vapour(name, shape, low, high, step, reach, bottom, top):
    p, n, t = mesh(shape, low, high, step); o = openness(shape, p, n, reach)
    tall = smooth(bottom, top, p[:, 1]); c = np.zeros((len(p), 4), np.float32)
    c[:, :3] = ((0.34 + 0.66 * tall) * (0.42 + 0.62 * o))[:, None]; c[:, 3] = o
    save(name, [(p, n, t, c, np.zeros((len(p), 4)), np.eye(4)[np.zeros(len(p), int)])])

if __name__ == '__main__':
    start = time.time(); only = sys.argv[1:]
    if not only or 'thief' in only: thief()
    if not only or 'cloud' in only: vapour('cloud', cloud_shape, (-3.1, -1.4, -1.4), (3.1, 2.0, 2.0), 0.062, 0.42, -0.9, 0.9)
    if not only or 'fist' in only: vapour('fist', fist_shape, (-0.55, -0.6, -0.5), (0.55, 0.6, 0.45), 0.034, 0.12, -0.4, 0.3)
    print('%.0f seconds' % (time.time() - start))
