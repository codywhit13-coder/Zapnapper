"""Draws the game's own lettering from strokes and saves it as a font file.
Run:  python Art/make_font.py      (needs the free fontTools package)
Every letter is a few lines drawn with a chisel-shaped pen, so changing one is easy."""
import math, os
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

R = 66                      # half the thickness of a line
T, M, B = 720 - R, 366, R   # middle of the line at the top, middle and bottom of a capital
X = 520 - R                 # top of a small letter
D = -190 + R                # bottom of a tail
SLANT = 0.13

def L(*p): return [(p[i], p[i + 1]) for i in range(0, len(p), 2)]
def A(cx, cy, rx, ry, a, b, n=10):
    return [(cx + rx * math.cos(math.radians(a + (b - a) * i / n)), cy + ry * math.sin(math.radians(a + (b - a) * i / n))) for i in range(n + 1)]
def dot(x, y): return [(x, y), (x, y + 1)]

G = {}
def g(ch, width, *strokes): G[ch] = (width, strokes)

l = R; mx = (X + B) / 2; ry = (X - B) / 2
g('A', 560, L(l, B, 280, T, 494, B), L(150, 235, 410, 235))
g('B', 500, L(l, B, l, T, 250, T) + A(250, 520, 150, T - 520, 90, -90) + L(l, 386), L(l, 386, 280, 386) + A(280, (386 + B) / 2, 160, (386 - B) / 2, 90, -90) + L(l, B))
g('C', 520, A(280, 360, 214, 294, 45, 315, 16))
g('D', 540, L(l, B, l, T, 230, T) + A(230, 360, 244, 294, 90, -90, 14) + L(l, B))
g('E', 460, L(394, T, l, T, l, B, 394, B), L(l, 370, 350, 370))
g('F', 440, L(384, T, l, T, l, B), L(l, 350, 340, 350))
g('G', 550, A(280, 360, 214, 294, 48, 360, 18), L(494, 360, 310, 350))
g('H', 540, L(l, B, l, T), L(474, B, 474, T), L(l, 366, 474, 366))
g('I', 200, L(100, B, 100, T))
g('J', 420, L(354, T, 354, 220) + A(210, 210, 144, 144, 0, -170))
g('K', 520, L(l, B, l, T), L(440, T, l + 20, 330), L(190, 420, 454, B))
g('L', 430, L(l, T, l, B, 370, B))
g('M', 660, L(l, B, l, T, 330, 300, 594, T, 594, B))
g('N', 560, L(l, B, l, T, 494, B, 494, T))
g('O', 580, A(290, 360, 224, 294, 0, 360, 24))
g('P', 490, L(l, B, l, T, 250, T) + A(250, 495, 174, T - 495, 90, -90) + L(l, 336))
g('Q', 580, A(290, 360, 224, 294, 0, 360, 24), L(350, 210, 510, 40))
g('R', 510, L(l, B, l, T, 250, T) + A(250, 505, 170, T - 505, 90, -90) + L(l, 356), L(250, 356, 444, B))
g('S', 480, A(245, 510, 170, 144, 40, 250, 12) + A(235, 210, 179, 144, 70, -140, 12))
g('T', 500, L(56, T, 444, T), L(250, T, 250, B))
g('U', 540, L(l, T, l, 280) + A(270, 270, 204, 204, 180, 360, 14) + L(474, T))
g('V', 550, L(l, T, 275, B, 484, T))
g('W', 740, L(l, T, 215, B, 370, 480, 525, B, 674, T))
g('X', 530, L(l, T, 464, B), L(464, T, l, B))
g('Y', 520, L(l, T, 260, 350, 454, T), L(260, 350, 260, B))
g('Z', 500, L(66, T, 430, T, 70, B, 434, B))

