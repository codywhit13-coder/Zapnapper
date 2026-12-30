"""Draws the app icon: the storm cloud, computed as real vapour, and a solid gold bolt in place of its mouth.

  storm  the angry cloud and its bolt, violet (this is the one in the game: Game/Assets/Icon/AppIcon.png)
  night  the same in blue
Everything is original. Run: python Art/make_icon.py [draft] [bake] [quick] [names] [out=folder]     (needs numpy, scipy, numba, PIL)
"""
import os, sys, time
import numpy as np
from math import sqrt, exp, sin, cos, atan2, pi
from numba import njit, prange
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates

HERE = os.path.dirname(os.path.abspath(__file__)); GAME = os.path.join(HERE, '..', 'Game', 'Assets')
F = dict(fastmath=True, cache=True)

@njit(inline='always', **F)
def mix(a, b, t): return a + (b - a) * t
@njit(inline='always', **F)
def step(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a))); return t * t * (3 - 2 * t)
@njit(inline='always', **F)
def join(a, b, k):
    h = max(k - abs(a - b), 0.0) / k; return min(a, b) - h * h * k * .25

# The bolt: one bold zigzag, as on a warning sign but leaning forward.
BOLT = np.array([(.02, 1.68), (1.04, 1.68), (.48, .50), (1.08, .50), (-.56, -1.80), (-.14, -.26), (-.86, -.26)], np.float64)
@njit(**F)
def zigzag(p, x, y):
    d = 1e9; s = 1.0; n = len(p); j = n - 1
    for i in range(n):
        ex, ey, wx, wy = p[j, 0] - p[i, 0], p[j, 1] - p[i, 1], x - p[i, 0], y - p[i, 1]
        t = min(1., max(0., (wx * ex + wy * ey) / (ex * ex + ey * ey))); d = min(d, (wx - ex * t) ** 2 + (wy - ey * t) ** 2)
        a, b, c = y >= p[i, 1], y < p[j, 1], ex * wy > ey * wx
        if (a and b and c) or (not a and not b and not c): s = -s
        j = i
    return s * sqrt(d)

@njit(inline='always', **F)
def solid_bolt(bolt, x, y, z):
    """The zigzag cut from thick metal, with a broad bevel like a jewel."""
    p = zigzag(bolt, x, y) + .03; q = max(p, abs(z) - .15); r = (p + abs(z) * 1.0 - .055) * .7071
    return join(-join(-q, -r, .02), 9., .01) - .025

@njit(**F)
def scene(x, y, z, bolt):
    c, n = cos(-.10), sin(-.10); a, b = cos(.28), sin(.28); x += .27; x, z = a * x + b * z, -b * x + a * z       # turned a little, so that its thickness shows
    return solid_bolt(bolt, c * x + n * y, -n * x + c * y, z) * .85

