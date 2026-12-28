"""Fahrerhaus und gemeinsame Fahrzeugteile. Gewölbte Flächen entstehen aus Höhenprofilen, Türen und Fenster werden ausgeschnitten."""
import os
from teile import *
from scipy.interpolate import PchipInterpolator as Curve
WR=.50; T=.05

def boolean(o,c,op,keep=False):
    m=o.modifiers.new('b','BOOLEAN'); m.object=c; m.operation=op; m.solver='EXACT'; m.material_mode='TRANSFER'; bpy.context.view_layer.objects.active=o; bpy.ops.object.modifier_apply(modifier='b')
    if not keep: bpy.data.objects.remove(c)
    return o
def copy(o):
    n=o.copy(); n.data=o.data.copy(); bpy.context.scene.collection.objects.link(n); return n
def spread(a,b,r,n):
    """Stützstellen mit dichter Folge an den runden Ecken."""
    r=max(r,1e-3); e=r*(1-np.cos(np.linspace(0,np.pi/2,6))); return np.unique(np.round(np.r_[a+e,np.linspace(a+r,b-r,n),b-e],5))

class Cab:
    """Kabine: vorn, seitlich und oben gewölbt. f Bug, h halbe Breite, yb Rückwand, top Dachhöhe."""
    def __init__(s,f,h,yb,top):
        s.f,s.h,s.yb,s.top=f,h,yb,top; w=1.62; t=top-.24; s.sill=w; s.head=t
        s.F=Curve([.40,.95,1.20,1.50,w,t,top-.10,top-.03,top],[f-.03,f-.02,f,f-.01,f-.035,f-.27,f-.34,f-.46,f-.66])
        s.H=Curve([.40,1.0,1.55,t,top-.12,top-.04,top],[h-.01,h,h,h-.075,h-.12,h-.20,h-.36])
        s.R=Curve([.40,1.2,w,t,top],[.24,.26,.30,.30,.34])
    def front(s,x,z,o=0):
        r=s.R(z); d=np.clip(abs(x)-(s.H(z)-r),0,r*.999); return np.array((x,s.F(z)-(r-np.sqrt(r*r-d*d))+o,z))
    def side(s,g,y,z,o=0):
        r=s.R(z); d=np.clip(y-(s.F(z)-r),0,r*.98); return np.array((g*(s.H(z)-(r-np.sqrt(r*r-d*d))+o),y,z))
    def outline(s,z,t=0):
        h,f,r=s.H(z)-t,s.F(z)-t,s.R(z)-t; a=np.linspace(0,np.pi/2,8); q=[(h,y) for y in np.linspace(s.yb+t,f-r,7)[:-1]]+[(h-r+r*np.cos(k),f-r+r*np.sin(k)) for k in a]
        return [(x,y,z) for x,y in q]+[(0,f,z)]+[(-x,y,z) for x,y in q[::-1]]
    def solid(s,M,zs,m,t=0,cap=None):
        L=[s.outline(min(z,s.top),t) for z in zs]; L=[[(x,y,z) for x,y,_ in o] for o,z in zip(L,zs)]; n=len(L[0]); v=sum(L,[]); k=len(L)
        o=M.raw(v,[tuple(range(n)),tuple(range((k-1)*n,k*n))]+[(i*n+j,i*n+(j+1)%n,(i+1)*n+(j+1)%n,(i+1)*n+j) for i in range(k-1) for j in range(n)],m); M._bev(o.data,0); return o
    def pt(s,g): return (lambda p,z,o=0:s.front(p,z,o)) if g==0 else (lambda p,z,o=0:s.side(g,p,z,o))

class Shape:
    """Fläche auf der Kabine zwischen p0 und p1, unten lo(p), oben hi(p), mit runden Ecken."""
    def __init__(s,cab,g,p0,p1,lo,hi,r=.05,n=12):
        s.a=(cab,g,p0,p1,lo,hi,r,n); s.S=cab.pt(g); fn=lambda q:q if callable(q) else (lambda p:q)
        s.g=g; s.p=spread(p0,p1,r,n); d=np.minimum(s.p-p0,p1-s.p); c=np.where(d<r,r-np.sqrt(np.maximum(0,r*r-(r-np.minimum(d,r))**2)),0); s.lo=np.array([fn(lo)(p) for p in s.p])+c; s.hi=np.array([fn(hi)(p) for p in s.p])-c
    def grow(s,e):
        c,g,a,b,lo,hi,r,n=s.a; fn=lambda q:q if callable(q) else (lambda p:q); return Shape(c,g,a-e,b+e,lambda p:fn(lo)(np.clip(p,a,b))-e,lambda p:fn(hi)(np.clip(p,a,b))+e,max(r+e,.004),n)
    def grid(s,o,m): return [s.S(p,z,o) for p,a,b in zip(s.p,s.lo,s.hi) for z in np.linspace(a,b,m)]
    def patch(s,M,mat,o=.004,m=7):
        n=len(s.p); f=[(i*m+j,(i+1)*m+j,(i+1)*m+j+1,i*m+j+1) for i in range(n-1) for j in range(m-1)]
        flip=s.g==0 or s.g<0; return M.raw(s.grid(o,m),[q[::-1] if flip else q for q in f],mat)
    def cutter(s,M,out=.10,inn=-.30,m=7,mat='Schwarz'):
        n=len(s.p); k=n*m; v=s.grid(out,m)+s.grid(inn,m); q=[(i*m+j,(i+1)*m+j,(i+1)*m+j+1,i*m+j+1) for i in range(n-1) for j in range(m-1)]
        f=q+[tuple(a+k for a in t[::-1]) for t in q]; rim=[i*m for i in range(n)]+[(n-1)*m+j for j in range(1,m)]+[i*m+m-1 for i in range(n-2,-1,-1)]+[j for j in range(m-2,0,-1)]
        f+=[(a,b,b+k,a+k) for a,b in zip(rim,rim[1:]+rim[:1])]; o=M.raw(v,f,mat); M._bev(o.data,0); M.o.remove(o); return o
    def loop(s,o): return [s.S(p,z,o) for p,z in zip(s.p,s.lo)]+[s.S(p,z,o) for p,z in zip(s.p[::-1],s.hi[::-1])]
    def ring(s,M,e,mat,o=.006):
        a,b=s.loop(o),s.grow(e).loop(o); n=len(a); f=[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)]; flip=not(s.g==0 or s.g<0)
        return M.raw(a+b,[q[::-1] if flip else q for q in f],mat)

