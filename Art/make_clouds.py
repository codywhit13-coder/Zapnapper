"""Computes the storm cloud as real vapour, and saves how it answers to light.

A block of air is filled with vapour, face and all. Light is sent through it from six sides and
from the lightning inside, and what reaches the eye is saved as two pictures for each mood:
  <name>A.png  red, green, blue = lit from the right, the left, above;  alpha = how solid it is
  <name>B.png  red, green = lit from behind, from the front;  blue = lit by its own lightning;  alpha = eyes and teeth:
               how far it is to their edge (half = on it), so the game can draw them sharp at any size
The game mixes those by the light that is really there (Vapour.shader). Everything is original.
Run: python Art/make_clouds.py [draft] [names]      (needs numpy, scipy, numba, PIL; about a minute)
"""
import os, sys, time
import numpy as np
from numba import njit, prange
from PIL import Image
from scipy.ndimage import distance_transform_edt, gaussian_filter, zoom

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Game', 'Assets', 'Resources', 'Clouds')

# ------------------------------------------------------------- noise that repeats, 96 cells a side
N = 96
def soft(seed, cells):
    n = gaussian_filter(np.random.default_rng(seed).standard_normal((N, N, N)).astype(np.float32), N / cells / 2.6, mode='wrap')
    return n / n.std()

@njit(parallel=True, fastmath=True, cache=True)
def billows(points, cells):
    """1 at scattered points, falling to 0 between them: round heads with creases, like the top of a thundercloud."""
    out = np.empty((N, N, N), np.float32)
    for i in prange(N):
        for j in range(N):
            for k in range(N):
                x, y, z = i * cells / N, j * cells / N, k * cells / N
                a, b, c = int(x), int(y), int(z); best = 9.0
                for da in range(-1, 2):
                    for db in range(-1, 2):
                        for dc in range(-1, 2):
                            o = points[(a + da) % cells, (b + db) % cells, (c + dc) % cells]
                            e = (a + da + o[0] - x) ** 2 + (b + db + o[1] - y) ** 2 + (c + dc + o[2] - z) ** 2
                            if e < best: best = e
                out[i, j, k] = max(0.0, 1.0 - best)
    return out
WARP = np.stack([soft(s, 6) for s in (1, 2, 3)], -1).astype(np.float32)
FINE = soft(4, 16).astype(np.float32)
HEADS = billows(np.random.default_rng(5).random((6, 6, 6, 3)).astype(np.float32), 6)

@njit(fastmath=True, inline='always')
def at(v, x, y, z):
    x, y, z = x * N, y * N, z * N
    a, b, c = int(np.floor(x)), int(np.floor(y)), int(np.floor(z)); x -= a; y -= b; z -= c
    a %= N; b %= N; c %= N; d, e, f = (a + 1) % N, (b + 1) % N, (c + 1) % N
    return (((v[a, b, c] * (1 - z) + v[a, b, f] * z) * (1 - y) + (v[a, e, c] * (1 - z) + v[a, e, f] * z) * y) * (1 - x)
            + ((v[d, b, c] * (1 - z) + v[d, b, f] * z) * (1 - y) + (v[d, e, c] * (1 - z) + v[d, e, f] * z) * y) * x)

@njit(fastmath=True, inline='always')
def step(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)

