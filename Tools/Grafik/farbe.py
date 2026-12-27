"""Wertet die Stoff- und Oberflächenmuster des Originals je Texel aus und schreibt Farb-, Normalen- und Materialtextur."""
import sys,numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt,gaussian_filter
from scipy.spatial import cKDTree
SRC,OUT=sys.argv[1],sys.argv[2]
PARTS=['jacket','trousers','head','helmet','boots','soles','gloves','guard','hood','hoodrim','strap','black','grey','metal','accent','lens','eyes']
b=np.load(f'{OUT}/bake.npz'); a0,a1,a2=b['a0'],b['a1'],b['a2']; pid=np.round(a2[...,2]*32).astype(int)-1
H=pid.shape[0]; col=np.zeros((H,H,3),'f'); rou=np.full((H,H),.8,'f'); met=np.zeros((H,H),'f'); emi=np.zeros((H,H),'f')
rng=np.random.default_rng(3); T3=rng.random((64,64,64)).astype('f')
def n3(p):
    i=np.floor(p).astype(int); f=(p-i).astype('f'); f=f*f*(3-2*f); r=0
    for dx in(0,1):
        for dy in(0,1):
            for dz in(0,1): r=r+T3[(i[:,0]+dx)&63,(i[:,1]+dy)&63,(i[:,2]+dz)&63]*np.abs(1-dx-f[:,0])*np.abs(1-dy-f[:,1])*np.abs(1-dz-f[:,2])
    return r
def n2(p): return n3(np.c_[p,np.zeros(len(p))])
def fbm(p):
    s=0;a=.5
    for _ in range(4): s=s+a*n2(p); p=p*2.03+7.1; a*=.5
    return s
