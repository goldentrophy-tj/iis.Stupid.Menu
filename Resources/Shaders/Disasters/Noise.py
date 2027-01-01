import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter, map_coordinates
rng=np.random.default_rng(7)
def spec(shape,lo,hi,beta):
    f=np.meshgrid(*[np.fft.fftfreq(n)*n for n in shape],indexing='ij'); k=np.sqrt(sum(x*x for x in f)); k[(0,)*len(shape)]=1
    a=k**(-beta/2); a[(k<lo)|(k>hi)]=0
    return np.real(np.fft.ifftn(np.fft.fftn(rng.standard_normal(shape))*a))
def norm(x,c=2.2):
    x=(x-x.mean())/x.std(); return np.clip(.5+x/(2*c),0,1)
def worley(shape,cells):
    d=len(shape); g=np.meshgrid(*[np.arange(n)/n*cells for n in shape],indexing='ij'); p=rng.random((cells,)*d+(d,))
    base=[np.floor(x).astype(int) for x in g]; best=np.full(shape,9.)
    for o in np.ndindex(*(3,)*d):
        c=[(b+q-1) for b,q in zip(base,o)]; pt=p[tuple(x%cells for x in c)]
        best=np.minimum(best,sum((c[i]+pt[...,i]-g[i])**2 for i in range(d)))
    return np.clip(1-np.sqrt(best),0,1)
n=64
r=norm(spec((n,)*3,1.5,24,3.6)); b=norm(worley((n,)*3,4)*.6+worley((n,)*3,8)*.28+worley((n,)*3,16)*.12)
v=np.stack([r,b],-1); (v*255).astype(np.uint8).tofile('tex/noise3.raw')
n=1024
R=norm(spec((n,n),1.5,200,3.2)); G=norm(worley((n,n),7)*.5+worley((n,n),15)*.27+worley((n,n),31)*.15+worley((n,n),64)*.08)
B=norm(spec((n,n),16,400,2.4)); fy,fx=np.meshgrid(np.fft.fftfreq(n)*n,np.fft.fftfreq(n)*n,indexing='ij'); k=np.sqrt((fx*5)**2+fy**2); k[0,0]=1; am=k**-1.35; am[(k<3)|(k>420)]=0; W=norm(np.real(np.fft.ifft2(np.fft.fft2(rng.standard_normal((n,n)))*am)))
Image.fromarray((np.stack([R,G,B,W],-1)*255).astype(np.uint8),'RGBA').save('tex/noise2.png')
m=512; out=np.zeros((1024,1024,4))
for q in range(4):
    y,x=np.mgrid[0:m,0:m]/m*2-1; h=np.zeros((m,m))-.2
    pts=[(0,0,.5)]
    for lvl,(cnt,rad) in enumerate([(16,.27),(70,.14),(260,.07)]):
        new=[]
        for i in range(cnt):
            px,py,pr=pts[rng.integers(len(pts))]; a=rng.random()*6.283; d=pr*rng.uniform(.5,1.02)
            new.append((px+np.cos(a)*d,py+np.sin(a)*d,rad*rng.uniform(.65,1.25)))
        for cx,cy,cr in new:
            pz=np.sqrt(max(0,.25-min(.25,cx*cx+cy*cy)))*.9
            s=cr*cr-(x-cx)**2-(y-cy)**2; h=np.maximum(h,np.where(s>0,pz+np.sqrt(np.maximum(s,0)),-.2))
        pts+= [p for p in new if p[0]**2+p[1]**2<.5]
    s=.25-x*x-y*y; h=np.maximum(h,np.where(s>0,np.sqrt(np.maximum(s,0)),-.2))
    fine=norm(spec((m,m),6,120,2.8))
    cover=gaussian_filter((h>-.1).astype(float),9); h2=gaussian_filter(np.maximum(h,0),2.2)+fine*.05
    gy,gx=np.gradient(gaussian_filter(h2,1.5)*m/2); nx,ny=-gx,gy; l=np.sqrt(nx*nx+ny*ny+1.6); nx/=l; ny/=l
    a=np.clip(cover*1.25-.12-(fine-.5)*.5*(1-cover),0,1)*np.clip((1-np.sqrt(x*x+y*y))*5,0,1)
    a*=.55+.45*np.clip(h2*1.6,0,1); occ=np.clip(.25+h2*.75-(gaussian_filter(h2,14)-h2)*2.2,0,1)
    c=np.stack([nx*.5+.5,ny*.5+.5,occ,a],-1); oy,ox=(q//2)*m,(q%2)*m; out[oy:oy+m,ox:ox+m]=c
Image.fromarray((out*255).astype(np.uint8),'RGBA').save('tex/puffs.png')
p=Image.fromarray((out[...,2]*out[...,3]*255).astype(np.uint8)); p.save('tex/puffs_view.png')