def arch_z(y,yc,r,base): d=r*r-(y-yc)**2; return max(base,WR+np.sqrt(d)) if d>0 else base
def arch_trim(M,s,x,yc,r,zb,w=.05,m='Schwarz'):
    a0=np.arcsin(np.clip((zb-WR)/r,-1,1)); t=np.linspace(a0,np.pi-a0,20); v=[]
    for k in t:
        for rr,xx in((r-.01,x-.10),(r-.01,x+.018),(r+w,x+.014),(r+w,x-.02)): v.append((s*xx,yc+rr*np.cos(k),WR+rr*np.sin(k)))
    n=len(t); f=[(4*i+j,4*i+(j+1)%4,4*i+4+(j+1)%4,4*i+4+j) for i in range(n-1) for j in range(4)]+[(0,1,2,3),(4*n-4,4*n-3,4*n-2,4*n-1)]; o=M.raw(v,f,m); M._bev(o.data,0)
def well(M,yc,r,h):
    """Dunkler Radkasten."""
    t=np.linspace(-.35,np.pi+.35,18); v=[]
    for k in t: v+=[(x,yc+r*np.cos(k),WR+r*np.sin(k)) for x in(h-.02,h-.80)]
    for s in(-1,1): M.raw([(s*x,y,z) for x,y,z in v],[(2*i,2*i+1,2*i+3,2*i+2) if s<0 else (2*i,2*i+2,2*i+3,2*i+1) for i in range(17)],'Unterboden')
    
def wheel(name,dual,tw=.29):
    """Rechtes Rad um den Ursprung, außen bei +x."""
    M=Mesh(name)
    for off in((0,-.33) if dual else (0,)):
        pr=[(.285,-tw/2+.02),(.36,-tw/2),(.44,-tw/2+.005),(.480,-tw/2+.03),(.497,-tw/2+.055),(.5,-.03),(.492,-.028),(.492,-.018),(.5,-.016),(.5,.016),(.492,.018),(.492,.028),(.5,.03),(.497,tw/2-.055),(.480,tw/2-.03),(.44,tw/2-.005),(.36,tw/2),(.305,tw/2-.005),(.285,tw/2-.02)]
        M.lathe((off,0,0),'x',pr,'Gummi',40)
        for k in np.linspace(0,2*np.pi,44,endpoint=False):
            for g in(-1,1): M.box((off+g*(tw/2-.045),.4935*np.cos(k),.4935*np.sin(k)),(.05,.020,.012),'Gummi',rot=('X',k+np.pi/2)) if not dual or off==0 else None
    e=tw/2
    d=-.15 if dual else -.015    # Felgenschüssel: hinten tief, vorn gewölbt
    M.lathe((0,0,0),'x',[(.292,e-.012),(.285,e-.002),(.272,e-.004),(.262,e-.05),(.250,e+d-.04),(.225,e+d-.012),(.17,e+d),(.150,e+d)],'Felge',36); M.lathe((0,0,0),'x',[(.262,-e+.02),(.25,e+d-.05),(.0005,e+d-.06)],'Schwarz',24)
    for k in np.linspace(0,2*np.pi,8,endpoint=False): c,s=np.cos(k+.39)*.212,np.sin(k+.39)*.212; M.lathe((0,c,s),'x',[(.026,e+d-.004),(.026,e+d+.0015),(.0005,e+d+.0015)],'Schwarz',10)
    hub=[(.155,e+d-.01),(.152,e+d+.012),(.135,e+d+.02)]+([(.125,e+d+.09),(.118,e+d+.13),(.095,e+d+.145),(.0005,e+d+.15)] if dual else [(.10,e+d+.028),(.092,e+d+.06),(.075,e+d+.075),(.0005,e+d+.08)]); M.lathe((0,0,0),'x',hub,'Felge',28)
    for k in np.linspace(0,2*np.pi,10,endpoint=False): c,s=np.cos(k)*.143,np.sin(k)*.143; M.lathe((0,c,s),'x',[(.0145,e+d+.0),(.0145,e+d+.042),(.009,e+d+.05),(.0005,e+d+.05)],'Chrom',6)
    M.tube((e-.006,.0,.275),(e+.01,.0,.25),.006,'Schwarz',5); return M.join()