W=.0009
ss=lambda a,b,x:(lambda t:t*t*(3-2*t))(np.clip((x-a)/(b-a),0,1))
bx=lambda x,a,b:ss(a-W,a+W,x)*(1-ss(b-W,b+W,x))
def tape(x,c,h): d=np.abs(x-c); return np.stack([bx(d,-1,h),bx(d,-1,h*.40),bx(d,h-.0035,h-.0022)+bx(d,h*.4,h*.4+.0013)],1)
def mx(t,n,m=1): n=n*np.reshape(m,(-1,1)) if np.ndim(m) else n*m; k=(n[:,0]>.5); t[k]=n[k]
txt=np.asarray(Image.open(f'{SRC}/../text.png').convert('L'),'f')/255
def samp(im,u,v): h,w=im.shape[:2]; return im[np.clip((v*h).astype(int),0,h-1),np.clip((u*w).astype(int),0,w-1)]
YEL=np.array([.60,.82,.02]); 
for part,name in enumerate(PARTS):
    m=pid==part
    if not m.any(): continue
    c=a0[m]; q=a1[m]; w=a2[m]; N=len(c); x,z,y=c.T; ux,aw=q[:,0],q[:,2]; u2=w[:,:2]
    if name in('jacket','trousers'):
        t=np.zeros((N,3)); seam=np.zeros(N); base=np.tile([.0165,.0178,.023],(N,1)); tx=np.zeros(N); panel=np.zeros(N)
        if name=='jacket':
            arm=aw>.5; mx(t,tape(ux,.185,.027),arm*1.); mx(t,tape(ux,.415,.024),arm*1.)
            B=(~arm)*1.; back=y>0; ax=np.abs(x); cz=np.where(back,.445,.405); on=np.where(back,1,1-bx(ax,-1,.0335))*B; vx=np.where(back,.118,.112)
            mx(t,tape(ax,vx,.024),bx(z,.07,cz)*B); mx(t,tape(z,cz,.026),bx(ax,-1,.160)*on); mx(t,tape(z,.066,.026),on)
            mx(t,np.stack([bx(z,.004,.034),0*z,bx(z,.006,.0073)],1),on)
            panel=bx(z,.482,.545)*bx(ax,-1,.160)*B*back; tx=samp(txt,.5-x/.312,(.5445-z)/.062)*panel
            seam=B*np.where(back,0,bx(np.abs(ax-.0295),0,.001)+bx(ax,.078,.182)*bx(np.abs(z-.2085),0,.001))+B*bx(np.abs(z-.575-ax*.05),0,.001)+B*bx(np.abs(z-.722),0,.001)
        else:
            mx(t,tape(z,-.545,.027)); mx(t,np.stack([bx(z,-.612,-.584),0*z,0*z],1)); base=np.where((bx(z,-.435,-.255)*(y<0)*bx(np.abs(u2[:,0]),-1,.075))[:,None]>.5,.028,base); seam=bx(np.abs(u2[:,0]),0,.0009)
        g=u2*14+c[:,[0,1]]*5; n=fbm(g); nn=fbm(u2*60); co=base*(.75+.6*n)[:,None]*1.05
        co=co+(np.array([.055,.055,.06])-co)*(np.clip(seam,0,1)*.6)[:,None]
        dirt=ss(.42,.75,fbm(u2*9+3))*.35; ye=YEL*(.86+.2*nn)[:,None]; sil=np.array([.50,.52,.54])*(.92+.1*nn)[:,None]
        tc=ye+(sil-ye)*t[:,1:2]; tc=tc*(1-.38*np.clip(t[:,2:],0,1)); D=np.array([.07,.065,.05]); tc=tc+(D-tc)*(dirt*.7)[:,None]
        co=co+(tc-co)*t[:,:1]; pc=ye+(.01-ye)*tx[:,None]; pc=pc+(D-pc)*(dirt*.5)[:,None]; co=co+(pc-co)*panel[:,None]
        ash=ss(.55,.8,fbm(u2*22+11))*.35*.35*(1-t[:,0]); co=co+(np.array([.075,.07,.065])-co)*ash[:,None]
        tp=np.maximum(t[:,0],panel); r=(.86-.08*n)*(1-tp)+tp*(.55-.23*t[:,1]); me=t[:,1]*t[:,0]*.3; e=np.maximum(t[:,0]*(.45+.55*t[:,1]),panel*(1-tx)*.45)*(1-dirt)
    elif name in('head','eyes'):
        im=np.asarray(Image.open(f'{SRC}/../'+('skin.jpg' if name=='head' else 'eyes_brown.png')).convert('RGB'),'f')/255
        co=samp(im,q[:,0],q[:,1])**2.2*(np.array([.93,.86,.82]) if name=='head' else .85); r=np.full(N,.52 if name=='head' else .12); me=np.zeros(N); e=np.zeros(N)
        if name=='head':
            bb=open(f'{SRC}/brows.bin','rb').read(); K=int(np.frombuffer(bb[:4],'<i4')[0]); v=np.frombuffer(bb,'<f4',K*3,8).reshape(-1,3); uv=np.frombuffer(bb,'<f4',K*2,8+K*24).reshape(-1,2); I=np.frombuffer(bb,'<i4',int(np.frombuffer(bb[4:8],'<i4')[0]),8+K*56).reshape(-1,3)
            r3=rng.dirichlet((1,1,1),(len(I),60)); P=np.einsum('tkj,tjd->tkd',r3,v[I]).reshape(-1,3); U=np.einsum('tkj,tjd->tkd',r3,uv[I]).reshape(-1,2); P=np.stack([P[:,0],-P[:,2],P[:,1]],1)
            ba=np.asarray(Image.open(f'{SRC}/../eyebrows_eyebrow003.png').convert('RGBA'),'f')/255; al=samp(ba,U[:,0],U[:,1])[:,3]; d,i=cKDTree(P).query(c,k=4); k=np.where(d[:,0]<.004,al[i].mean(1),0)*.8; co=co+(np.array([.035,.022,.014])-co)*k[:,None]
    elif name=='helmet':
        s=q[:,1]; lum=np.array([.56,.76,.38]); n=n3(np.c_[x,z,y]*60); seg=bx(np.abs(x),.024,.5)*(y>-.03); yl=bx(np.abs(z-.838),-1,.016)*seg
        co=lum*(.93+.12*n)[:,None]; co=co+(np.array([.72,.85,.03])-co)*yl[:,None]; sc=ss(.6,.95,n3(np.c_[x*25,z*45,y*25]))*.3; co=co+(np.array([.14,.12,.09])-co)*(sc*.6)[:,None]; co=co*(1-.45*ss(1.045,1.05,s))[:,None]; r=.30+.25*sc; me=np.zeros(N); e=.12+.3*yl
    else:
        C=dict(boots=((.10,.095,.09),.45,0,.5),soles=((.09,.09,.09),.85,0,.7),gloves=((.13,.125,.12),.62,0,.45),guard=((.11,.115,.14),.8,0,.3),hood=((.13,.13,.145),.9,0,.1),hoodrim=((.11,.11,.12),.9,0,0),strap=((.09,.09,.10),.7,0,.1),black=((.12,.12,.125),.42,0,.15),grey=((.35,.42,.40),.3,0,0),metal=((.78,.78,.80),.32,1,.2),accent=((.80,.12,.03),.4,0,.2),lens=((1,.97,.9),.2,0,0))[name]
        p=c if np.ptp(c)>0 else np.random.default_rng(1).random((N,3)); bn=n3(p*28)*.6+n3(p*70)*.4; co=(np.array(C[0])**2.2)*(.8+.4*n3(p*300))[:,None]; k=ss(.5,.8,bn)*C[3]; co=co+(np.array([.06,.055,.05])**1-co)*k[:,None]*.6
        r=np.clip(C[1]+(bn-.5)*.3,.05,1); me=np.full(N,float(C[2])); e=np.full(N,1. if name=='lens' else 0.)
    col[m]=co; rou[m]=r; met[m]=me; emi[m]=e
def fill(a,mask):
    i=distance_transform_edt(~mask,return_distances=False,return_indices=True); return a[i[0],i[1]]
mask=pid>=0; print('Belegung',mask.mean())
def down(a): return (a[0::2,0::2]+a[1::2,0::2]+a[0::2,1::2]+a[1::2,1::2])/4
idx=distance_transform_edt(~mask,return_distances=False,return_indices=True)
col,rou,met,emi=(down(a[idx[0],idx[1]]) for a in(col,rou,met,emi))
srgb=lambda c:np.where(c<.0031308,c*12.92,1.055*np.maximum(c,1e-9)**(1/2.4)-.055)
sv=lambda a,n:Image.fromarray((np.clip(a,0,1)*255+.5).astype('u1')[::-1]).save(f'{OUT}/{n}.png')
sv(srgb(col),'einsatzkraft_farbe'); sv(np.dstack([emi,rou,met]),'einsatzkraft_material')
n=b['n']; nm=n[...,3]>0; nn=fill(n[...,:3],nm); Image.fromarray(nn[::-1]).save(f'{OUT}/einsatzkraft_normalen.png')
