# The Polar Bear trip map (Resources/PolarBear/TripMap.png): North America from Natural Earth country outlines
# (public domain, via github.com/johan/world.geo.json countries.geo.json saved to /tmp/geo/countries.json), Alaska white.
# Plain Python (numpy + Pillow), not Blender; kept with the other asset scripts.
import json, numpy as np
from PIL import Image, ImageDraw, ImageFilter
d=json.load(open('/tmp/geo/countries.json'))
W,H=1280,720; West,East,South,North=-184.,-50.,6.,84.
def P(lo,la): return ((lo-West)/(East-West)*W, (1-(la-South)/(North-South))*H)
names={'United States of America','Canada','Mexico','Greenland','Guatemala','Belize','Honduras','El Salvador','Nicaragua','Costa Rica','Panama','Cuba','Russia','The Bahamas','Haiti','Dominican Republic','Jamaica','Puerto Rico'}
land=Image.new('L',(W,H),0); dl=ImageDraw.Draw(land)
alaska=Image.new('L',(W,H),0); da=ImageDraw.Draw(alaska)
border=Image.new('L',(W,H),0); db=ImageDraw.Draw(border)
for f in d['features']:
    n=f['properties']['name']
    if n not in names: continue
    g=f['geometry']; polys=g['coordinates'] if g['type']=='MultiPolygon' else [g['coordinates']]
    for poly in polys:
        ring=poly[0]
        pts=[P(x,y) for x,y in ring]
        if n=='Russia' and not all(x< -100 for x,y in ring): continue
        dl.polygon(pts,fill=255)
        db.line(pts+[pts[0]],fill=255,width=1)
        if n=='United States of America' and min(x for x,y in ring)< -129 and max(y for x,y in ring)>50:
            da.polygon(pts,fill=255)
L=np.asarray(land,np.float32)/255; A=np.asarray(alaska,np.float32)/255; B=np.asarray(border,np.float32)/255
yy,xx=np.mgrid[0:H,0:W]; lat=North-(yy+.5)/H*(North-South); lon=West+(xx+.5)/W*(East-West)
rng=np.random.default_rng(3)
def noise(s):
    small=rng.random((H//s+2,W//s+2)).astype(np.float32)
    return np.asarray(Image.fromarray((small*255).astype(np.uint8)).resize((W,H),Image.BICUBIC),np.float32)/255
n=noise(24)*.5+noise(8)*.3+noise(3)*.2
sea=np.stack([0.02+0.03*n,0.07+0.06*n,0.17+0.1*n],-1)
# sea brighter near coast
glow=np.asarray(land.filter(ImageFilter.GaussianBlur(10)),np.float32)/255
sea=sea+np.stack([0.02,0.08,0.14])*glow[...,None]
cold=np.clip((lat-42)/24,0,1)[...,None]; snow=np.clip((lat-58)/10,0,1)[...,None]
green=np.stack([0.17,0.32,0.18]); tundra=np.stack([0.45,0.48,0.40]); white=np.stack([0.85,0.9,0.96])
landc=green*(1-cold)+tundra*cold; landc=landc*(1-snow)+white*snow
landc=landc*(0.8+0.3*n[...,None])
# soft relief from noise gradient
gx=np.gradient(n,axis=1); landc=landc*(1+np.clip(gx*6,-.2,.2))[...,None]
al=np.stack([0.96,0.98,1.0])*(0.93+0.07*n[...,None])
landc=landc*(1-A[...,None])+al*A[...,None]
img=sea*(1-L[...,None])+landc*L[...,None]
# coastline glow and borders
edge=np.asarray(land.filter(ImageFilter.FIND_EDGES).filter(ImageFilter.GaussianBlur(1)),np.float32)/255
img=img+np.stack([0.4,0.6,0.8])*np.clip(edge*2,0,1)[...,None]*0.6
img=img*(1-B[...,None]*0.35*L[...,None])
# Alaska halo
halo=np.asarray(alaska.filter(ImageFilter.GaussianBlur(18)),np.float32)/255
img=img+np.stack([0.25,0.4,0.55])*halo[...,None]*(1-A[...,None])*0.8
# graticule
gr=((np.abs(((lon+180)%15))<0.12)|(np.abs((lat%10))<0.1)).astype(np.float32)
img=img*(1-gr[...,None]*0.15)+np.stack([0.5,0.65,0.85])*gr[...,None]*0.15
# vignette
vx=(xx/W-.5); vy=(yy/H-.5); v=1-0.6*(vx*vx+vy*vy)
img=np.clip(img*v[...,None],0,1)
Image.fromarray((img*255).astype(np.uint8)).save('game/Assets/Resources/PolarBear/TripMap.png')
print(P(-95,38),P(-151,64))