g('a', 470, A(225, mx, 160, ry, 0, 360, 18), L(400, X, 400, B))
g('b', 480, L(l, T, l, B), A(250, mx, 164, ry, 0, 360, 18))
g('c', 420, A(230, mx, 164, ry, 48, 312, 14))
g('d', 480, L(412, T, 412, B), A(230, mx, 164, ry, 0, 360, 18))
g('e', 450, L(66, mx, 386, mx) + A(226, mx, 160, ry, 0, 312, 16))
g('f', 340, A(270, T - 120, 110, 120, 60, 180, 8) + L(160, B), L(60, X - 10, 290, X - 10))
g('g', 480, A(230, mx, 164, ry, 0, 360, 18), L(412, X, 412, D + 120) + A(250, D + 120, 162, 120, 0, -140, 10))
g('h', 460, L(l, T, l, B), L(l, X - 170) + A(230, X - 160, 164, 160, 180, 0, 12) + L(394, B))
g('i', 190, L(95, X, 95, B), dot(95, T))
g('j', 210, L(115, X, 115, D + 110) + A(30, D + 110, 85, 110, 0, -90, 6), dot(115, T))
g('k', 430, L(l, T, l, B), L(350, X, 100, 230), L(180, 290, 368, B))
g('l', 220, L(90, T, 90, B + 60) + A(150, B + 60, 60, 60, 180, 280, 6))
g('m', 690, L(l, X, l, B), L(l, X - 140) + A(205, X - 135, 139, 135, 180, 0, 10) + L(344, B), L(344, X - 140) + A(484, X - 135, 140, 135, 180, 0, 10) + L(624, B))
g('n', 460, L(l, X, l, B), L(l, X - 170) + A(230, X - 160, 164, 160, 180, 0, 12) + L(394, B))
g('o', 470, A(235, mx, 169, ry, 0, 360, 20))
g('p', 480, L(l, X, l, D), A(250, mx, 164, ry, 0, 360, 18))
g('q', 480, L(412, X, 412, D), A(230, mx, 164, ry, 0, 360, 18))
g('r', 340, L(l, X, l, B), L(l, X - 170) + A(220, X - 155, 154, 155, 180, 75, 8))
g('s', 400, A(205, 352, 130, 102, 35, 250, 10) + A(195, 162, 133, 97, 70, -145, 10))
g('t', 350, L(150, T - 40, 150, B + 90) + A(240, B + 90, 90, 90, 180, 290, 8), L(56, X, 294, X))
g('u', 460, L(l, X, l, B + 160) + A(230, B + 160, 164, 160, 180, 360, 12), L(394, X, 394, B))
g('v', 450, L(l, X, 225, B, 384, X))
g('w', 640, L(l, X, 190, B, 320, 370, 450, B, 574, X))
g('x', 430, L(l, X, 364, B), L(364, X, l, B))
g('y', 450, L(l, X, 235, B + 20), L(390, X, 160, D))
g('z', 410, L(66, X, 340, X, 70, B, 344, B))

