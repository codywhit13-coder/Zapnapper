"""Computes the storm cloud as real vapour, and saves how it answers to light.

A block of air is filled with vapour, face and all. Light is sent through it from six sides and
from the lightning inside, and what reaches the eye is saved as two pictures for each mood:
  <name>A.png  red, green, blue = lit from the right, the left, above;  alpha = how solid it is
  <name>B.png  red, green = lit from behind, from the front;  blue = lit by its own lightning;  alpha = the lightning itself
The game mixes those by the light that is really there (Vapour.shader). Everything is original.
Run: python Art/make_clouds.py [draft] [names]      (needs numpy, scipy, numba, PIL; about a minute)
"""
import os, sys, time
import numpy as np
from numba import njit, prange
from PIL import Image
from scipy.ndimage import gaussian_filter, zoom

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
def fill(nx, ny, nz, low, size, puffs, holes, lights, face, base, veil, teeth, warp, w0, fine, heads, wild):
    """How thick the vapour is, and where it burns. puffs, holes, lights: x y z, three sizes, tilt, weight."""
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
                calm = np.exp(-((x / 1.40) ** 2 + ((y + .1) / .95) ** 2)) * face if z < 0.2 else 0.0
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
def own(thick, sources, sigma, size):
    """How brightly each bit of vapour is lit by the lightning burning in the cloud."""
    ny, nx, nz = thick.shape; out = np.zeros_like(thick)
    for j in prange(ny):
        for i in range(nx):
            for k in range(nz):
                for s in sources:
                    a, b, c = s[0] - i, s[1] - j, s[2] - k; r = np.sqrt(a * a + b * b + c * c) + 1e-3; m = int(r) + 1; t = 0.0
                    for q in range(m):
                        g = (q + .5) / m; t += thick[int(j + b * g), int(i + a * g), int(k + c * g)]
                    out[j, i, k] += s[3] * soak(t * r / m * sigma) / (.05 + (r * size) ** 2)
    return out

