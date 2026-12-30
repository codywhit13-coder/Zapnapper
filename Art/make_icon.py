"""Draws the app icon: the storm cloud, computed as real vapour, and lightning breaking out of it.

  night  blue (this is the one in the game: Game/Assets/Icon/AppIcon.png)
  storm  the same in violet        warm  violet, with golden lightning
Everything is original. Run: python Art/make_icon.py [draft] [bake] [quick] [names] [out=folder]     (needs numpy, scipy, numba, PIL)
"""
import os, sys, time
import numpy as np
from math import sqrt, sin, cos
from numba import njit, prange
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates

HERE = os.path.dirname(os.path.abspath(__file__)); GAME = os.path.join(HERE, '..', 'Game', 'Assets')
F = dict(fastmath=True, cache=True)

def strike(seed=4):
    """The lightning: a bold crooked channel that splits as it falls. Pieces: x y x y, thickness at each end, how far along."""
    d = np.random.default_rng(seed); out = []
    def way(points, thick, thin, rough, start, end):
        p = np.array(points, np.float64)
        for _ in range(3):       # every piece breaks in two, a little off the line
            a, b = p[:-1], p[1:]; side = np.stack([a[:, 1] - b[:, 1], b[:, 0] - a[:, 0]], 1); m = a + (b - a) * d.uniform(.38, .62, (len(a), 1)) + side * d.uniform(-rough, rough, (len(a), 1))
            q = np.empty((len(a) * 2 + 1, 2)); q[::2] = p; q[1::2] = m; p = q
        n = len(p) - 1
        for i in range(n):
            s, e = i / n, (i + 1) / n; out.append((*p[i], *p[i + 1], thick + (thin - thick) * s, thick + (thin - thick) * e, start + (end - start) * s, start + (end - start) * e))
    way([(.09, -.10), (-.10, -.40), (.09, -.45), (-.11, -.76), (.06, -.80), (-.05, -1.08)], .047, .026, .055, 0, 1)
    way([(.09, -.45), (.23, -.60), (.25, -.72), (.37, -.86)], .013, .003, .15, .45, 1)
    way([(-.11, -.76), (-.24, -.82), (-.31, -.96)], .012, .003, .15, .8, 1)
    return np.array(out)

@njit(parallel=True, **F)
def trace(size, pieces):
    """For every point: how far inside the channel it is (in widths), how near its light, and how far along."""
    core = np.zeros((size, size)); near = np.zeros((size, size)); along = np.zeros((size, size))
    for j in prange(size):
        y = 1 - (j + .5) / size * 2
        for i in range(size):
            x = (i + .5) / size * 2 - 1; best = -9.; light = 0.
            for p in pieces:
                ex, ey = p[2] - p[0], p[3] - p[1]; l2 = ex * ex + ey * ey; t = min(1., max(0., ((x - p[0]) * ex + (y - p[1]) * ey) / l2))
                r = sqrt((x - p[0] - ex * t) ** 2 + (y - p[1] - ey * t) ** 2); w = p[4] + (p[5] - p[4]) * t; into = w - r
                if into > best: best = into; along[j, i] = p[6] + (p[7] - p[6]) * t
                light += sqrt(l2) * w / (.0035 + r * r)
            core[j, i] = best; near[j, i] = light
    return core, near, along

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
    grey = c.mean(-1, keepdims=True); c = grey + (c - grey) * 1.10; c = np.clip(.5 * (c + np.sqrt(c * c + .0003)), 0, 1)      # a soft floor, or the glow gets an edge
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
    a, b = (take(k, size, .5, .555, .90) for k in storm_cloud()); x, y = grid(size); ramp = lambda p, q, v: np.clip((v - p) / (q - p), 0, 1) ** 2 * (3 - 2 * np.clip((v - p) / (q - p), 0, 1))
    raw = b.copy(); a[..., :3] = a[..., :3] ** 1.9; b[..., :2] = b[..., :2] ** 1.6      # deeper creases
    back = sky(size, (0, .12), look['near'], look['mid'], look['edge'], 1.1, .15)
    c, s = vapour(a, b, look['right'], look['left'], look['top'], look['behind'], look['front'], look['own'], .0)
    # The eyes, drawn sharp: flat on top under the brow, round below, white-hot inside a blue edge.
    e = np.abs(x) - .350; f = y - .015; X = (e * cos(.50) + f * sin(.50)) / .190; Y = -e * sin(.50) + f * cos(.50)
    into = np.minimum(.036 * (1 - np.abs(X) ** 2.6) - Y, Y + .078 * (1 - np.abs(X) ** 1.9)); into = np.where(np.abs(X) < 1, into, -1)
    on = np.clip(into / .004, 0, 1)[..., None]; hot = np.clip((into - .004) / .016, 0, 1)[..., None]; eyes = (col(.02, .55, 2.6) + (col(2.0, 2.6, 3.0) - col(.02, .55, 2.6)) * hot) * on
    round_ = gaussian_filter(on[..., 0], size * .022)[..., None] + gaussian_filter(on[..., 0], size * .06)[..., None]; c = c * (1 - on) + eyes + round_ * col(.0, .20, 1.0) * .75
    # Lightning breaks out of the vapour under the eyes. Up there it is only a glow; lower down it is bare.
    core, near, along = (k[..., None] for k in trace(size, strike()))
    puff = raw[..., 1:2]; out = ramp(.10, .36, along + (puff - .45) * .35); seen_ = out * s + (1 - s)
    c = c + near * (.25 * raw[..., :1] + .9 * puff ** 1.5 + .25 * b[..., 2:3]) * look['spark'] * look['lit']         # it lights the cloud it comes from
    whole = back * (1 - s) + c * s + near * look['spark'] * .010 * (1 - s)
    body = np.clip(core / .0035, 0, 1); white = np.clip(core / .010, 0, 1) ** .8; edge = np.exp(np.minimum(core, 0) / .012)
    bolt = (look['spark'] * 1.5 * edge * (1 - body) + (look['spark'] * 2.2 + (look['hot'] - look['spark'] * 2.2) * white) * body) * seen_
    return whole * (1 - body * seen_) + bolt, bolt * body + col(.15, .7, 1.9) * on * s * (1 - body)