g('0', 540, A(270, 360, 204, 294, 0, 360, 24))
g('1', 340, L(76, 540, 210, T, 210, B))
g('2', 490, A(240, 480, 170, 174, 160, -25, 12) + L(70, B, 424, B))
g('3', 490, A(225, 515, 165, 139, 140, -80, 10), A(230, 225, 190, 159, 85, -145, 12))
g('4', 520, L(330, B, 330, T, 66, 220, 450, 220))
g('5', 490, L(400, T, 110, T, 90, 400) + A(230, 250, 190, 184, 125, -145, 14))
g('6', 510, L(350, T, 110, 340), A(255, 250, 184, 184, 0, 360, 20))
g('7', 460, L(60, T, 400, T, 170, B))
g('8', 510, A(255, 520, 150, 134, 0, 360, 18), A(255, 220, 189, 154, 0, 360, 20))
g('9', 510, A(255, 470, 184, 184, 0, 360, 20), L(400, 380, 180, B))
g('.', 190, dot(95, B)); g(',', 200, L(105, B, 70, -60)); g('!', 200, L(100, T, 100, 270), dot(100, B))
g('?', 440, A(215, 510, 155, 144, 160, -60, 10) + L(215, 300, 215, 270), dot(215, B))
g("'", 180, L(90, T, 80, 540)); g('"', 300, L(90, T, 80, 540), L(215, T, 205, 540))
g(':', 190, dot(95, B + 20), dot(95, X - 10)); g('-', 340, L(80, 300, 260, 300)); g('+', 460, L(66, 330, 394, 330), L(230, 166, 230, 494))
g('/', 420, L(70, 0, 350, T)); g('(', 260, A(300, 340, 200, 400, 130, 230, 10)); g(')', 260, A(-40, 340, 200, 400, 50, -50, 10))
g('%', 700, A(180, 530, 100, 110, 0, 360, 14), A(520, 180, 100, 110, 0, 360, 14), L(500, T, 200, B))
g('&', 560, L(480, B, 160, 480) + A(245, 550, 100, 104, 200, -20, 10) + L(110, 300) + A(230, 210, 160, 145, 150, 360, 12))
g('=', 440, L(66, 400, 374, 400), L(66, 220, 374, 220)); g('*', 380, L(190, T, 190, 420), L(80, 600, 300, 470), L(300, 600, 80, 470))
g(' ', 250)

# The pen is a chisel: a flat, tilted tip, so uprights are heavy, cross-strokes lighter and every end is cut sharp.
TILT = math.radians(24)
TIP = [(x * math.cos(TILT) - y * math.sin(TILT), x * math.sin(TILT) + y * math.cos(TILT)) for x, y in ((-62, -30), (62, -30), (62, 30), (-62, 30))]

def around(points):
    """The tightest outline around some points, clockwise."""
    points = sorted(set(points)); half = []
    for run in (points, points[::-1]):
        out = []
        for q in run:
            while len(out) > 1 and (out[-1][0] - out[-2][0]) * (q[1] - out[-2][1]) - (out[-1][1] - out[-2][1]) * (q[0] - out[-2][0]) >= 0: out.pop()
            out.append(q)
        half += out[:-1]
    return half

def cut(pen, a, b):
    """The chisel drawn from a to b. Always outlined in the same direction, so overlaps stay solid."""
    pts = around([(x + dx, y + dy) for x, y in (a, b) for dx, dy in TIP])
    pts = [(round(x + y * SLANT), round(y)) for x, y in pts]
    pen.moveTo(pts[0]); [pen.lineTo(q) for q in pts[1:]]; pen.closePath()

names, cmap, glyphs, metrics = ['.notdef'], {}, {}, {}
pen = TTGlyphPen(None); glyphs['.notdef'] = pen.glyph(); metrics['.notdef'] = (400, 0)
for ch, (width, strokes) in G.items():
    name = 'u%04X' % ord(ch); names.append(name); cmap[ord(ch)] = name
    pen = TTGlyphPen(None)
    for s in strokes:
        for a, b in zip(s, s[1:]): cut(pen, a, b)
    glyphs[name] = pen.glyph(); metrics[name] = (width + 32, 0)
fb = FontBuilder(1000, isTTF=True)
fb.setupGlyphOrder(names); fb.setupCharacterMap(cmap); fb.setupGlyf(glyphs)
fb.setupHorizontalMetrics({n: (w, fb.font['glyf'][n].xMin if hasattr(fb.font['glyf'][n], 'xMin') else 0) for n, (w, _) in metrics.items()})
fb.setupHorizontalHeader(ascent=860, descent=-240)
fb.setupNameTable({'familyName': 'Runner Chisel', 'styleName': 'Regular'})
fb.setupOS2(sTypoAscender=860, sTypoDescender=-240, usWinAscent=860, usWinDescent=240); fb.setupPost()
fb.font['head'].created = fb.font['head'].modified = 3880000000; fb.font.recalcTimestamp = False
out = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'Game', 'Assets', 'Resources', 'RunnerRound.ttf')
fb.save(out); print(len(G), 'characters,', os.path.getsize(out), 'bytes')
