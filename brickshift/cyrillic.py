"""Build BrickShift Sans offline from the bundled Lexend faces and pinned Noto Sans."""
from pathlib import Path
import hashlib,sys
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.recordingPen import DecomposingRecordingPen

source = Path(sys.argv[1])
assert hashlib.sha256(source.read_bytes()).hexdigest() == "bfb7bb691513f12e734dc346c03a03f784912432d7e3fa8e56efcf906fe86b3d"
# Use the same single-storey a, circular bowls, terminals and diaeresis as
# Lexend. Other letters keep their native Cyrillic construction. Match the
# vertical stems of Lexend H (108/150 units) rather than nominal weight.
shared = dict(zip('АВЕКМНОРСТХЁаеёорсху', 'ABEKMHOPCTXËaeëopcxy', strict=True))
for face,weight,style in [('menu',510,'Regular'),('title',735,'SemiBold')]:
    path=Path('res/fonts')/(face+'.ttf')
    font=TTFont(path,recalcTimestamp=False)
    noto=instantiateVariableFont(TTFont(source),{'wght':weight,'wdth':100})
    glyphs=noto.getGlyphSet()
    latin=font.getGlyphSet()
    cap=font['OS/2'].sCapHeight/noto['OS/2'].sCapHeight
    lower=font['OS/2'].sxHeight/noto['OS/2'].sxHeight
    order=font.getGlyphOrder()[:]
    for ch in [0x401,*range(0x410,0x450),0x451,0x2116]:
        name='BSru%04X'%ch
        letter=chr(ch)
        if letter in shared:
            src=font.getBestCmap()[ord(shared[letter])]
            shapes=latin
            width=font['hmtx'][src][0]
            sx=sy=1.0
        else:
            src=noto.getBestCmap()[ch]
            shapes=glyphs
            sy=lower if letter.islower() else cap
            sx=cap
            width=round(sx*noto['hmtx'][src][0])
        pen=DecomposingRecordingPen(shapes)
        shapes[src].draw(pen)
        out=TTGlyphPen(None)
        pen.replay(TransformPen(out,(sx,0,0,sy,0,0)))
        glyph=out.glyph()
        glyph.recalcBounds(font['glyf'])
        font['glyf'][name]=glyph
        font['hmtx'][name]=(width,glyph.xMin)
        if name not in order: order.append(name)
        for t in font['cmap'].tables:
            if t.isUnicode() and t.format in (4,12): t.cmap[ch]=name
    font.setGlyphOrder(order)
    for n in font['name'].names:
        value={1:'BrickShift Sans',2:style,3:'BrickShift Sans '+style,4:'BrickShift Sans '+style,6:'BrickShiftSans-'+style,16:'BrickShift Sans',17:style}.get(n.nameID)
        if value: n.string=value.encode(n.getEncoding())
    font.save(path)
    assert all(c in TTFont(path).getBestCmap() for c in range(0x410,0x450))
