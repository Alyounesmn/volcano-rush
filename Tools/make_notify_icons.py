# Builds the notification portraits and icons (Resources/notify). Run once; output PNG files.
import math
from PIL import Image, ImageDraw, ImageFilter
OUT='Resources/notify/'
S=512  # draw big, then downscale (antialiasing)
def save(im,name,size=128):
    im.resize((size,size),Image.LANCZOS).save(OUT+name+'.png')
def canvas(): return Image.new('RGBA',(S,S),(0,0,0,0))
def shadow(im):
    a=im.split()[3].filter(ImageFilter.GaussianBlur(10))
    sh=Image.new('RGBA',im.size,(0,0,0,0)); sh.putalpha(a.point(lambda v:int(v*0.55)))
    out=Image.new('RGBA',im.size,(0,0,0,0)); out.alpha_composite(sh,(6,10)); out.alpha_composite(im); return out
def heart_poly(cx,cy,r,n=200):
    pts=[]
    for i in range(n):
        t=2*math.pi*i/n
        x=16*math.sin(t)**3; y=13*math.cos(t)-5*math.cos(2*t)-2*math.cos(3*t)-math.cos(4*t)
        pts.append((cx+x*r/17,cy-y*r/17))
    return pts
def outline_poly(d,pts,fill,ol=(30,15,10,255),w=14):
    d.polygon(pts,fill=fill); d.line(pts+[pts[0]],fill=ol,width=w,joint='curve')
# heart (+1)
im=canvas(); d=ImageDraw.Draw(im); outline_poly(d,heart_poly(256,270,200),(230,40,60,255))
d.ellipse((150,150,210,200),fill=(255,170,170,200)); d.rectangle((330,340,450,370),fill=(255,255,255,255)); d.rectangle((375,295,405,415),fill=(255,255,255,255))
save(shadow(im),'icon_heart_plus')
# broken heart
im=canvas(); d=ImageDraw.Draw(im); outline_poly(d,heart_poly(256,270,200),(150,20,35,255))
d.line([(256,130),(225,220),(290,290),(240,380),(256,440)],fill=(30,15,10,255),width=22)
save(shadow(im),'icon_heart_broken')
# shield
im=canvas(); d=ImageDraw.Draw(im)
pts=[(256,40),(440,110),(420,300),(256,470),(92,300),(72,110)]
outline_poly(d,pts,(170,185,205,255),w=18); d.polygon([(256,85),(395,140),(380,290),(256,420)],fill=(120,135,160,255))
d.line([(256,90),(256,420)],fill=(240,200,80,255),width=26); d.line([(140,200),(372,200)],fill=(240,200,80,255),width=26)
save(shadow(im),'icon_shield')
# back arrow (go back)
im=canvas(); d=ImageDraw.Draw(im)
pts=[(60,256),(230,100),(230,190),(450,190),(450,322),(230,322),(230,412)]
outline_poly(d,pts,(255,120,60,255),w=16)
save(shadow(im),'icon_back')
# spiral (dizzy)
im=canvas(); d=ImageDraw.Draw(im)
prev=None
for i in range(0,900):
    t=i/180*math.pi; r=12+t*13
    p=(256+r*math.cos(t),256+r*math.sin(t))
    if prev: d.line([prev,p],fill=(190,110,255,255),width=30)
    prev=p
for s,(x,y) in [(40,(400,90)),(28,(110,420)),(22,(430,400))]:
    d.polygon([(x,y-s),(x+s*0.3,y-s*0.3),(x+s,y),(x+s*0.3,y+s*0.3),(x,y+s),(x-s*0.3,y+s*0.3),(x-s,y),(x-s*0.3,y-s*0.3)],fill=(255,230,90,255))
save(shadow(im),'icon_dizzy')
# footsteps / extra steps (boot with wings -> two arrows forward)
im=canvas(); d=ImageDraw.Draw(im)
for off in (0,150):
    pts=[(70+off,120),(230+off,256),(70+off,392),(70+off,300),(130+off,256),(70+off,212)]
    outline_poly(d,pts,(90,220,110,255),w=14)
save(shadow(im),'icon_steps')
# refresh (ability ready)
im=canvas(); d=ImageDraw.Draw(im)
d.arc((80,80,432,432),200,500,fill=(80,200,255,255),width=60)
d.polygon([(330,40),(470,110),(350,200)],fill=(80,200,255,255))
d.ellipse((206,206,306,306),fill=(255,230,90,255))
save(shadow(im),'icon_refresh')
# lightning (speed)
im=canvas(); d=ImageDraw.Draw(im)
outline_poly(d,[(300,30),(120,290),(240,290),(190,480),(400,200),(275,200),(340,30)],(255,215,60,255),w=14)
save(shadow(im),'icon_speed')
# witch: wand + star
im=canvas(); d=ImageDraw.Draw(im)
d.line([(90,430),(300,220)],fill=(60,35,25,255),width=40); d.line([(90,430),(300,220)],fill=(140,90,60,255),width=24)
def star(cx,cy,R,r,n=5,rot=-90):
    return [(cx+(R if k%2==0 else r)*math.cos(math.radians(rot+k*180/n)),cy+(R if k%2==0 else r)*math.sin(math.radians(rot+k*180/n))) for k in range(2*n)]