def seat(M,x,y,z,m='Sitz'):
    M.box((x,y,z+.08),(.50,.48,.16),m,.05,seg=2); M.box((x,y-.26,z+.46),(.48,.13,.70),m,.05,rot=('X',.12),seg=2); M.box((x,y-.31,z+.90),(.28,.10,.20),m,.04,seg=2); M.box((x,y,z-.12),(.36,.36,.24),'Schwarz')

def horns(M,y,z,x=0):
    for i,l in enumerate((.42,.36,.46,.32)):
        X=x-.18+i*.12; M.lathe((X,y-.1,z+.075),'y',[(.014,-l*.35),(.018,l*.25),(.032,l*.5),(.058,l*.62),(.060,l*.63),(.02,l*.55)],'Chrom',12); M.box((X,y,z+.03),(.03,.05,.06),'Schwarz')

def chevrons(M,cx,y,z0,z1,w,s):
    """Schräge Warnstreifen am Heck in Leuchtgelb und Leuchtrot."""
    st=.17; n=int((z1-z0+w)/st)+2; M.box((cx,y+.004,(z0+z1)/2),(w,.008,z1-z0),'Leuchtgelb')
    for i in range(0,n,2):
        b=z0-w+i*st; P=[(-w/2,b if s>0 else b+w),(w/2,b+w if s>0 else b),(w/2,(b+w if s>0 else b)+st),(-w/2,(b if s>0 else b+w)+st)]
        for ax_,lim,sg in((1,z0,1),(1,z1,-1)):
            Q=[]
            for p,q in zip(P,P[1:]+P[:1]):
                ip,iq=sg*(p[1]-lim)>=0,sg*(q[1]-lim)>=0
                if ip: Q.append(p)
                if ip!=iq: k=(lim-p[1])/(q[1]-p[1]); Q.append((p[0]+k*(q[0]-p[0]),lim))
            P=Q
            if not P: break
        if len(P)>2: M.raw([(cx+p,y-.003,z) for p,z in P],[tuple(range(len(P)))],'Leuchtrot')

def finish(name,path,out,separate=(),wheels=(),size=2048):
    """Gemeinsame Verschattungskarte über alle Teile, danach Ausgabe."""
    objs=[o for o in bpy.data.objects if o.type=='MESH']; sc=bpy.context.scene
    away={o.name:o.location.copy() for o in objs if o.name in separate}
    for i,n in enumerate(away): bpy.data.objects[n].location=(20+4*i,0,1)
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objs]; bpy.context.view_layer.objects.active=objs[0]
    for o in objs:
        while o.data.uv_layers: o.data.uv_layers.remove(o.data.uv_layers[0])
        o.data.uv_layers.new(name='UV')
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=np.radians(66),island_margin=.0012,area_weight=0.,scale_to_bounds=False); bpy.ops.object.mode_set(mode='OBJECT')
    img=bpy.data.images.new('v',size,size); img.generated_color=(1,1,1,1)
    for m in bpy.data.materials:
        if m.node_tree: nd=m.node_tree.nodes.new('ShaderNodeTexImage'); nd.image=img; m.node_tree.nodes.active=nd
    bpy.ops.mesh.primitive_plane_add(size=60); ground=bpy.context.object; glass=MATS['Scheibe']
    if not sc.world: sc.world=bpy.data.worlds.new('w')
    sc.world.light_settings.distance=1.1; sc.render.engine='CYCLES'; sc.cycles.samples=int(os.environ.get('PROBEN',32)); sc.cycles.device='CPU'; sc.render.bake.margin=3; sc.render.bake.use_clear=True
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objs]; bpy.context.view_layer.objects.active=objs[0]; bpy.ops.object.bake(type='AO')
    a=np.empty(size*size*4,np.float32); img.pixels.foreach_get(a); a=a.reshape(size,size,4)[::-1,:,0]; bpy.data.objects.remove(ground)
    from PIL import Image,ImageFilter
    im=Image.fromarray((np.clip(.18+.82*np.clip(a,0,1)**.85,0,1)*255).astype('u1')).filter(ImageFilter.MedianFilter(3)); im.save(f'{out}/{name}_schatten.png')
    for n,l in away.items(): bpy.data.objects[n].location=l
    for m in bpy.data.materials:
        for nd in [n for n in m.node_tree.nodes if n.type=='TEX_IMAGE'] if m.node_tree else []: m.node_tree.nodes.remove(nd)
    print(name,sum(len(o.data.polygons) for o in objs)); export(path,True)
def part(M,origin):
    o=M.join(); o.data.transform(Matrix.Translation(-Vector(origin))); o.location=origin; return o