# ------------------------------------------------------------- the vapour
@njit(parallel=True, fastmath=True, cache=True)
def fill(nx, ny, nz, low, size, puffs, holes, lights, face, base, veil, teeth, warp, w0, fine, heads, wild, pit, fire, deep):
    """How thick the vapour is, and where it burns. puffs, holes, lights: x y z, three sizes, tilt, weight.
    pit, fire, deep: the face seen from in front: where it is hollow, where it burns, and how deep that goes."""
    thick = np.zeros((ny, nx, nz), np.float32); burn = np.zeros((ny, nx, nz), np.float32)
    for j in prange(ny):
        for i in range(nx):
            for k in range(nz):
                x, y, z = low[0] + (i + .5) * size, low[1] + (j + .5) * size, low[2] + (k + .5) * size
                u, v, w = x * .11 + .3, y * .11 + .1, z * .11 + .7
                wx, wy, wz = at(warp, u, v, w), at(w0, u, v, w), at(warp, v + .4, w, u)
                qx, qy, qz = x + .15 * wx, y + .12 * wy, z + .12 * wz
                # The great shapes: a pile of soft lumps, joined.
                s = 0.0
                for p in puffs:
                    dx, dy, dz = (qx - p[0]) / p[3], (qy - p[1]) / p[4], (qz - p[2]) / p[5]
                    r = dx * dx + dy * dy + dz * dz
                    if r < 3.0: s += p[7] * (np.exp(-1.9 * r) - .003346)
                if s < 0.05: continue
                calm = np.exp(-((x / 1.25) ** 2 + ((y + .1) / .85) ** 2)) * face if z < 0.2 else 0.0
                # Heads upon heads upon heads.
                h = .52 * at(heads, qx * .17, qy * .17, qz * .17) + .29 * at(heads, qx * .39 + .3, qy * .39, qz * .39) + .17 * at(heads, qx * .85, qy * .85 + .6, qz * .85) + .10 * at(heads, qx * 1.8, qy * 1.8, qz * 1.8 + .2)
                d = s - .62 + (h - .58) * (1.75 - 1.05 * calm) - .6 * (1 - step(.04, .15, s))       # the last term lets it end softly
                # The face is hollowed out of it, raggedly.
                f = at(fine, x * .55, y * .55, z * .55)
                saw = abs(((x + .03 * f) * 2.6 + 50.25) % 1.0 * 2 - 1) - .5          # the mouth is a jagged tear
                saw = saw * (1 - wild) + wild * min(.75, max(-.75, .34 * at(fine, x * .27 + .81, .35, .15) + .24 * at(fine, x * .62 + .1, .5, .3)))    # torn at random, not cut like teeth
                for m in range(len(holes)):
                    p = holes[m]; c, n = np.cos(p[6]), np.sin(p[6]); jag = teeth * saw if m == 2 else 0.0
                    a, b = x - p[0] + .05 * wx + .03 * f, y - p[1] - p[8] * (x - p[0]) ** 2 + .05 * wy + .03 * f + jag
                    r = np.sqrt(((a * c + b * n) / p[3]) ** 2 + ((b * c - a * n) / p[4]) ** 2 + ((z - p[2]) / p[5]) ** 2)
                    d -= p[7] * (1 - step(.55, 1.25, r))
                if pit[j, i] > 0: d -= 1.6 * pit[j, i] * (1 - step(deep[j, i] - .10, deep[j, i] + .22, z))
                # Below it frays into rain.
                under = base + .16 * wx + .10 * f
                d -= step(0.0, .50, under - y) * (.75 - veil * step(.1, .9, at(heads, x * .30, y * .035, z * .30) + .25 * f))
                e = d + .030 * f + .028 * at(fine, x * 1.3, y * 1.3 - .4, z * 1.3)
                thick[j, i, k] = step(-.02, .20, e) * (.40 + .80 * step(.0, .5, d))
                for m in range(len(lights)):
                    p = lights[m]; c, n = np.cos(p[6]), np.sin(p[6]); jag = teeth * saw if m == 2 else 0.0
                    a, b = x - p[0] + .02 * wx, y - p[1] - p[8] * (x - p[0]) ** 2 + .02 * wy + jag
                    r = np.sqrt(((a * c + b * n) / p[3]) ** 2 + ((b * c - a * n) / p[4]) ** 2 + ((z - p[2]) / p[5]) ** 2)
                    burn[j, i, k] += p[7] * (1 - step(.35, 1.0, r)) * max(0.15, 1 + .30 * f + wild * (.35 * at(fine, x * .30, y * .16 + .4, .7) - .10))
                if fire[j, i] > 0: burn[j, i, k] += fire[j, i] * np.exp(-((z - deep[j, i] + .10) / .07) ** 2) * max(.3, 1 + .16 * f)
    return thick, burn

