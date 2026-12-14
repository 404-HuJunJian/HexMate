"""Build an independent OCR holdout with Pillow, with no game client or private screenshots."""
from pathlib import Path
import json,random,os
from PIL import Image,ImageDraw,ImageFont
root=Path(__file__).resolve().parents[1]
folder=root/'artifacts'/'stress';folder.mkdir(parents=True,exist_ok=True)
assets=root/'src'/'HexMate'/'Assets'
db=json.loads((assets/'Catalog.json').read_text(encoding='utf8'))
atlas=Image.open(assets/'Atlas.png').convert("RGBA")
random.seed(98176)
def icon(a):
    j=a['icon'];x,y=j%32*80,j//32*80
    return atlas.crop((x,y,x+80,y+80))
fonts=['simhei.ttf','Dengb.ttf','msyh.ttc']
rows=[]
def draw(index, size, ids, hide, mode):
    w,h=size,size*9//16
    scale=random.uniform(.80,1.08)
    cy=random.uniform(.225,.44)
    dx=random.uniform(.174,.239)
    im=Image.new('RGB',(w,h),'#14191e')
    ds=ImageDraw.Draw(im)
    for _ in range(800):
        x=random.randrange(w); y=random.randrange(h)
        r=random.randrange(2,24)
        ds.ellipse([x-r,y-r,x+r,y+r],fill=(random.randrange(10,70),random.randrange(18,64),random.randrange(26,93)))
    font=fonts[index%len(fonts)]
    chosen=ImageFont.truetype(str(Path(os.environ['windir'])/'Fonts'/font),int(w*.0145*scale))
    caption=ImageFont.truetype(str(Path(os.environ['windir'])/'Fonts'/'msyh.ttc'),int(w*.010))
    xshift=random.uniform(-.016,.016)
    for col,aug in enumerate(ids):
        cx=int(w*(.5+(col-1)*dx+xshift));y=int(cy*h)
        r=int(w*.0335*scale)
        cardHalf=int(w*dx*.47)
        ds.rounded_rectangle((cx-cardHalf,y-int(r*1.5),cx+cardHalf,min(h,y+int(r*5.4))),radius=15,outline="#554e49",width=2,fill=['#1B2530','#1B2840','#1B2B31'][col])
        if hide==col: continue
        if mode!='blank':
            symbol=icon(aug).resize((r*2,r*2),Image.Resampling.LANCZOS)
            im.paste(symbol,(cx-r,y-r),symbol)
            name=aug['name']
        else: name=['打开设置','返回大厅','网络连接'][col]
        ds.text((cx,y+int(r*1.84)),name,fill=['#ffdda0','#eff9ff','#eee4da'][col],font=chosen,anchor='mm')
        ds.text((cx,y+int(r*3.02)),['请根据所选流派自行判断','已选信息将显示在这里','测试画面 · 资料参考'][col],fill='#8092AB',font=caption,anchor='mm')
    file=f'{index:03}.jpg'
    im.save(folder/file,quality=[62,78,91][(index//3)%3])
    rows.append(dict(file=file,width=w,font=font,ids=[a['id'] if j!=hide and mode!='blank' else 0 for j,a in enumerate(ids)]))
augs=db['augments'][:];random.shuffle(augs)
for i in range(81): draw(i,[1920,2560,3840][(i//9)%3],augs[i*3:i*3+3],-1,'normal')
for i in range(81,93):draw(i,1920,random.sample(augs,3),i%3 if i<87 else -1,'partial' if i<87 else 'blank')
(folder/'cases.json').write_text(json.dumps(rows,indent=1),encoding='utf8')
print(len(rows),'JPEG fixtures')
