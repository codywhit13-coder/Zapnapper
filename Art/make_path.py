"""Lays the road: worn, irregular stones between pale kerb lines that mark the three lanes. Everything is original.

Works out how high every point of the stone is and saves one picture that repeats every 10 metres:
  Path.png  red, green = how steeply it slopes sideways and along;  blue = tone of each stone;  alpha = height
Run: python Art/make_path.py      (needs numpy, scipy, PIL; a few seconds)
"""
import os
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter
from scipy.spatial import cKDTree

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Game', 'Assets', 'Resources', 'Clouds')
WIDE, LONG, PIXELS = 7.5, 10.0, 2048          # metres, metres, and pixels each way
dice = np.random.default_rng(8)

def noise(metres, seed):
    n = np.random.default_rng(seed).standard_normal((PIXELS, PIXELS)).astype(np.float32)
    n = gaussian_filter(n, (metres / LONG * PIXELS, metres / WIDE * PIXELS), mode='wrap'); return n / n.std()

z, x = np.meshgrid((np.arange(PIXELS) + .5) / PIXELS * LONG, (np.arange(PIXELS) + .5) / PIXELS * WIDE - WIDE / 2, indexing='ij')
wx = x + .012 * noise(.06, 1) + .0035 * noise(.016, 2); wz = z + .012 * noise(.06, 3) + .0035 * noise(.016, 4)       # no straight joints anywhere
gap = np.full(x.shape, 9.0, np.float32); tone = np.zeros_like(gap); tilt = np.zeros_like(gap); KERB = .13

# Three lanes of fitted stones.
for lane in (-1, 0, 1):
    left, right = lane * 2.5 - 1.25 + KERB, lane * 2.5 + 1.25 - KERB; across, along = 5, 21
    p = np.array([((i + .5 + .5 * (j % 2) - .25 + dice.uniform(-.30, .30)) * (right - left) / across + left, (j + .5 + dice.uniform(-.30, .30)) * LONG / along) for j in range(along) for i in range(across)])
    many = np.concatenate([p + (0, LONG * k) for k in (-1, 0, 1)]); who = np.tile(np.arange(len(p)), 3); tree = cKDTree(many)
    here = (wx > left) & (wx < right); q = np.stack([wx[here], wz[here]], -1); d, near = tree.query(q, k=7); a = many[near[:, 0]]
    g = np.full(len(q), 9.0)
    for k in range(1, 7):
        b = many[near[:, k]]; v = b - a; g = np.minimum(g, (((a + b) / 2 - q) * v).sum(1) / np.linalg.norm(v, axis=1))
    gap[here] = np.minimum(g, np.minimum(q[:, 0] - left, right - q[:, 0])); n = who[near[:, 0]]
    tone[here] = dice.uniform(.20, .70, len(p))[n]; lean = dice.normal(0, .035, (len(p), 2))[n]; tilt[here] = ((q - a) * lean).sum(1) + dice.uniform(-.010, .006, len(p))[n]

# Long kerb stones between and beside them.
for line in (-3.75, -1.25, 1.25, 3.75):
    ends = np.cumsum(dice.uniform(.55, .95, 14)); ends *= LONG / ends[-1]; starts = np.concatenate([[0], ends[:-1]])
    here = np.abs(wx - line) <= KERB; w = wz[here] % LONG; n = np.minimum(np.searchsorted(ends, w), 13)
    gap[here] = np.minimum(np.minimum(w - starts[n], ends[n] - w), KERB - np.abs(wx[here] - line)); tone[here] = dice.uniform(.84, .99, 14)[n]; tilt[here] = .006

joint = .012; edge = np.clip(gap - joint, 0, None)
top = 1 - np.exp(-edge / .022)                  # rounded shoulders, worn nearly flat in the middle
chip = np.clip(noise(.030, 5) - 1.15, 0, 1) * np.exp(-edge / .06)
high = .034 * top * (1 - .55 * chip) + tilt * top + .0005 * noise(.012, 6) * top + .0011 * noise(.050, 7) * top - .0010 * np.clip(noise(.006, 9) - 1.5, 0, 2) * top + .003 * noise(.02, 10) * (1 - top)
high = gaussian_filter(high, .8, mode='wrap')
sx = (np.roll(high, -1, 1) - np.roll(high, 1, 1)) / (2 * WIDE / PIXELS); sx[:, [0, -1]] = 0; sz = (np.roll(high, -1, 0) - np.roll(high, 1, 0)) / (2 * LONG / PIXELS)
tone = tone * (1 + .16 * noise(.05, 11) + .10 * noise(.010, 12)) * (.30 + .70 * top)
px = np.stack([sx * .5 + .5, sz * .5 + .5, tone, high / .055 + .15], -1)[::-1]
Image.fromarray((np.clip(px, 0, 1) * 255 + .5).astype(np.uint8), 'RGBA').save(os.path.join(OUT, 'Path.png'), optimize=True)
