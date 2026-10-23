#!/usr/bin/env python3
"""Render the delivered HUD resources for layout QA. This is not a Unity capture."""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
from build_reference_assets import DEST, ROOT


def main():
    width,height=691,1536; scale=width/1080
    canvas=Image.new('RGBA',(width,height)); pixels=canvas.load()
    for y in range(height):
        for x in range(width):
            tile=3*((x//24+y//24)%2)
            pixels[x,y]=(29+tile,49+tile,47+tile,255)
    draw=ImageDraw.Draw(canvas)
    regular=str(DEST/'BattleSerif.ttf')
    def image(asset,x,y,w,h):
        sprite=Image.open(DEST/(asset+'.png')).convert('RGBA')
        size=(max(1,round(w*scale)),max(1,round(h*scale)))
        if asset.startswith('Skills/'):
            sprite.thumbnail(size,Image.Resampling.LANCZOS)
        else: sprite=sprite.resize(size,Image.Resampling.LANCZOS)
        point=(round(x*scale-sprite.width/2),round(height-y*scale-sprite.height/2))
        canvas.alpha_composite(sprite,point)
    def label(text,x,y,size):
        font=ImageFont.truetype(regular,round(size*scale))
        draw.text((x*scale,height-y*scale),text,font=font,fill='white',anchor='mm',stroke_width=1,stroke_fill='#101b16')
    logical_height=height/scale
    label('MOSSHELLET  LV. 3',540,logical_height-302,36)
    image('hp_track',540,logical_height-353,680,44)
    # An example partial HP value; real Unity fills remain bound to BattleState.
    fill=Image.open(DEST/'hp_fill.png').convert('RGBA').resize((round(628*.46*scale),round(24*scale)))
    canvas.alpha_composite(fill,(round((540-340+26)*scale),round(height-(logical_height-353+12)*scale)))
    label('36 / 78',810,logical_height-399,31)
    label('LEAFKIT  LV. 1',540,610,36)
    image('hp_track',473,557,550,44)
    fill=Image.open(DEST/'hp_fill.png').convert('RGBA').resize((round(498*.40*scale),round(24*scale)))
    canvas.alpha_composite(fill,(round((473-275+26)*scale),round(height-(557+12)*scale)))
    label('29 / 72',810,557,31)
    for i,(skill,name,uses,frame) in enumerate([
        ('grass-leaf-dart','Leaf Dart','23/25','land'),('grass-bramble-feast','Bramble Feast','13/15','land'),
        ('grass-grove-focus','Grove Focus','10/10','focus'),('grass-cleansing-grove','Cleansing Grove','10/10','cleanse')]):
        x=48+116.25+i*250.5
        image('card_'+frame,x,376,232.5,232)
        image('Skills/'+skill,x,260+147,178,154)
        label(name,x,260+62,28); label(uses,x,260+29,26)
    for action,x,text in [('capture',288,'CAPTURE  55%'),('retreat',792,'RETREAT')]:
        image('button_'+action,x,140,474,132)
        image('icon_'+action,x-474*.355,140,58,58)
        label(text,x+474*.10,140,38)
    draw.text((12,12),'HUD resource QA · not a Unity capture',font=ImageFont.truetype(regular,14),fill='#d4d9d6')
    out=ROOT/'tools/battle-ui/previews'; out.mkdir(exist_ok=True)
    (out/'.gitattributes').write_text('*.png -filter -diff -merge binary\n')
    canvas.convert('RGB').save(out/'reference-layout.png')
    print('Rendered tools/battle-ui/previews/reference-layout.png (resource preview only)')


if __name__=='__main__': main()