def bake(name, wide, tall, scale, low, high, puffs, holes, lights, teeth, face, base, veil, density=26.0, wild=0.0):
    began = time.time(); size = (high[0] - low[0]) / wide; nz = int((high[2] - low[2]) / size)
    f = lambda a: np.array(a, np.float32).reshape(-1, 9)
    thick, burn = fill(wide, tall, nz, np.array(low, np.float32), size, f(puffs), f(holes), f(lights), face, base, veil, teeth, WARP[..., 0], WARP[..., 1], FINE, HEADS, wild)
    sigma = density * size
    share, solid, core = seen(thick, burn, sigma)
    light = [lit(thick, share, a, b, sigma) for a, b in ((1, True), (1, False), (0, True), (2, True), (2, False))]
    # The glow of its own lightning is soft, so a coarse block of air will do.
    q = 6; ny, nx = tall // q * q, wide // q * q; mz = nz // q * q
    small = thick[:ny, :nx, :mz].reshape(ny // q, q, nx // q, q, mz // q, q).mean((1, 3, 5))
    fire = burn[:ny, :nx, :mz].reshape(ny // q, q, nx // q, q, mz // q, q).mean((1, 3, 5))
    glow = np.zeros((tall, wide), np.float32)
    if fire.max() > 0:
        where = np.argwhere(fire > .12 * fire.max()); pick = where[np.random.default_rng(1).permutation(len(where))[:90]]
        src = np.array([(i, j, k, fire[j, i, k]) for j, i, k in pick], np.float32); src[:, 3] /= src[:, 3].sum()
        around = own(small, src, sigma * q, size * q)
        for k in range(nz):
            layer = around[:, :, min(k // q, around.shape[2] - 1)]
            glow += zoom(layer, (tall / layer.shape[0], wide / layer.shape[1]), order=1)[:tall, :wide] * share[:, :, k]
    solid_ = np.maximum(solid, 1e-3)[None]
    right, left, top, back, front, own_ = np.stack(light + [glow]) / solid_
    # Where there is no vapour the colours carry on outwards, so that edges do not turn dark.
    def out_(a):
        n = gaussian_filter(a * solid, 6 * scale); d = gaussian_filter(solid, 6 * scale); t = np.clip(solid * 12, 0, 1); return a * t + n / np.maximum(d, 1e-4) * (1 - t)
    px = lambda *c: Image.fromarray((np.clip(np.stack(c, -1)[::-1], 0, 1) * 255 + .5).astype(np.uint8), 'RGBA')
    A = px(*(out_(a) for a in (right, left, top)), solid); B = px(out_(back), out_(front), out_(own_) * .30, core * size * 5.0)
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

def P(x, y, z, a, b, c, tilt=0.0, w=1.0, bend=0.0): return (x, y, z, a, b, c, tilt, w, bend)

def pile(seed, extra):
    """A thunderhead: a wide dark shelf with towers piling up behind it, taller on one side, trailing rain."""
    d = np.random.default_rng(seed); p = [P(0, -.15, .45, 2.2, 1.20, 1.0, 0, 1.1), P(-1.35, .55, .7, 1.1, .80, .8, 0, .8), P(1.05, 1.05, .8, 1.0, 1.10, .8, 0, .85), P(.75, 1.95, .95, .72, .75, .65, 0, .75), P(-.45, 1.25, .95, .80, .80, .7, 0, .7),
        P(0, .80, .1, .75, .55, .7, 0, .7), P(-2.35, -.45, .5, 1.05, .60, .75, 0, .95), P(2.4, -.40, .5, 1.05, .65, .75, 0, .95), P(-3.1, -.75, .6, .6, .32, .5, 0, .8), P(3.15, -.70, .6, .6, .36, .5, 0, .8),
        P(0, -1.05, .25, 2.7, .62, .85, 0, .95), P(0, -1.95, .35, 2.3, .80, .7, 0, .95)]
    for i in range(18):
        a = d.uniform(.10, np.pi - .10); r = d.uniform(.8, 1.05); p.append(P(np.cos(a) * 2.5 * r, np.sin(a) * 1.45 * r - .15 + .35 * max(0, np.cos(a)) * np.sin(a), d.uniform(-.1, .8), *(d.uniform(.34, .60),) * 3, 0, .55))
    return p + extra

def angry():
    brow = [P(s * .74, .72, -.55, .74, .32, .46, s * .42, .85) for s in (-1, 1)] + [P(0, .34, -.62, .30, .32, .36, 0, .60)]        # a heavy brow, low in the middle
    cheek = [P(s * 1.18, -.34, -.40, .50, .42, .42, 0, .55) for s in (-1, 1)] + [P(0, -1.16, -.35, 1.0, .30, .45, 0, .66), P(0, -.14, -.50, .42, .26, .36, 0, .45)]
    holes = [P(s * .72, .26, -.95, .58, .25, .66, s * .42, 1.45) for s in (-1, 1)] + [P(0, -.62, -.95, 1.04, .25, .70, 0, 1.45, -.20)]
    fire = [P(s * .72, .24, -.50, .47, .145, .13, s * .42, 1.0) for s in (-1, 1)] + [P(0, -.62, -.46, 1.02, .175, .12, 0, .62, -.20)]
    return pile(3, brow + cheek), holes, fire, .24

def smug():
    brow = [P(s * .74, .80, -.55, .72, .28, .46, s * -.10, .80) for s in (-1, 1)] + [P(0, .34, -.45, .30, .34, .36, 0, .42)]
    cheek = [P(s * 1.24, -.10, -.50, .44, .36, .40, 0, .62) for s in (-1, 1)] + [P(0, -1.28, -.30, 1.1, .26, .45, 0, .55), P(0, -.12, -.50, .42, .24, .36, 0, .45)]
    holes = [P(s * .72, .32, -.95, .54, .24, .66, s * .16, 1.45, -.38) for s in (-1, 1)] + [P(.04, -.80, -.95, 1.12, .27, .70, .07, 1.45, .34)]
    fire = [P(s * .72, .31, -.50, .43, .13, .13, s * .16, 1.0, -.38) for s in (-1, 1)] + [P(.04, -.80, -.46, 1.04, .15, .12, .07, .62, .34)]
    return pile(3, brow + cheek), holes, fire, .11

if __name__ == '__main__':
    only = sys.argv[1:]; scale = .5 if 'draft' in only else 1.0; only = [a for a in only if a != 'draft']; start = time.time()
    for name, mood in (('Angry', angry), ('Smug', smug)):
        if not only or name in only: bake(name, int(1344 * scale), int(1008 * scale), scale, (-3.8, -2.9, -1.5), (3.8, 2.8, 1.9), *mood(), face=.85, base=-1.35, veil=.62, wild=1.0)
    if not only or 'Front' in only: front(int(2048 * scale), int(512 * scale), scale)
    print('%.0f seconds' % (time.time() - start))
