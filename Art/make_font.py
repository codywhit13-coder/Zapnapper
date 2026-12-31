"""Makes the game's two fonts from the free ones in Art/fonts.
Run:  python Art/make_font.py      (needs the free fontTools package)

ZapnapperStorm.ttf   big lettering: numbers, headers and buttons. Made from Anton, whose licence allows changes
                     but keeps the name "Anton" for the original, so the changed font carries its own name.
Inter-SemiBold.ttf   small text: only the letters the game can need, with nothing redrawn.

In both, every digit takes the same width, so a counter never jitters while it runs."""
import os
from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.pens.transformPen import TransformPen

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, '..', 'Game', 'Assets', 'Resources', 'Fonts')
LETTERS = list(range(0x20, 0x7F)) + list(range(0xA0, 0x180)) + [0x2013, 0x2014, 0x2018, 0x2019, 0x201C, 0x201D, 0x2022, 0x2026]
SPACING = 36        # a little air between the heavy letters, in font units (2048 = the size of the letters)
AIR = 170           # above the capitals and below the line. Equal, so capitals sit in the middle of a button


def keep(font, features):
    options = subset.Options()
    options.layout_features = features
    options.hinting = False
    options.name_IDs = ['*']
    options.notdef_outline = True
    cut = subset.Subsetter(options)
    cut.populate(unicodes=LETTERS)
    cut.subset(font)


def shift(font, name, by):
    glyphs = font.getGlyphSet()
    pen = TTGlyphPen(glyphs)
    glyphs[name].draw(TransformPen(pen, (1, 0, 0, 1, by, 0)))
    font['glyf'][name] = pen.glyph()


def equal_digits(font):
    names, widths = font.getBestCmap(), font['hmtx']
    wide = max(widths[names[ord(d)]][0] for d in '0123456789')
    for d in '0123456789':
        name = names[ord(d)]
        by = (wide - widths[name][0]) // 2
        if by:
            shift(font, name, by)
        glyph = font['glyf'][name]
        glyph.recalcBounds(font['glyf'])
        widths[name] = (wide, glyph.xMin)


def heights(font, up, down):
    font['hhea'].ascent, font['hhea'].descent, font['hhea'].lineGap = up, -down, 0
    os2 = font['OS/2']
    os2.sTypoAscender, os2.sTypoDescender, os2.sTypoLineGap = up, -down, 0
    os2.usWinAscent, os2.usWinDescent = up, down


def storm():
    font = TTFont(os.path.join(HERE, 'fonts', 'Anton.ttf'))
    keep(font, [])
    equal_digits(font)
    for name in font.getGlyphOrder():
        width, side = font['hmtx'][name]
        if width:
            font['hmtx'][name] = (width + SPACING, side)
    font['hhea'].advanceWidthMax = max(w for w, _ in font['hmtx'].metrics.values())
    capital = font['glyf'][font.getBestCmap()[ord('H')]].yMax
    heights(font, capital + AIR, AIR)
    for table in ('FFTM', 'kern', 'gasp'):
        if table in font:
            del font[table]
    names = font['name']
    names.names = [n for n in names.names if n.nameID in (0, 13, 14)]
    for number, words in ((1, 'Zapnapper Storm'), (2, 'Regular'), (3, 'Zapnapper Storm 1.0'), (4, 'Zapnapper Storm'), (5, 'Version 1.000'), (6, 'ZapnapperStorm-Regular'),
                          (10, 'A changed version of a font by Vernon Adams: equal digits, wider spacing, other line height.'),
                          (13, 'This Font Software is licensed under the SIL Open Font License, Version 1.1.'), (14, 'http://scripts.sil.org/OFL')):
        names.setName(words, number, 3, 1, 0x409)
        names.setName(words, number, 1, 0, 0)
    font.save(os.path.join(OUT, 'ZapnapperStorm.ttf'))


def plain():
    font = TTFont(os.path.join(HERE, 'fonts', 'Inter-SemiBold.ttf'))
    keep(font, [])
    equal_digits(font)
    if 'FFTM' in font:
        del font['FFTM']
    font.save(os.path.join(OUT, 'Inter-SemiBold.ttf'))


storm()
plain()
for name in ('ZapnapperStorm.ttf', 'Inter-SemiBold.ttf'):
    f = TTFont(os.path.join(OUT, name))
    print(name, os.path.getsize(os.path.join(OUT, name)), 'bytes; digit widths', {f['hmtx'][f.getBestCmap()[ord(d)]][0] for d in '0123456789'}, [str(n) for n in f['name'].names if n.nameID in (0, 1, 4)][:3])
