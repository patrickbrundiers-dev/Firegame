"""Bäume, Stadtmöbel, Hydrant, Autos und Rauschtextur. Aufruf: python stadt.py <Ausgabe>"""
import os,sys; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from teile import *
from PIL import Image,ImageDraw,ImageFilter
OUT=sys.argv[1]
# ---- Texturen
rng=np.random.default_rng(7)
def tile_noise(n,oct_,s):
    r=np.random.default_rng(s); a=0; amp=1; t=0
    for o in range(oct_):
        k=8*2**o; g=r.random((k,k)); x=np.arange(n)*k/n; i=x.astype(int); f=x-i; f=f*f*(3-2*f); g0=g[i%k][:,i%k]; g1=g[(i+1)%k][:,i%k]; g2=g[i%k][:,(i+1)%k]; g3=g[(i+1)%k][:,(i+1)%k]; fy=f[:,None]; fx=f[None]
        a=a+amp*((g0*(1-fy)+g1*fy)*(1-fx)+(g2*(1-fy)+g3*fy)*fx); t+=amp; amp*=.55
    a=a/t; return (a-a.min())/np.ptp(a)
Image.fromarray((np.dstack([tile_noise(512,6,1),tile_noise(512,3,2),rng.random((512,512))])*255).astype('u1')).save(f'{OUT}/rauschen.png')
def leaves(seed,n,size,hue):
    r=np.random.default_rng(seed); im=Image.new('RGBA',(1024,1024),(70,95,35,0)); d=ImageDraw.Draw(im)
    for i in range(n):
        a=r.uniform(0,2*np.pi); q=390*np.sqrt(r.random()); x,y=512+q*np.cos(a),512+q*np.sin(a); L=size*r.uniform(.7,1.2); t=a+r.uniform(-1,1); w=L*.36; s=.55+.45*(i/n)+r.uniform(-.1,.1); c=tuple(int(k*s) for k in hue)
        u=np.array([np.cos(t),np.sin(t)]); v=np.array([-u[1],u[0]]); P=[np.array([x,y])+u*L*k+v*w*m for k,m in((-.5,0),(-.25,.75),(.05,1),(.3,.6),(.55,0),(.3,-.6),(.05,-1),(-.25,-.75))]; d.polygon([tuple(p) for p in P],fill=(*c,255)); d.line([tuple(P[0]),tuple(P[4])],fill=(*[int(k*1.18) for k in c],255),width=2)
    return im.resize((512,512),Image.LANCZOS)
leaves(1,300,62,(84,108,44)).save(f'{OUT}/laub.png')
# ---- Bäume
def tree(name,seed,h,blobs,ncard,csize,trunk=True):
    r=np.random.default_rng(seed); 
    if trunk:
        M=Mesh(name+'_Stamm'); 
        def limb(p,q,r0,r1,n=7):
            p,q=np.array(p,float),np.array(q,float); d=(q-p)/np.linalg.norm(q-p); u=np.cross(d,(1,.2,0)); u/=np.linalg.norm(u); w=np.cross(d,u); v=[c+(u*np.cos(t)+w*np.sin(t))*rr for c,rr in((p,r0),((p+q)/2+r.normal(0,.05,3),(r0+r1)/2),(q,r1)) for t in np.linspace(0,2*np.pi,n,endpoint=False)]
            o=M.raw(v,[(i*n+k,i*n+(k+1)%n,(i+1)*n+(k+1)%n,(i+1)*n+k) for i in range(2) for k in range(n)],'Rinde'); M._bev(o.data,0)
        fork=h*.42; limb((0,0,-.1),(r.normal(0,.08),r.normal(0,.08),fork),.030*h,.020*h)
        for (c,rad) in blobs: limb((0,0,fork*r.uniform(.8,1.0)),np.array(c)*[.8,.8,1],.015*h,.006*h,5)
        M.join()
    v=[];n=[];uv=[];f=[]; cen=np.mean([b[0] for b in blobs],0); W_=np.array([b[1]**2 for b in blobs]); W_=W_/W_.sum()
    for i in range(ncard):
        c,rad=blobs[r.choice(len(blobs),p=W_)]; di=r.normal(size=3); di/=np.linalg.norm(di); 
        if di[2]<-.55: di[2]*=-1
        p=np.array(c)+di*rad*np.array([1,1,.82])*r.uniform(.62,1.0); s=csize*r.uniform(.75,1.25)/2
        nn=di+r.normal(0,.55,3); nn/=np.linalg.norm(nn); a=np.cross(nn,r.normal(size=3)); a/=np.linalg.norm(a); b=np.cross(nn,a); k=len(v)
        for x,y in((-1,-1),(1,-1),(1,1),(-1,1)):
            q=p+a*s*x+b*s*y; v.append(q); m=(q-c)/rad*.6+(q-cen)/np.linalg.norm(q-cen)*.6+[0,0,.35]; n.append(m/np.linalg.norm(m)); uv.append(((x+1)/2,(y+1)/2))
        f.append((k,k+1,k+2,k+3))
    me=bpy.data.meshes.new(name+'_Laub'); me.from_pydata([tuple(p) for p in v],[],f); me.materials.append(MATS['Laub']); u=me.uv_layers.new(name='UVMap'); [setattr(u.data[l],'uv',uv[me.loops[l].vertex_index]) for l in range(len(me.loops))]; me.shade_smooth(); me.normals_split_custom_set_from_vertices([tuple(q) for q in n]); o=bpy.data.objects.new(name+'_Laub',me); bpy.context.scene.collection.objects.link(o); print(name,len(f)*2)