@njit(parallel=True, **F)
def photograph(size, eye, wide, look_y, bolt, lamps, colours, paint):
    """rgb, how solid, and the light things give off themselves. eye: distance in front; wide: half the width seen."""
    rgb = np.zeros((size, size, 3), np.float64); solid = np.zeros((size, size)); own = np.zeros((size, size, 3))
    for j in prange(size):
        for i in range(size):
            u, v = ((i + .5) / size * 2 - 1) * wide, (1 - (j + .5) / size * 2) * wide
            dx, dy, dz = u, v, eye; l = sqrt(dx * dx + dy * dy + dz * dz); dx /= l; dy /= l; dz /= l
            t = eye - 3.2; hit = False
            for _ in range(170):
                x, y, z = dx * t, look_y + dy * t, -eye + dz * t; d = scene(x, y, z, bolt)
                if d < .0006 * t: hit = True; break
                t += d
                if t > eye + 4: break
            if not hit: continue
            e = .0025
            a = scene(x + e, y - e, z - e, bolt); b = scene(x - e, y - e, z + e, bolt); c = scene(x - e, y + e, z - e, bolt); q = scene(x + e, y + e, z + e, bolt)
            nx, ny, nz = a - b - c + q, -a - b + c + q, -a + b - c + q; l = sqrt(nx * nx + ny * ny + nz * nz) + 1e-9; nx /= l; ny /= l; nz /= l
            shade = 0.; w = 1.
            for k in range(1, 6):
                h = .055 * k * k ** .5; shade += (h - scene(x + nx * h, y + ny * h, z + nz * h, bolt)) * w; w *= .62
            shade = min(1., max(0., 1 - 1.5 * shade)); face = max(0., -(nx * dx + ny * dy + nz * dz))
            pr, pg, pb, gloss, glow, hard = paint
            r = g = bb = 0.
            for k in range(len(lamps)):
                L = lamps[k]
                if L[3] > 0: lx, ly, lz = L[0] - x, L[1] - y, L[2] - z; far = sqrt(lx * lx + ly * ly + lz * lz); fall = L[3] / (L[3] + far * far)
                else: lx, ly, lz = L[0], L[1], L[2]; far = sqrt(lx * lx + ly * ly + lz * lz); fall = 1.; 
                lx /= far; ly /= far; lz /= far; end = far - .3 if L[3] > 0 else 5.
                dot = nx * lx + ny * ly + nz * lz; soft = max(0., (dot + .25) / 1.25)
                hx, hy, hz = lx - dx, ly - dy, lz - dz; l = sqrt(hx * hx + hy * hy + hz * hz); spec = max(0., (nx * hx + ny * hy + nz * hz) / l) ** hard * gloss
                sh = 1.
                if L[4] > 0 and dot > -.2:
                    s = .05
                    for _ in range(40):
                        d = scene(x + nx * .02 + lx * s, y + ny * .02 + ly * s, z + nz * .02 + lz * s, bolt)
                        sh = min(sh, max(0., L[4] * d / s))
                        s += min(.25, max(.02, d))
                        if s > end or sh < .01: break
                f = fall * sh
                r += colours[k, 0] * f * (soft * pr + spec); g += colours[k, 1] * f * (soft * pg + spec); bb += colours[k, 2] * f * (soft * pb + spec)
            up = .5 + .5 * ny; A = shade
            r += pr * mix(.10, .22, up) * A; g += pg * mix(.08, .26, up) * A; bb += pb * mix(.24, .62, up) * A
            rim = (1 - face) ** 3.2 * A; r += rim * .05; g += rim * .10; bb += rim * .30
            # white-hot on the flat, deep gold round the edge
            flat = step(.80, .97, face); lift = step(-1.6, 1.5, y); flat = flat * .75 + .25 * step(-.1, .75, ny * .7 - nx * .7)
            own[j, i, 0] += glow * mix(.80, 1.55, flat); own[j, i, 1] += glow * mix(.17, mix(.44, 1.06, lift), flat); own[j, i, 2] += glow * mix(.002, mix(.002, .09, lift), flat)
            r *= .25; g *= .25; bb *= .1
            rgb[j, i, 0] = r; rgb[j, i, 1] = g; rgb[j, i, 2] = bb; solid[j, i] = 1.
    return rgb, solid, own

def take(a, size, cx, cy, wide):
    """A square cut out of a picture, centre and width as a share of the picture's width, smoothly enlarged."""
    h, w = a.shape[:2]; g = (np.arange(size) + .5) / size - .5; X = (cx + g * wide) * w - .5; Y = cy * h + g * wide * w - .5
    yy, xx = np.meshgrid(Y, X, indexing='ij'); return np.stack([map_coordinates(a[..., k], [yy, xx], order=3, mode='constant', prefilter=True) for k in range(a.shape[2])], -1).clip(0, 1)

def grid(size):
    g = (np.arange(size) + .5) / size * 2 - 1; return np.meshgrid(g, -g)      # x right, y up, -1 to 1

def col(*c): return np.array(c, np.float64)

def sky(size, centre, near, mid, edge, spread=1.0, rays=0.0):
    x, y = grid(size); r = np.hypot(x - centre[0], y - centre[1]) / spread; t = np.clip(r, 0, 2)[..., None]
    c = np.where(t < .7, near + (mid - near) * (t / .7), mid + (edge - mid) * np.clip((t - .7) / .9, 0, 1))
    if rays:
        a = np.arctan2(y - centre[1], x - centre[0]); w = (np.sin(a * 9 + .6) * .5 + .5) ** 2 * .6 + (np.sin(a * 5 - 1.1) * .5 + .5) ** 2 * .4
        c = c * (1 + rays * (w * np.exp(-r * .9))[..., None])
    return c

