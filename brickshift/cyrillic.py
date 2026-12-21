"""Add Russian glyphs to both UI fonts once, offline. Run with original fonts from v1.1.2."""
from pathlib import Path
import hashlib,sys
from fontTools.ttLib import TTFont
from fontTools.varLib.instancer import instantiateVariableFont
from fontTools.pens.ttGlyphPen import TTGlyphPen
from fontTools.pens.transformPen import TransformPen
from fontTools.pens.recordingPen import DecomposingRecordingPen

source = Path(sys.argv[1])
assert hashlib.sha256(source.read_bytes()).hexdigest() == "bfb7bb691513f12e734dc346c03a03f784912432d7e3fa8e56efcf906fe86b3d"
for face,weight,style in [('menu',400,'Regular'),('title',600,'SemiBold')]:
    path=Path('res/fonts')/(face+'.ttf')
    font=TTFont(path,recalcTimestamp=False)
    noto=instantiateVariableFont(TTFont(source),{'wght':weight,'wdth':100})
    glyphs=noto.getGlyphSet()
    scale=font['OS/2'].sCapHeight/noto['OS/2'].sCapHeight
    order=font.getGlyphOrder()[:]
    for ch in [0x401,*range(0x410,0x450),0x451,0x2116]:
        if ch in font.getBestCmap(): continue
        name='BSru%04X'%ch
        src=noto.getBestCmap()[ch]
        pen=DecomposingRecordingPen(glyphs)
        glyphs[src].draw(pen)
        out=TTGlyphPen(None)
        pen.replay(TransformPen(out,(scale,0,0,scale,0,0)))
        font['glyf'][name]=out.glyph()
        font['hmtx'][name]=tuple(round(v*scale) for v in noto['hmtx'][src])
        order.append(name)
        for t in font['cmap'].tables:
            if t.isUnicode() and t.format in (4,12): t.cmap[ch]=name
    font.setGlyphOrder(order)
    for n in font['name'].names:
        value={1:'BrickShift Sans',2:style,3:'BrickShift Sans '+style,4:'BrickShift Sans '+style,6:'BrickShiftSans-'+style,16:'BrickShift Sans',17:style}.get(n.nameID)
        if value: n.string=value.encode(n.getEncoding())
    font.save(path)
    assert all(c in TTFont(path).getBestCmap() for c in range(0x410,0x450))