@njit(parallel=True, fastmath=True, cache=True)
def fill_front(nx, ny, nz, size, puffs, warp, w0, fine, heads):
    """A storm front along the horizon, 12 across and then the same again, so that it goes all the way round."""
    thick = np.zeros((ny, nx, nz), np.float32)
    for j in prange(ny):
        for i in range(nx):
            for k in range(nz):
                x, y, z = (i + .5) * size, (j + .5) * size, (k + .5) * size
                u, v, w = x / 12, y / 12 + .1, z / 12 + .7
                qx, qy, qz = x + .16 * at(warp, u, v, w), y + .10 * at(w0, u, v, w), z + .12 * at(warp, u, v + .4, w)
                s = 0.0
                for p in puffs:
                    dx, dy, dz = ((qx - p[0] + 6) % 12 - 6) / p[3], (qy - p[1]) / p[4], (qz - p[2]) / p[5]
                    r = dx * dx + dy * dy + dz * dz
                    if r < 3.0: s += p[7] * (np.exp(-1.9 * r) - .003346)
                if s < .05: continue
                h = .52 * at(heads, qx * .25, qy * .25, qz * .25) + .29 * at(heads, qx * .5 + .3, qy * .5, qz * .5) + .17 * at(heads, qx, qy + .6, qz) + .10 * at(heads, qx * 2, qy * 2, qz * 2 + .2)
                d = s - .60 + (h - .58) * 1.5 - .6 * (1 - step(.04, .15, s)); e = d + .03 * at(fine, x * .5, y * .5, z * .5)
                thick[j, i, k] = step(-.02, .22, e) * (.40 + .80 * step(.0, .5, d))
    return thick

@njit(fastmath=True, inline='always')
def soak(t):
    """Light left after passing so much vapour. It bounces about inside, so some gets far deeper than straight rays would."""
    return .56 * np.exp(-t) + .28 * np.exp(-.28 * t) + .16 * np.exp(-.07 * t)

@njit(parallel=True, fastmath=True, cache=True)
def seen(thick, burn, sigma):
    """What the eye, far in front, sees of every bit of vapour; and the lightning that shines through."""
    ny, nx, nz = thick.shape; share = np.empty_like(thick); solid = np.empty((ny, nx), np.float32); core = np.zeros((ny, nx), np.float32)
    for j in prange(ny):
        for i in range(nx):
            left = 1.0; c = 0.0
            for k in range(nz):
                a = 1 - np.exp(-sigma * thick[j, i, k]); share[j, i, k] = left * a; c += left * burn[j, i, k]; left *= 1 - a
            solid[j, i] = 1 - left; core[j, i] = c
    return share, solid, core

@njit(parallel=True, fastmath=True)
def spread(t, o):
    a, b = t.shape
    for i in prange(a):
        for j in range(b):
            o[i, j] = .6 * t[i, j] + .1 * (t[max(i - 1, 0), j] + t[min(i + 1, a - 1), j] + t[i, max(j - 1, 0)] + t[i, min(j + 1, b - 1)])