def vapour(a, b, right, left, top, back, front, own, core):
    """The game's own cloud, lit by hand."""
    c = a[..., :1] * right + a[..., 1:2] * left + a[..., 2:3] * top + b[..., :1] * back + b[..., 1:2] * front + b[..., 2:3] * own
    f = b[..., 3:] * core; c = c + np.where(f < 1, col(.05, .35, 1.5) + (col(1.7, 2.3, 2.7) - col(.05, .35, 1.5)) * np.clip(f, 0, 1), col(1.7, 2.3, 2.7)) * np.minimum(f, 1.2)
    return c, a[..., 3:]

def finish(c, glow, size, much=1.0):
    """Light spills over bright edges, then the whole is brought into range as film would."""
    k = size / 1024; bloom = sum(w * np.stack([gaussian_filter(glow[..., i], s * k) for i in range(3)], -1) for s, w in ((7, .35), (26, .30), (80, .30)))
    c = np.maximum(c + bloom * much, 0); x, y = grid(size); c *= (1 - .16 * np.clip(np.hypot(x, y) - .75, 0, 1))[..., None]
    e = c * .85; c = np.clip(e * (2.51 * e + .03) / (e * (2.43 * e + .59) + .14), 0, 1)
    grey = c.mean(-1, keepdims=True); c = np.clip(grey + (c - grey) * 1.10, 0, 1)
    return c ** (1 / 2.2)

PAINT = np.array([1.0, .62, .06, .5, 1.0, 40])       # gold: red, green, blue, gloss, glow, how tight the shine

def storm_cloud():
    """The cloud, computed afresh for the icon: compact, with a heavier brow and bigger eyes, and no mouth."""
    import make_clouds as m
    keep = os.path.join(HERE, '..', 'Tests', 'build', 'icon', 'bake'); m.OUT = keep
    if not os.path.exists(os.path.join(keep, 'IconB.png')) or 'bake' in sys.argv:
        if 'bake' in sys.argv: sys.argv.remove('bake')
        P = m.P; d = np.random.default_rng(8)
        p = [P(0, .10, .45, 1.75, 1.10, 1.0, 0, 1.1), P(-1.12, .92, .45, .84, .80, .8, 0, 1.0), P(.22, 1.42, .5, 1.02, .98, .85, 0, 1.05), P(1.42, .72, .45, .80, .76, .8, 0, 1.0),
             P(-.50, 1.0, -.12, .80, .55, .62, 0, .75), P(.45, 1.15, -.15, .85, .62, .62, 0, .85),
             P(-1.90, -.05, .3, .82, .70, .75, 0, 1.0), P(1.98, -.12, .3, .80, .66, .75, 0, 1.0), P(-.85, -.62, .1, .95, .52, .75, 0, .95), P(.85, -.64, .1, .95, .52, .75, 0, .95)]
        for x, y, r in ((-2.35, .10, .55), (-1.35, 1.42, .52), (-.95, 1.55, .42), (-.10, 2.10, .55), (.62, 2.08, .52), (1.70, 1.18, .48), (2.42, .05, .52), (-2.05, -.55, .52), (2.10, -.60, .50)): p.append(P(x, y, d.uniform(.0, .4), r, r, r, 0, .62))
        p += [P(s * .86, .82, -.62, .84, .34, .50, s * .46, .95) for s in (-1, 1)] + [P(0, .47, -.55, .30, .20, .34, 0, .45)] + [P(s * 1.15, -.62, -.45, .62, .42, .46, 0, .62) for s in (-1, 1)]
        holes = [P(s * .84, .22, -1.0, .74, .33, .72, s * .46, 1.5) for s in (-1, 1)] + [P(9, 9, 9, .1, .1, .1)]
        fire = [P(s * .84, .20, -.52, .62, .205, .14, s * .46, 1.0) for s in (-1, 1)] + [P(9, 9, 9, .1, .1, .1)]
        k = .5 if 'quick' in sys.argv else 1.0; m.bake('Icon', int(960 * k), int(864 * k), k, (-2.9, -2.1, -1.5), (2.9, 3.12, 1.9), p, holes, fire, 0., face=1.0, base=-1.12, veil=.15)
    return [np.asarray(Image.open(os.path.join(keep, 'Icon%s.png' % k)).convert('RGBA')).astype(np.float32) / 255 for k in 'AB']

