"""Render our own application mark, independent of the game assets."""
from PIL import Image,ImageDraw
from pathlib import Path
d=Path(__file__).resolve().parents[1]/'src'/'HexMate'/'Assets'
im=Image.new('RGBA',(512,512))
draw=ImageDraw.Draw(im)
draw.rounded_rectangle((6,6,506,506),radius=125,fill='#0b202c',outline='#285163',width=6)
draw.polygon([(256,52),(433,155),(433,202),(256,101),(119,179),(119,259),(76,283),(76,155)],'#9efae0')
draw.polygon([(76,309),(256,412),(392,334),(392,254),(435,230),(435,358),(256,460),(76,358)],'#3adbbd')
draw.polygon([(252,128),(273,219),(376,251),(273,278),(252,382),(226,280),(134,253),(226,218)],'#ddfff7')
draw.polygon([(355,170),(366,194),(388,203),(365,213),(354,236),(345,214),(321,204),(343,193)],'#f8c372')
im.save(d/'HexMate.ico',sizes=[(s,s) for s in [16,24,32,48,64,128,256]])
im.resize((128,128),Image.Resampling.LANCZOS).save(d/'Mark.png')
