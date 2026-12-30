"""Looks for holes and inside-out faces in the sculpted models: every surface must be closed."""
import os, struct, sys
import numpy as np
D = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Game', 'Assets', 'Resources', 'Models')
def load(name):
    b = open(os.path.join(D, name + '.bytes'), 'rb').read(); _, n, k = struct.unpack('<iii', b[:12])
    p = np.frombuffer(b, '<f4', n * 3, 12).reshape(-1, 3); m = np.frombuffer(b, np.int8, n * 3, 12 + n * 12).reshape(-1, 3) / 127
    return p, m, np.frombuffer(b, '<u2', k, len(b) - k * 2).reshape(-1, 3).astype(int)
bad = 0
for name in ('thief', 'cloud', 'fist'):
    p, m, t = load(name)
    e = np.sort(np.concatenate([t[:, [0, 1]], t[:, [1, 2]], t[:, [2, 0]]]), 1)
    _, c = np.unique(e, axis=0, return_counts=True)
    f = np.cross(p[t[:, 1]] - p[t[:, 0]], p[t[:, 2]] - p[t[:, 0]]); wrong = ((f * m[t].mean(1)).sum(1) < 0).mean()
    print('%-6s open edges %d, faces against their normals %.1f%%' % (name, (c % 2).sum(), wrong * 100))
    bad += (c % 2).sum() > 0 or wrong > 0.05
    if name == 'thief':
        for x, y in ((0, 1.15), (0.05, 1.2), (0, 1.3), (-0.08, 1.2)):
            a, b_, c_ = p[t[:, 0]], p[t[:, 1]], p[t[:, 2]]; q = np.array([x + 1e-4, y + 1e-4])
            s = lambda u, v: (v[:, 0] - u[:, 0]) * (q[1] - u[:, 1]) - (v[:, 1] - u[:, 1]) * (q[0] - u[:, 0])
            i, j, k = s(a, b_), s(b_, c_), s(c_, a); hit = ((i > 0) & (j > 0) & (k > 0)) | ((i < 0) & (j < 0) & (k < 0))
            print('   through', x, y, 'surfaces at z', np.sort(np.round((a[hit, 2] + b_[hit, 2] + c_[hit, 2]) / 3, 3)))
sys.exit(1 if bad else 0)