def make_storm(size, look):
    a, b = (take(k, size, .5, .520, .90) for k in storm_cloud()); x, y = grid(size)
    a[..., :3] = a[..., :3] ** 1.9; b[..., :2] = b[..., :2] ** 1.6      # deeper creases
    back = sky(size, (0, .12), look['near'], look['mid'], look['edge'], 1.1, .45)
    c, s = vapour(a, b, look['right'], look['left'], look['top'], look['behind'], look['front'], look['own'], .0)
    # The eyes, drawn sharp: flat on top under the brow, round below, white-hot inside a blue edge.
    e = np.abs(x) - .350; f = y + .055; X = (e * cos(.50) + f * sin(.50)) / .190; Y = -e * sin(.50) + f * cos(.50)
    into = np.minimum(.036 * (1 - np.abs(X) ** 2.6) - Y, Y + .078 * (1 - np.abs(X) ** 1.9)); into = np.where(np.abs(X) < 1, into, -1)
    on = np.clip(into / .004, 0, 1)[..., None]; hot = np.clip((into - .004) / .016, 0, 1)[..., None]; eyes = (col(.02, .55, 2.6) + (col(2.0, 2.6, 3.0) - col(.02, .55, 2.6)) * hot) * on
    round_ = gaussian_filter(on[..., 0], size * .022)[..., None] + gaussian_filter(on[..., 0], size * .06)[..., None]; c = c * (1 - on) + eyes + round_ * col(.0, .20, 1.0) * .75
    # The bolt lights the underside gold.
    near = np.exp(-((x / .55) ** 2 + ((y + .60) / .30) ** 2))[..., None]; c = c + (b[..., 1:2] * .55 + a[..., :1] * .25) * near * col(2.2, .72, .06)
    whole = back * (1 - s) + c * s
    lamps = np.array([(-.9, 1.4, -1.6, 0, 0)], np.float64)
    g, solid, own = photograph(size, 9.0, 4.15, 2.16, BOLT, lamps, np.array([(1.6, 1.3, .8)], np.float64), PAINT)
    dark = gaussian_filter(np.roll(solid, (int(size * .014), int(size * .008)), (0, 1)), size * .018)[..., None]      # its shadow on the cloud
    return whole * (1 - .70 * dark * s), g, solid, own, col(.15, .7, 1.9) * on

LOOKS = {
    'storm': dict(near=col(.50, .10, .95), mid=col(.13, .03, .50), edge=col(.014, .008, .10), right=col(1.05, .20, 1.25), left=col(.02, .20, 1.10), top=col(.34, .36, 1.15), behind=col(.10, .06, .35), front=col(.07, .05, .30), own=col(.02, .30, 1.60)),
    'night': dict(near=col(.04, .42, 1.05), mid=col(.012, .10, .48), edge=col(.004, .012, .09), right=col(.30, .62, 1.30), left=col(.02, .16, .70), top=col(.20, .36, .85), behind=col(.05, .10, .35), front=col(.03, .08, .30), own=col(.02, .30, 1.60)),
}

def make(name, size, more):
    big = size * more; back, c, solid, own, extra = make_storm(big, LOOKS[name])
    s = solid[..., None]; light = own * s + extra * (1 - s); whole = back * (1 - s) + (c + own) * s
    small = lambda a: a.reshape(size, more, size, more, -1).mean((1, 3))
    whole = small(np.minimum(whole, 3.2)); light = small(np.minimum(light, 3.0))      # bright parts are held first, for clean edges
    return Image.fromarray((finish(whole, light, size, .7) * 255 + .5).astype(np.uint8), 'RGB')

IDEAS = ['storm', 'night']
if __name__ == '__main__':
    args = sys.argv[1:]; out = next((a[4:] for a in args if a.startswith('out=')), os.path.join(HERE, '..', 'Tests', 'build', 'icon')); os.makedirs(out, exist_ok=True)
    names = [a for a in args if a in IDEAS] or IDEAS; size, more = (512, 1) if 'draft' in args else (1024, 3)
    for n in names:
        t = time.time(); make(n, size, more).save(os.path.join(out, n + '.png')); print('%s %.0f s' % (n, time.time() - t))