LOOKS = {
    'storm': dict(near=col(.50, .10, .95), mid=col(.13, .03, .50), edge=col(.014, .008, .10), right=col(1.05, .20, 1.25), left=col(.02, .20, 1.10), top=col(.34, .36, 1.15), behind=col(.10, .06, .35), front=col(.07, .05, .30), own=col(.02, .30, 1.60), spark=col(.30, .62, 1.9), hot=col(2.6, 2.9, 3.2), lit=.034),
    'night': dict(near=col(.04, .42, 1.05), mid=col(.012, .10, .48), edge=col(.004, .012, .09), right=col(.30, .62, 1.30), left=col(.02, .16, .70), top=col(.20, .36, .85), behind=col(.05, .10, .35), front=col(.03, .08, .30), own=col(.02, .30, 1.60), spark=col(.30, .62, 1.9), hot=col(2.6, 2.9, 3.2), lit=.034),
    'warm': dict(near=col(.50, .10, .95), mid=col(.13, .03, .50), edge=col(.014, .008, .10), right=col(1.05, .20, 1.25), left=col(.02, .20, 1.10), top=col(.34, .36, 1.15), behind=col(.10, .06, .35), front=col(.07, .05, .30), own=col(.02, .30, 1.60), spark=col(1.9, .85, .12), hot=col(3.2, 2.9, 1.9), lit=.034),
}

def make(name, size, more):
    whole, light = make_storm(size * more, LOOKS[name]); small = lambda a: a.reshape(size, more, size, more, -1).mean((1, 3))
    whole = small(np.minimum(whole, 3.2)); light = small(np.minimum(light, 3.0))      # bright parts are held first, for clean edges
    return Image.fromarray((finish(whole, light, size, .8) * 255 + .5).astype(np.uint8), 'RGB')

IDEAS = ['storm', 'night', 'warm']
if __name__ == '__main__':
    args = sys.argv[1:]; out = next((a[4:] for a in args if a.startswith('out=')), os.path.join(HERE, '..', 'Tests', 'build', 'icon')); os.makedirs(out, exist_ok=True)
    names = [a for a in args if a in IDEAS] or IDEAS; size, more = (512, 1) if 'draft' in args else (1024, 3)
    for n in names:
        t = time.time(); make(n, size, more).save(os.path.join(out, n + '.png')); print('%s %.0f s' % (n, time.time() - t))