def lit(thick, share, axis, back, sigma, round_=False):
    """Sends light through along one axis; it widens a little as it goes. Returns the picture that gives."""
    t = np.moveaxis(thick, axis, 0); s = np.moveaxis(share, axis, 0); out = np.zeros(share.shape[:2], np.float32)
    depth = np.zeros(t.shape[1:], np.float32); other = depth.copy(); order = range(len(t) - 1, -1, -1) if back else range(len(t))
    fade = np.float32(1 - .0045 * 2048 / len(t)) if round_ else np.float32(1)       # the moon stands high, so shadows end
    if round_:       # it joins up with itself, so the light has already come through the far end
        for i in list(order)[len(t) // 3:]: depth = depth * fade + sigma * t[i]; spread(depth, other); depth, other = other, depth
    for i in order:
        got = _soak(depth, s[i])
        if axis == 2: out += got
        else: (out[i] if axis == 0 else out[:, i])[:] = got.sum(1)
        depth = depth * fade + sigma * t[i]; spread(depth, other); depth, other = other, depth
    return out
@njit(parallel=True, fastmath=True)
def _soak(depth, share):
    o = np.empty(depth.shape, np.float32)
    for i in prange(depth.shape[0]):
        for j in range(depth.shape[1]): o[i, j] = soak(depth[i, j]) * share[i, j]
    return o

@njit(parallel=True, fastmath=True, cache=True)
def own(thick, sources, sigma, size, near):
    """How brightly each bit of vapour is lit by the lightning burning in the cloud."""
    ny, nx, nz = thick.shape; out = np.zeros_like(thick)
    for j in prange(ny):
        for i in range(nx):
            for k in range(nz):
                for s in sources:
                    a, b, c = s[0] - i, s[1] - j, s[2] - k; r = np.sqrt(a * a + b * b + c * c) + 1e-3; m = int(r) + 1; t = 0.0
                    for q in range(m):
                        g = (q + .5) / m; t += thick[int(j + b * g), int(i + a * g), int(k + c * g)]
                    out[j, i, k] += s[3] * soak(t * r / m * sigma) / (.05 + (r * size) ** 2 * (1 + near * (r * size) ** 2))
    return out

def bake(name, wide, tall, scale, low, high, puffs, holes, lights, teeth, face, base, veil, density=26.0, wild=0.0, features=None, near=0.0, power=1.0):
    began = time.time(); size = (high[0] - low[0]) / wide; nz = int((high[2] - low[2]) / size)
    f = lambda a: np.array(a, np.float32).reshape(-1, 9)
    pit = np.zeros((tall, wide), np.float32); fire2 = pit.copy(); deep = pit.copy()
    if features:
        x, y = np.meshgrid(low[0] + (np.arange(wide * 3) + .5) * size / 3, low[1] + (np.arange(tall * 3) + .5) * size / 3)
        eyes, jaws, teeth_ = (edge(a, size / 3 / FACE) for a in features(x / FACE, y / FACE))        # measured in the face's own size
        sharp = np.maximum(eyes, teeth_)
        pit = np.maximum(rise(-.10, .02, eyes), rise(-.12, .02, jaws)).astype(np.float32); deep = np.where(jaws > eyes, .10, -.16).astype(np.float32)
        fire2 = np.maximum(rise(.0, .10, eyes), .55 * rise(.0, .08, teeth_)).astype(np.float32)
    thick, burn = fill(wide, tall, nz, np.array(low, np.float32), size, f(puffs), f(holes), f(lights), face, base, veil, teeth, WARP[..., 0], WARP[..., 1], FINE, HEADS, wild, pit, fire2, deep)
    sigma = density * size
    share, solid, core = seen(thick, burn, sigma)
    light = [lit(thick, share, a, b, sigma) for a, b in ((1, True), (1, False), (0, True), (2, True), (2, False))]
    # The glow of its own lightning is soft, so a coarse block of air will do.
    q = 6; ny, nx = tall // q * q, wide // q * q; mz = nz // q * q
    small = thick[:ny, :nx, :mz].reshape(ny // q, q, nx // q, q, mz // q, q).mean((1, 3, 5))
    fire = burn[:ny, :nx, :mz].reshape(ny // q, q, nx // q, q, mz // q, q).mean((1, 3, 5))
    glow = np.zeros((tall, wide), np.float32)
    if fire.max() > 0:
        where = np.argwhere(fire > .12 * fire.max()); pick = where[np.random.default_rng(1).permutation(len(where))[:140 if features else 90]]
        src = np.array([(i, j, k, fire[j, i, k]) for j, i, k in pick], np.float32); src[:, 3] *= power / src[:, 3].sum()
        if features: src[:, 2] = np.maximum(1, src[:, 2] - .42 / (size * q))        # it shines from the lips, not from the bottom of the throat
        around = own(small, src, sigma * q, size * q, near)
        for k in range(nz):
            layer = around[:, :, min(k // q, around.shape[2] - 1)]
            glow += zoom(layer, (tall / layer.shape[0], wide / layer.shape[1]), order=1)[:tall, :wide] * share[:, :, k]
    solid_ = np.maximum(solid, 1e-3)[None]
    right, left, top, back, front, own_ = np.stack(light + [glow]) / solid_
    if features: own_ = 1 - np.exp(-own_ * .55); own_ *= 2.3        # bright beside the mouth, but never a flat white
    # Where there is no vapour the colours carry on outwards, so that edges do not turn dark.
    def out_(a):
        n = gaussian_filter(a * solid, 6 * scale); d = gaussian_filter(solid, 6 * scale); t = np.clip(solid * 12, 0, 1); return a * t + n / np.maximum(d, 1e-4) * (1 - t)
    px = lambda *c: Image.fromarray((np.clip(np.stack(c, -1)[::-1], 0, 1) * 255 + .5).astype(np.uint8), 'RGBA')
    A = px(*(out_(a) for a in (right, left, top)), solid); B = px(out_(back), out_(front), out_(own_) * .30, np.clip(.5 + sharp / REACH / 2, 0, 1) if features else core * size * 5.0)
    os.makedirs(OUT, exist_ok=True); A.save(os.path.join(OUT, name + 'A.png'), optimize=True); B.save(os.path.join(OUT, name + 'B.png'), optimize=True)
    print('%s: %dx%dx%d, %.0f s, %d%% solid, glow %.2f, core %.2f' % (name, wide, tall, nz, time.time() - began, 100 * (solid > .5).mean(), out_(own_).max() * .3, (core * size * 5).max()))

def front(wide, tall, scale):
    began = time.time(); size = 12.0 / wide; d = np.random.default_rng(21); puffs = []
    for i in range(22):
        x, high, z = (i + d.uniform(-.4, .4)) * 12 / 22, d.uniform(.35, 1.0) ** 1.5 * 2.15, d.uniform(.6, 1.5); wide_ = d.uniform(.40, .75)
        for k in range(4): puffs.append((x + d.uniform(-.2, .2), high * (k + .35) / 4, z, wide_ * (1.25 - .17 * k), high * .30 + .12, .55, 0, .85, 0))
        puffs.append((x + d.uniform(-.3, .3), .12, z, .9, .42, .7, 0, .7, 0))
    thick = fill_front(wide, tall, int(2.1 / size), size, np.array(puffs, np.float32), WARP[..., 0], WARP[..., 1], FINE, HEADS); sigma = 22.0 * size
    share, solid, _ = seen(thick, np.zeros_like(thick), sigma)
    light = [lit(thick, share, a, b, sigma, a == 1) for a, b in ((1, True), (1, False), (2, True), (0, True))]
    k = np.maximum(solid, 1e-3); blur = lambda a: gaussian_filter(a, 6 * scale, mode=('nearest', 'wrap')); f = np.clip(solid * 12, 0, 1)
    c = [np.clip(a / k * f + blur(a) / np.maximum(blur(solid), 1e-4) * (1 - f), 0, 1) for a in light]
    # red, green = lit from the right, the left; blue = from behind and above together
    c = np.stack([c[0], c[1], .5 * c[2] + .5 * c[3], solid], -1)[::-1]
    Image.fromarray((np.clip(c, 0, 1) * 255 + .5).astype(np.uint8), 'RGBA').save(os.path.join(OUT, 'Front.png'), optimize=True)
    print('Front: %.0f s, %d%% solid' % (time.time() - began, 100 * (solid > .5).mean()))

FACE = .88       # how large the face is; Vapour.shader and CloudView.cs have the same number

def P(x, y, z, a, b, c, tilt=0.0, w=1.0, bend=0.0): return (x, y, z, a, b, c, tilt, w, bend)

# ------------------------------------------------------------- the monster: its face is the whole cloud, not a mask on it
def pile(seed, extra):
    """A thunderhead that dwarfs its own face: tall towers, wide heavy shoulders, and a belly that trails off into rain."""
    d = np.random.default_rng(seed)
    p = [P(0, .15, .55, 2.05, 1.40, 1.0, 0, 1.15), P(-1.35, .85, .75, 1.10, .90, .75, 0, .90), P(1.35, .90, .75, 1.10, .90, .75, 0, .90), P(.0, 1.35, .75, 1.35, .85, .75, 0, .90),
        P(.30, 2.00, .85, 1.00, .72, .65, 0, .85), P(-.55, 1.85, .85, .80, .62, .6, 0, .75), P(.55, 2.45, .95, .66, .50, .5, 0, .65), P(1.35, 1.65, .90, .75, .60, .6, 0, .70), P(-1.60, 1.40, .90, .72, .55, .6, 0, .65),      # one crown, stepping down to both sides
        P(-2.25, .20, .6, 1.05, .80, .75, 0, .95), P(2.35, .25, .6, 1.05, .85, .75, 0, .95), P(-3.0, -.25, .7, .62, .44, .5, 0, .8), P(3.05, -.20, .7, .62, .44, .5, 0, .8),
        P(0, -1.05, .35, 1.75, .90, .85, 0, 1.05), P(0, -1.75, .40, 1.75, .60, .65, 0, 1.0), P(-1.75, -.90, .55, 1.0, .72, .65, 0, .90), P(1.75, -.90, .55, 1.0, .72, .65, 0, .90)]
    p = [P(q[0] * 1.27, q[1] * 1.22 + .10, q[2], q[3] * 1.24, q[4] * 1.24, q[5] * 1.05, 0, q[7]) for q in p]
    p += [P(-3.55, -.75, .6, .85, .55, .6, 0, .85), P(3.60, -.70, .6, .85, .58, .6, 0, .85), P(-2.5, -1.55, .5, 1.25, .60, .65, 0, .90), P(2.5, -1.55, .5, 1.25, .60, .65, 0, .90)]
    for i in range(30):
        a = d.uniform(.02, np.pi - .02); r = d.uniform(.82, 1.05); p.append(P(np.cos(a) * 3.35 * r, np.sin(a) * 2.35 * r + .05, d.uniform(-.1, .8), *(d.uniform(.36, .66),) * 3, 0, .55))
    # Brow and cheeks go with the face.
    return p + [P(q[0] * FACE, q[1] * FACE, q[2] * .92, q[3] * FACE, q[4] * FACE, q[5] * .9, q[6], q[7]) for q in extra]

def rise(a, b, v): t = np.clip((v - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

REACH = .35      # how far from an edge is still told apart; Vapour.shader has the same number

def edge(inside, size):
    """Distance to the edge of a shape drawn three times too large: above 0 inside, below 0 outside."""
    inside = gaussian_filter(inside.astype(np.float32), .012 / size) > .5          # no corner is needle sharp
    d = (distance_transform_edt(inside) - distance_transform_edt(~inside)) * size
    return d.reshape(d.shape[0] // 3, 3, d.shape[1] // 3, 3).mean((1, 3)).astype(np.float32)

def blade(x, y, side, tilt, top, bottom):
    """An eye: a blade that sweeps up and outwards, nearly straight under the brow and curved below."""
    a, b = x * side - EYE[0], y - EYE[1]; u, v = a * np.cos(tilt) + b * np.sin(tilt), b * np.cos(tilt) - a * np.sin(tilt)
    q = np.clip(1 - (u / np.where(u > 0, .74, .62)) ** 2, 0, 1)
    return (v < top * q) & (v > -bottom * q ** .85) & (q > 0)
EYE = (.78, .34)

def tooth(x, y, at_, base, wide, long, lean=0.0):
    """One fang, from its base to its point. long is below 0 for those that point up from the lower jaw."""
    t = np.clip((base - y) / long, 0, 1)
    return (np.abs(x - at_ - lean * t ** 2) < wide * (1 - t ** 1.35)) & ((base - y) / long > -.4) & ((base - y) / long < 1)

def angry_face(x, y):
    eyes = blade(x, y, -1, .46, .10, .34) | blade(x, y, 1, .46, .10, .34)
    # A roar: a dark throat between two rows of fangs.
    w = 1.36; q = np.clip(1 - np.abs(x / w) ** 2.3, 0, 1); lip = lambda v: -.62 - .30 * (v / w) ** 2 - .36 * np.abs(v / w) ** 5; chin = lambda v: -1.62 + .10 * np.abs(v / w) ** 2 + .22 * np.abs(v / w) ** 6
    jaws = (y < lip(x)) & (y > chin(x)) & (q > 0); teeth = np.zeros_like(jaws)
    for at_, wide, long in ((.115, .100, .24), (.335, .105, .27), (.60, .150, .56), (.86, .100, .27), (1.06, .080, .19)):
        for s_ in (-1, 1): teeth |= tooth(x, y, s_ * at_, lip(at_), wide, long, -s_ * .05)
    for at_, wide, long in ((.0, .095, .19), (.215, .100, .22), (.455, .130, .40), (.70, .095, .22), (.90, .075, .15)):
        for s_ in (-1, 1): teeth |= tooth(x, y, s_ * at_, chin(at_), wide, -long, -s_ * .03)
    return eyes, jaws, teeth & (y < lip(x) - .035) & (y > chin(x) + .035)

def smug_face(x, y):
    # Lids half down, one brow raised.
    eyes = blade(x, y, -1, .06, .13, .27) | blade(x, y, 1, .24, .03, .27)
    # A grin from side to side, its fangs shut like a trap.
    w = 1.52; t = np.clip(np.abs(x) / w, 0, 1); mid = -1.08 + .60 * t ** 2 + .05 * x; h = .37 * (1 - t ** 2) ** .62
    zig = np.abs(((x + .16) / .37) % 1.0 * 2 - 1) - .5                    # -.5 to .5
    jaws = (np.abs(y - mid) < h) & (t < 1)
    return eyes, jaws, (np.abs(y - mid) < h - .035) & (np.abs(y - mid - zig * h * 1.15) > .040) & (h > .135)

def angry():
    brow = [P(s * .92, .93, -.70, .84, .31, .50, s * .46, 1.1) for s in (-1, 1)] + [P(0, .52, -.66, .36, .36, .42, 0, .80)]        # a heavy brow, low in the middle
    cheek = [P(s * 1.52, -.30, -.30, .50, .50, .45, 0, .60) for s in (-1, 1)] + [P(0, -1.72, -.40, 1.05, .30, .50, 0, .75), P(0, -.34, -.45, .80, .24, .40, 0, .50)]
    return pile(3, brow + cheek), [], [], .24

def smug():
    brow = [P(-.90, .97, -.68, .80, .29, .50, .04, 1.05), P(.90, .82, -.68, .80, .29, .50, .24, 1.05), P(0, .62, -.60, .36, .32, .42, 0, .65)]
    cheek = [P(s * 1.62, -.10, -.42, .48, .46, .45, 0, .75) for s in (-1, 1)] + [P(0, -1.76, -.42, 1.15, .32, .50, 0, .85), P(0, -.34, -.45, .80, .24, .40, 0, .50)]
    return pile(3, brow + cheek), [], [], .11

if __name__ == '__main__':
    only = sys.argv[1:]; scale = .5 if 'draft' in only else 1.0; only = [a for a in only if a != 'draft']; start = time.time()
    for name, mood, look in (('Angry', angry, angry_face), ('Smug', smug, smug_face)):
        if not only or name in only: bake(name, int(1344 * scale), int(1008 * scale), scale, (-4.8, -3.3, -1.5), (4.8, 3.9, 1.9), *mood(), face=.55, base=-2.35, veil=.62, features=look, near=.9, power=3.0)
    if not only or 'Front' in only: front(int(2048 * scale), int(512 * scale), scale)
    print('%.0f seconds' % (time.time() - start))