reset(); standard(); mat('Rinde',(.11,.075,.05),.95); mat('Laub',(.2,.3,.08),.8)
def crown(seed,h,R,k): r=np.random.default_rng(seed); return [((0,0,h*.68),R*.72)]+[((R*.52*np.cos(a),R*.52*np.sin(a),h*(.55+.25*r.random())),R*r.uniform(.45,.60)) for a in np.linspace(0,2*np.pi,k,endpoint=False)+r.random()]+[((0,0,h*.86),R*.45)]
tree('Linde',1,9.,crown(1,9.,3.1,6),620,1.15); tree('Ahorn',2,7.,crown(2,7.,2.7,5),480,1.05); tree('Birke',3,8.,[((0,0,4.2),1.35),((.3,.1,5.6),1.2),((-.2,.2,6.8),.9),((0,-.2,3.0),1.0)],420,.80)
tree('Busch',4,1.4,[((0,0,.55),.62),((.55,.1,.45),.48),((-.5,-.1,.48),.5)],170,.46,False)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.export_scene.gltf(filepath=f'{OUT}/pflanzen.glb',export_format='GLB',export_yup=True,export_animations=False,export_image_format='NONE')
# ---- Stadtmöbel
reset(); standard(); mat('Lampe',(.95,.85,.65),.3,0,(1,.78,.48)); mat('Mast',(.10,.11,.12),.5,.5); mat('Holz',(.24,.12,.055),.7); mat('Hydrantrot',(.55,.012,.01),.32); mat('Beton',(.36,.35,.33),.9); mat('Tonnengruen',(.03,.12,.05),.6); mat('Schild',(.02,.10,.50),.4)
M=Mesh('Laterne'); M.lathe((0,0,0),'z',[(.13,0),(.13,.5),(.075,.7),(.055,6.6),(.0005,6.62)],'Mast',10); M.tube((0,0,6.5),(0,1.3,6.75),.035,'Mast',8); M.box((0,1.45,6.76),(.24,.62,.10),'Mast',.03); M.box((0,1.47,6.70),(.18,.46,.03),'Lampe'); M.join()
M=Mesh('Hydrant'); M.lathe((0,0,0),'z',[(.17,0),(.17,.06),(.11,.08),(.10,.62),(.135,.64),(.135,.70),(.12,.72),(.12,.86),(.085,.95),(.03,.99),(.03,1.03),(.0005,1.03)],'Hydrantrot',18)
for s in(-1,1): M.lathe((0,0,.74),'x',[(.065,0),(.065,.17*s),(.078,.17*s),(.078,.22*s),(.0005,.23*s)],'Alu',14)
M.lathe((0,0,.52),'y',[(.055,0),(.055,.15),(.068,.15),(.068,.20),(.0005,.21)],'Alu',14); M.box((0,-.0,.30),(.215,.215,.05),'Weiss',.02); M.join()
M=Mesh('Bank')
for y in(-.16,0,.16): M.box((0,y,.45),(1.7,.11,.045),'Holz',.01)
for z in(.62,.78): M.box((0,-.25,z),(1.7,.04,.11),'Holz',.01)
for x in(-.65,.65): M.box((x,-.02,.22),(.07,.42,.44),'Beton',.01); M.box((x,-.24,.62),(.05,.04,.45),'Mast')
M.join(); M=Mesh('Muell'); M.lathe((0,0,0),'z',[(.21,0),(.24,.75),(.26,.76),(.26,.82),(.15,.90),(.0005,.90)],'Tonnengruen',14); M.join()
M=Mesh('Schild'); M.lathe((0,0,0),'z',[(.03,0),(.03,2.5),(.0005,2.5)],'Alu',8); M.box((0,.035,2.2),(.6,.02,.6),'Schild',.03); M.text('P',(0,.052,2.2),.40,'Weiss','+y'); M.join(); export(f'{OUT}/moebel.glb')
# ---- Autos, Front +y, Länge 4,3 bis 4,5 m
def car(name,L,rear,top):
    M=Mesh(name); f=L/2; W=1.80; h=W/2; wr=.33
    def ar(y,zb,r=.40,n=9): a0=np.arcsin((zb-wr)/r) if abs(zb-wr)<r else 0; return [(y+r*np.cos(k),wr+r*np.sin(k)) for k in np.linspace(a0,np.pi-a0,n)]
    ax,rx=f-.86,-f+.80; zb=.24; belt=.88
    M.prism([(f-.06,zb),(f,.42),(f-.03,.66),(f-.22,.76),(f-1.15,belt),(-f+(.0 if rear else .55),belt+.02),(-f+.05,belt),(-f,.60),(-f+.05,zb)]+ar(rx,zb)[::-1]+ar(ax,zb)[::-1],-h,h,'Lack',.07,3)
    a=f-1.15; b=-f+(.12 if rear else .55); ta=a-.75; tb=b+(.30 if rear else .62); z0=belt-.02
    def frus(zl,zh,ya,yb,ya2,yb2,w1,w2,m,bev): v=[(-w1,ya,zl),(w1,ya,zl),(w1,yb,zl),(-w1,yb,zl),(-w2,ya2,zh),(w2,ya2,zh),(w2,yb2,zh),(-w2,yb2,zh)]; o=M.raw(v,[(0,1,2,3),(4,7,6,5),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)],m); M._bev(o.data,bev,3)
    frus(z0,top-.03,a,b,ta,tb,h-.08,h-.24,'Glas',.05); k=.06; frus(top-.07,top,ta-k*.2,tb+k*.2,ta-.16,tb+.12,h-.235,h-.28,'Lack',.03)
    for s in(-1,1):
        P=lambda y0,y1,t:(s*(h-.08-.16*t+.006),y0+(y1-y0)*t,z0+(top-.05-z0)*t)
        for q in((a,ta),(b,tb)): M.tube(P(*q,0),P(*q,1),.035,'Lack',6)
        mid=(ta+tb)/2+.05; M.tube(P(mid,mid,0),P(mid,mid,1),.03,'Lack',6); M.tube(P(ta,ta,1),P(tb,tb,1),.03,'Lack',6)
        for y in(a-.05,mid,b+.35): M.tube((s*(h+.001),y,.36 if y==mid else .75),(s*(h+.001),y,belt),.005,'Schwarz',4)
        for y in(mid+.18,b+.75): M.box((s*(h+.01),y,.80),(.03,.17,.03),'Lack',.008)
        M.box((s*(h+.09),a-.30,.98),(.20,.12,.14),'Lack',.04,seg=2)
        M.box((s*(h-.27),f-.055,.62),(.36,.10,.13),'Scheinwerfer',.03,seg=2); M.box((s*(h-.20),-f+.03,.74),(.26,.08,.16),'Ruecklicht',.02)
        for y in(ax,rx):
            pr=[(.2,-.1),(.31,-.1),(wr,-.07),(wr,.07),(.31,.1),(.235,.1),(.225,.06),(.08,.085),(.0005,.09)]; M.lathe((s*(h-.12),y,wr),'x',[(r,q*s) for r,q in pr[:5]],'Gummi',22); M.lathe((s*(h-.12),y,wr),'x',[(r,q*s) for r,q in pr[4:]],'Alu',14)
            for t in np.linspace(0,2*np.pi,5,endpoint=False): M.box((s*(h-.035),y+.15*np.cos(t),wr+.15*np.sin(t)),(.012,.06,.06),'Schwarz')
    M.box((0,f-.02,.46),(1.05,.05,.14),'Schwarz',.015); M.box((0,f-.0,.35),(.50,.03,.10),'Weiss'); M.box((0,-f+.0,.62),(.50,.03,.10),'Weiss'); M.box((0,0,.26),(W-.3,L-.8,.12),'Schwarz'); M.join()
reset(); standard(); car('Limousine',4.3,False,1.42); car('Kombi',4.3,True,1.47); export(f'{OUT}/autos.glb')