outline_poly(d,star(340,170,140,60),(200,140,255,255),w=14)
for (x,y,s) in [(130,140,30),(440,380,26),(450,60,20)]: d.polygon(star(x,y,s,s*0.4,4,0),fill=(255,240,150,255))
save(shadow(im),'icon_witch')
# jester: dice
im=canvas(); d=ImageDraw.Draw(im)
d.rounded_rectangle((90,90,422,422),radius=60,fill=(245,240,230,255),outline=(30,15,10,255),width=16)
for (x,y) in [(170,170),(342,342),(256,256),(342,170),(170,342)]: d.ellipse((x-32,y-32,x+32,y+32),fill=(200,40,60,255))
save(shadow(im.rotate(-12,resample=Image.BICUBIC)),'icon_jester')
# werewolf: moon + claw marks
im=canvas(); d=ImageDraw.Draw(im)
d.ellipse((70,60,450,440),fill=(240,235,210,255),outline=(30,15,10,255),width=14)
for i in range(3):
    x=180+i*70; d.line([(x,120),(x-60,400)],fill=(120,30,30,255),width=34)
save(shadow(im),'icon_werewolf')
# knight: sword
im=canvas(); d=ImageDraw.Draw(im)
outline_poly(d,[(256,30),(290,90),(290,330),(222,330),(222,90)],(210,220,235,255),w=12)
d.rectangle((150,330,362,370),fill=(240,190,60,255),outline=(30,15,10,255),width=10)
d.rectangle((236,370,276,450),fill=(120,70,40,255)); d.ellipse((226,440,286,490),fill=(240,190,60,255))
save(shadow(im),'icon_knight')
# skull (instant kill / lava)
im=canvas(); d=ImageDraw.Draw(im)
d.ellipse((96,70,416,370),fill=(240,235,225,255),outline=(30,15,10,255),width=14); d.rectangle((170,330,342,440),fill=(240,235,225,255),outline=(30,15,10,255),width=14)
d.ellipse((150,180,235,265),fill=(30,15,10,255)); d.ellipse((277,180,362,265),fill=(30,15,10,255)); d.polygon([(256,280),(230,330),(282,330)],fill=(30,15,10,255))
for x in (210,256,302): d.line([(x,380),(x,440)],fill=(30,15,10,255),width=10)
save(shadow(im),'icon_skull')
# volcano (eruption)
im=canvas(); d=ImageDraw.Draw(im)
outline_poly(d,[(40,470),(200,170),(312,170),(472,470)],(120,70,50,255),w=12)
d.polygon([(200,170),(312,170),(290,230),(270,200),(245,250),(225,200)],fill=(255,110,30,255))
for (x,y,r) in [(256,110,45),(200,70,30),(320,60,35)]: d.ellipse((x-r,y-r,x+r,y+r),fill=(255,150,40,255))
save(shadow(im),'icon_volcano')
# helping hand: heart in hands -> heart with arrow
im=canvas(); d=ImageDraw.Draw(im); outline_poly(d,heart_poly(300,250,150),(240,80,120,255))
d.line([(60,420),(230,300)],fill=(255,220,120,255),width=30); d.polygon([(230,260),(270,320),(200,330)],fill=(255,220,120,255))
save(shadow(im),'icon_help')
# puzzle piece
im=canvas(); d=ImageDraw.Draw(im)
d.rounded_rectangle((100,150,370,420),radius=30,fill=(90,180,255,255),outline=(30,15,10,255),width=14)
d.ellipse((190,70,280,160),fill=(90,180,255,255),outline=(30,15,10,255),width=14); d.rectangle((200,140,270,165),fill=(90,180,255,255))
d.ellipse((350,240,440,330),fill=(90,180,255,255),outline=(30,15,10,255),width=14); d.rectangle((340,250,372,320),fill=(90,180,255,255))
save(shadow(im),'icon_puzzle')
# trophy
im=canvas(); d=ImageDraw.Draw(im)
d.arc((70,110,200,260),90,270,fill=(240,190,60,255),width=24); d.arc((312,110,442,260),270,450,fill=(240,190,60,255),width=24)
d.pieslice((130,40,382,360),0,180,fill=(250,205,70,255),outline=(30,15,10,255),width=12); d.rectangle((130,40,382,200),fill=(250,205,70,255),outline=(30,15,10,255),width=12)
d.rectangle((226,300,286,390),fill=(220,170,50,255)); d.rectangle((160,390,352,450),fill=(140,90,50,255),outline=(30,15,10,255),width=12)
save(shadow(im),'icon_trophy')
# path (shortcut)
im=canvas(); d=ImageDraw.Draw(im)
d.line([(70,450),(200,300),(320,330),(440,90)],fill=(255,220,120,255),width=46,joint='curve')
d.polygon([(400,60),(480,60),(470,150)],fill=(255,220,120,255))
save(shadow(im),'icon_shortcut')
# portraits (round, 256): faces from the character art used by the game
from PIL import ImageOps
def portrait(src,name,box):
    im=Image.open(src).convert('RGBA'); w,h=im.size
    x0,y0,x1,y1=[int(v) for v in (box[0]*w,box[1]*h,box[2]*w,box[3]*h)]
    im=im.crop((x0,y0,x1,y1)).resize((256,256),Image.LANCZOS)
    mask=Image.new('L',(256*4,256*4),0); ImageDraw.Draw(mask).ellipse((0,0,256*4-1,256*4-1),fill=255); mask=mask.resize((256,256),Image.LANCZOS)
    out=Image.new('RGBA',(256,256),(0,0,0,0)); out.paste(im,(0,0),mask); out.save(OUT+'portrait_'+name+'.png')
portrait('Texture2D/Knight.png','knight',(0.2,0.0,0.8,0.62))
portrait('Texture2D/Witch.png','witch',(0.22,0.0,0.82,0.66))
portrait('Texture2D/Juster.png','jester',(0.12,0.0,0.7,0.58))
portrait('Texture2D/Warewolf.png','werewolf',(0.08,0.05,0.68,0.66))
print('done')
