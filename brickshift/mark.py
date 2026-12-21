"""Original BrickShift console glyph. Generate new assets, no reference artwork."""
from pathlib import Path
import math,struct,zlib
from PIL import Image,ImageDraw,ImageFont
root=Path(__file__).resolve().parents[1]
shape=[
'..mmmmmmmm..',
'.mmmmmmmmmm.',
'.miiiiiiiim.',
'.miwiiiwiim.',
'.miwiiiwiim.',
'.miiiiiiiim.',
'.mmmmmmmmmm.',
'.mmimmmmimm.',
'.miiimimmmm.',
'.mmimmmmmms.',
'.mssssssss..',
'..sssssss...']
colors={'m':'#63efbd','s':'#20967b','w':'#fffdef','i':'#142032'}
def stamp(size,blink=False):
    a=Image.new('RGBA',(12,12))
    d=ImageDraw.Draw(a)
    for y,row in enumerate(shape):
        for x,c in enumerate(row):
            if c!='.':d.point((x,y),colors['i' if blink and y==3 and c=='w' else c])
    return a.resize((size,size),Image.Resampling.NEAREST)
def frames(theme):
    light=theme=='light'
    ink='#142032' if light else '#fffdef'
    a=Image.new('RGB',(1024,768),'#e6e4da' if light else '#111310')
    a.paste(stamp(168),(428,215),stamp(168))
    d=ImageDraw.Draw(a)
    font=ImageFont.truetype(str(root/'res/fonts/title.ttf'),68)
    d.text((512,450),'BrickShift',fill=ink,anchor='mm',font=font)
    # splash-fb holds the last frame and draws status independently.
    pixels=a.tobytes('raw','BGRX')
    delta=bytes(v if i%4096<4 else (v-pixels[i-4])%256 for i,v in enumerate(pixels))
    data=zlib.compress(delta,9)
    assert zlib.decompress(data)==delta
    name='frames-brick-light.bin' if light else 'frames-brick.bin'
    (root/'plastron/buildroot/package/splash'/name).write_bytes(
        struct.pack('<4sHHHHIHHI',b'TSPZ',1024,768,1,60,16,0,768,len(data))+data)
    for i in range(12):
        im=Image.new('RGBA',(120,116))
        mark=stamp(84, i==9)
        im.paste(mark,(18,16-round(6*math.sin(math.pi*i/6))),mark)
        im.save(root/'res/loading'/('light' if light else '')/('zyper-%02d.png'%i))
def web():
    for name in ['icon','mark','mark-light','zyper','zyper-shut','zyper-wrong','zyper-land']:
        text=name.startswith('mark')
        width=48 if text else 12
        svg=f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 {width} 12">'
        for y,row in enumerate(shape):
            for x,c in enumerate(row):
                if c!='.':svg+=f'<rect x="{x}" y="{y}" width="1" height="1" fill="{colors[c]}"/>'
        if text:
            ink='#142032' if name.endswith('light') else '#fffdef'
            svg+=f'<text x="13" y="8.5" font-family="sans-serif" font-weight="bold" font-size="6.6" fill="{ink}">BrickShift</text>'
        (root/'res/web'/(name+'.svg')).write_text(svg+'</svg>\n',encoding='utf8')
if __name__=='__main__':
    portrait=Image.new('RGBA',(300,400))
    portrait.paste(stamp(240),(30,80),stamp(240))
    portrait.save(root/'res/zyper.png')
    frames('dark')
    frames('light')
    web()
