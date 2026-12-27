"""Skelett, Gewichte, Strahlrohr, Atemschutzgerät und Zivilpersonen; schreibt glb-Dateien."""
import os,sys; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import body as BD
from pose import *
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from scipy.spatial import cKDTree
from PIL import Image
OUT=sys.argv[1]; TEXDIR=A+'textures/'
BONES=[('Hueften',None,'root'),('Bauch','Hueften','spine04'),('Brust','Bauch','spine02'),('Hals','Brust','neck01'),('Kopf','Hals','head')]
for s in 'LR': BONES+=[(f'Oberarm{s}','Brust',f'upperarm01.{s}'),(f'Unterarm{s}',f'Oberarm{s}',f'lowerarm01.{s}'),(f'Hand{s}',f'Unterarm{s}',f'wrist.{s}'),(f'Oberschenkel{s}','Hueften',f'upperleg01.{s}'),(f'Unterschenkel{s}',f'Oberschenkel{s}',f'lowerleg01.{s}'),(f'Fuss{s}',f'Unterschenkel{s}',f'foot.{s}')]
IDX={b[0]:i for i,b in enumerate(BONES)}; SRCB={b[2]:i for i,b in enumerate(BONES)}
def group():
    G=np.zeros((NB,len(BONES)))
    for i,b in enumerate(bones):
        n=b['name']
        while n not in SRCB: n=bones[bi[n]]['parent'] or 'root'
        G[i,SRCB[n]]=1
    return G
GR=group()
def jp(FKM,k):
    M=FKM[bi[k]]; j=J[f'{k}____head']; return Z((M[:3,:3]@j+M[:3,3])[None])[0]
def armature(FKM,dz,name):
    a=bpy.data.armatures.new(name); o=bpy.data.objects.new(name,a); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.objects.active=o; bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.ops.object.mode_set(mode='EDIT')
    for n,p,k in BONES:
        e=a.edit_bones.new(n); h=jp(FKM,k)+[0,0,dz]; e.head=h; e.tail=h+np.array([0,0,.08])
        if p: e.parent=a.edit_bones[p]
    bpy.ops.object.mode_set(mode='OBJECT'); return o
def bindw(o,W,arm):
    for n in IDX: o.vertex_groups.new(name=n)
    W=W.copy(); s=np.sort(W,1)[:,-4][:,None]; W[W<s]=0; W[W<.02]=0; W/=W.sum(1,keepdims=True)
    for v,b in zip(*np.nonzero(W)): o.vertex_groups[int(b)].add([int(v)],float(W[v,b]),'REPLACE')
    m=o.modifiers.new('a','ARMATURE'); m.object=arm; o.parent=arm
def co(o): a=np.empty(len(o.data.vertices)*3); o.data.vertices.foreach_get('co',a); return a.reshape(-1,3)
def seto(o,v): o.data.vertices.foreach_set('co',v.ravel()); o.data.update()
def sel(objs):
    bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in objs]; bpy.context.view_layer.objects.active=objs[0]
def join(objs,name): sel(objs); bpy.ops.object.join(); o=bpy.context.view_layer.objects.active; o.name=name; o.data.name=name; return o
def export(path,objs):
    sel(objs); bpy.ops.export_scene.gltf(filepath=path,use_selection=True,export_format='GLB',export_yup=True,export_apply=False,export_materials='PLACEHOLDER',export_image_format='NONE',export_animations=False,export_tangents=True,export_vertex_color='ACTIVE',export_skins=True,export_influence_nb=4,export_all_influences=False,export_def_bones=False)
# ---------- einfache Körper mit Vertexfarben (rgb linear, a=Metall)
class Parts:
    def __init__(s): s.v=[];s.f=[];s.c=[];s.n=0
    def add(s,v,f,c): s.v.append(np.asarray(v,float)); s.f+= [tuple(int(i)+s.n for i in q) for q in f]; s.c.append(np.tile(np.append(c,0.)[:4] if len(c)==3 else c,(len(v),1))); s.n+=len(v)
    def lathe(s,o,d,prof,c,n=16):
        d=np.array(d,float); d/=np.linalg.norm(d); x=np.cross((0,0,1) if abs(d[2])<.9 else (0,1,0),d); x/=np.linalg.norm(x); y=np.cross(d,x); a=np.linspace(0,2*np.pi,n,endpoint=False)
        for (r0,h0),(r1,h1) in zip(prof[:-1],prof[1:]):
            v=[np.array(o)+x*r*np.cos(t)+y*r*np.sin(t)+d*h for r,h in((r0,h0),(r1,h1)) for t in a]; s.add(v,[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)],c)
    def tube(s,P,r,c,n=8):
        P=np.asarray(P,float); T=np.gradient(P,axis=0); T/=np.linalg.norm(T,axis=1,keepdims=True); u=np.cross(T[0],(0,0,1.)); u=u if np.linalg.norm(u)>.1 else np.cross(T[0],(1.,0,0)); R=[]
        a=np.linspace(0,2*np.pi,n,endpoint=False)
        for p,t in zip(P,T): u=u-t*(u@t); u/=np.linalg.norm(u); w=np.cross(t,u); R.append([p+(u*np.cos(k)+w*np.sin(k))*r for k in a])
        m=len(P); s.add(np.array(R).reshape(-1,3),[(i*n+k,i*n+(k+1)%n,(i+1)*n+(k+1)%n,(i+1)*n+k) for i in range(m-1) for k in range(n)],c)
    def obj(s,name):
        m=bpy.data.meshes.new(name); m.from_pydata([tuple(p) for p in np.concatenate(s.v)],[],s.f); m.update(); at=m.color_attributes.new('Farbe','FLOAT_COLOR','POINT'); at.data.foreach_set('color',np.concatenate(s.c).astype('f').ravel()); m.color_attributes.active_color=at; m.shade_smooth()
        o=bpy.data.objects.new(name,m); bpy.context.scene.collection.objects.link(o); mt=bpy.data.materials.get('Geraet') or bpy.data.materials.new('Geraet'); m.materials.append(mt); return o
BLK=(.012,.012,.014); MET=(.55,.55,.57,1.); RED=(.55,.015,.005)
def cat(P,n=5):
    P=np.array(P,float); P=np.vstack([2*P[0]-P[1],P,2*P[-1]-P[-2]]); o=[]
    for i in range(1,len(P)-2):
        a,b,c,d=P[i-1:i+3]
        for t in np.linspace(0,1,n,endpoint=False): o.append(.5*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*b-a-3*c+d)*t**3))
    return np.array(o+[P[-2]])
bpy.ops.wm.open_mainfile(filepath=f'{OUT}/low.blend')
B=np.unique(F); P1=pose(1); FKM=fk(P1); post=Z(skin(V[B],S[B],P1)); GW=S[B]@GR; tree=cKDTree(post)
gz=-.8423; dz=-gz
PARTS=['jacket','trousers','head','helmet','boots','soles','gloves','guard','hood','hoodrim','strap','black','grey','metal','accent','lens','eyes']
arm=armature(FKM,dz,'Skelett')
legs=[i for n,i in IDX.items() if n[:4] in('Ober','Unte','Fuss') and 'arm' not in n]
objs=[]
for o in [q for q in bpy.data.objects if q.type=='MESH']:
    if o.name.startswith('lo_strahlrohr'): bpy.data.objects.remove(o); continue
    n=PARTS[o['part']]; p=co(o); d,i=tree.query(p,k=6); w=1/(d+.004); W=(GW[i]*w[...,None]).sum(1)/w.sum(1,keepdims=True)
    one=lambda b:np.tile(np.eye(len(BONES))[IDX[b]],(len(p),1))
    if n in('helmet','guard','lens','eyes','head'): W=one('Kopf')
    if n in('black','metal','strap','grey','accent'): W=np.where((p[:,2]>.715)[:,None],one('Kopf'),one('Brust'))
    if n=='hoodrim': W=one('Kopf')
    if n=='jacket':
        k=W[:,legs].sum(1)*.45; W[:,legs]*=.55; W[:,0]+=k
        b=open(f'{sys.argv[2]}/jacket.bin','rb').read(); N=int(np.frombuffer(b[:4],'<i4')[0]); hv=np.frombuffer(b,'<f4',N*3,8).reshape(-1,3); aw=np.frombuffer(b,'<f4',N*4,8+N*40).reshape(-1,4)[:,3]
        dd,ii=cKDTree(np.stack([hv[:,0],-hv[:,2],hv[:,1]],1)).query(p,k=4); sl=aw[ii].mean(1)
        low=[IDX[q+t] for q in('Unterarm','Hand') for t in 'LR']; W[np.ix_(sl<.6,low)]=0; up=[IDX['OberarmL'],IDX['OberarmR']]; W[:,up]*=np.where((sl<.5)&(p[:,2]<.40),0,1)[:,None]
        W[np.ix_(sl>.6,[0,1]+legs)]=0; z0=W.sum(1)<.05; h=np.clip((p[:,2]-.10)/.18,0,1); W[z0]=0; W[z0,0]=(1-h)[z0]; W[z0,1]=h[z0]; W/=W.sum(1,keepdims=True)
    if n=='trousers':
        W[:,[i for q,i in IDX.items() if 'arm' in q or 'Hand' in q]]=0; z0=W.sum(1)<.05; W[z0,0]=1; W/=W.sum(1,keepdims=True)
    if n in('soles','boots'):
        s=p[:,0]>0; foot=np.where(s[:,None],one('FussL'),one('FussR')); shin=np.where(s[:,None],one('UnterschenkelL'),one('UnterschenkelR')); k=np.clip((p[:,2]-gz-.12)/.10,0,1)[:,None]; W=foot*(1-k)+shin*k
    seto(o,p+[0,0,dz]); bindw(o,W,arm); objs.append(o)
JK=next(o for o in objs if o.name=='lo_figur_jacket'); jv=co(JK); bv=BVHTree.FromPolygons([tuple(p) for p in jv],[tuple(q.vertices) for q in JK.data.polygons])
fig=join(objs,'Einsatzkraft'); fig.data.materials.clear(); fig.data.materials.append(bpy.data.materials['Einsatzkraft']); print('Figur',len(fig.data.polygons),len(fig.data.vertices))
def solid(P,name,b): o=P.obj(name); bindw(o,np.tile(np.eye(len(BONES))[IDX[b]],(len(o.data.vertices),1)),arm); print(name,len(o.data.polygons)); return o
# Strahlrohr in der rechten Faust
jq=lambda k,e='head':(lambda M:Z((M[:3,:3]@J[f'{k}____{e}']+M[:3,3])[None])[0])(FKM[bi[k]])+[0,0,dz]
lat=jq('finger2-1.R')-jq('finger5-1.R'); lat/=np.linalg.norm(lat); cen=np.mean([jq(f'finger{i}-1.R') for i in(2,3,4,5)],0)*.42+np.mean([jq(f'finger{i}-2.R','tail') for i in(2,3,4,5)],0)*.58
fw=np.array([.12,-1,.10]); fw/=np.linalg.norm(fw); up=lat-fw*(fw@lat); up/=np.linalg.norm(up); ax=cen+lat*.078; sd=np.cross(fw,up)
N=Parts(); N.tube([cen-lat*.055,cen,ax],.0165,BLK,10); N.lathe(ax,fw,[(.021,-.055),(.021,.05),(.027,.056),(.027,.115),(.034,.122),(.036,.165),(.030,.172),(.026,.15),(.0005,.15)],BLK); N.lathe(ax,fw,[(.0275,.075),(.030,.077),(.030,.091),(.0275,.093)],RED)
N.lathe(ax,-fw,[(.021,.055),(.030,.06),(.034,.07),(.034,.082),(.030,.098),(.026,.118),(.020,.119)],MET); N.tube(cat([ax+sd*.024,ax+sd*.030+up*.03-fw*.015,ax+sd*.018+up*.058-fw*.03,ax-sd*.018+up*.058-fw*.03,ax-sd*.030+up*.03-fw*.015,ax-sd*.024],4),.0055,RED,6)
b0=ax-fw*.115; N.tube(cat([b0,b0-fw*.06,b0+np.array([-.02,.16,-.06]),b0+np.array([-.03,.27,-.25])],5),.024,(.70,.50,.02),10); noz=solid(N,'Strahlrohr','HandR'); print('Muendung (godot)',(ax+fw*.17)[[0,2,1]]*[1,1,-1],'Richtung',fw[[0,2,1]]*[1,1,-1])
# Atemschutz: Flasche, Trage, Gurte, Maske
A=Parts(); back=lambda x,z:(lambda h:np.array(h[0]))(bv.ray_cast(Vector((x,.6,z)),Vector((0,-1,0))))
zc=1.24; yb=max(back(x,z)[1] for x in(-.08,0,.08) for z in(1.08,1.2,1.32))
R=.078; cy=yb+.035+R; A.lathe((0,cy,.985),(0,0,1),[(.0005,0),(.045,.004),(.068,.02),(R,.05),(R,.40)],(.62,.40,.01),20); A.lathe((0,cy,.985),(0,0,1),[(R,.40),(.066,.445),(.040,.475),(.018,.485),(.018,.5)],(.62,.40,.01),20); A.lathe((0,cy,.985),(0,0,1),[(R+.001,.15),(R+.001,.185)],(.5,.5,.5),20); A.lathe((0,cy,.985),(0,0,1),[(R+.003,.30),(R+.004,.33)],BLK,20)
A.lathe((0,cy,.945),(0,0,1),[(.0005,0),(.024,0),(.024,.03),(.016,.05)],BLK,12); A.lathe((0,cy,.955),(1,0,0),[(.012,-.07),(.012,.05),(.0005,.05)],MET,10)
def bx(o,s,c,P=A):
    o=np.array(o);s=np.array(s)/2; e=min(s)*.35; v=[];
    for sx in(-1,1):
        for sy in(-1,1):
            for sz in(-1,1): v.append(o+s*[sx,sy,sz])
    for q in((0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)): P.add([v[i] for i in q],[(0,1,2,3)],c)
bx((0,yb+.018,1.20),(.20,.03,.46),BLK); bx((0,yb+.02,1.01),(.26,.035,.09),BLK)
cc=np.array([0,-.0,1.22])
for sg in(1,-1):
    x=.098*sg; pts=[]; 
    for th in np.linspace(-.25,np.pi*.93,22):   # vorn unten -> über die Schulter -> hinten
        di=np.array([0,-np.cos(th),np.sin(th)]); ce=np.array([x,0,1.18]); h=bv.ray_cast(Vector(ce+di*.8),Vector(-di)); pts.append((np.array(h[0]) if h[0] else ce+di*.15,di))
    P0=np.array([p for p,_ in pts]); 
    for _ in range(2): P0[1:-1]=(P0[:-2]+2*P0[1:-1]+P0[2:])/4
    D=np.array([d for _,d in pts]); L=[]
    for p,d in zip(P0,D): L+= [p+d*.004-[.024,0,0],p+d*.020-[.02,0,0],p+d*.020+[.02,0,0],p+d*.004+[.024,0,0]]
    A.add(L,[(i*4+k,i*4+k+1,i*4+k+5,i*4+k+4) for i in range(len(P0)-1) for k in range(3)],BLK); q=P0[6]+D[6]*.021; bx(q,(.05,.012,.03),(.45,.45,.47,1.))
w=[]
for a in np.linspace(0,2*np.pi,29)[:-1]:
    di=np.array([np.sin(a),-np.cos(a),0]); h=bv.ray_cast(Vector(np.array([0,.0,1.03])+di*.26),Vector(-di)); r=np.linalg.norm(np.array(h[0])[:2]) if h[0] else .16; w+=[di*(r+.003)+[0,0,1.006],di*(r+.016)+[0,0,1.010],di*(r+.016)+[0,0,1.050],di*(r+.003)+[0,0,1.054]]
A.add(w,[(i*4+k,i*4+k+1,((i+1)%28)*4+k+1,((i+1)%28)*4+k) for i in range(28) for k in range(3)],BLK)
scba=solid(A,'Atemschutz','Brust')
M=Parts(); H=lambda p:(lambda q,MM:Z(q@MM[:3,:3].T+MM[:3,3]))(np.asarray(p)@np.array([[1,0,0],[0,0,-1],[0,1,0]],float)*10,FKM[bi['head']])+[0,0,dz]
u=np.linspace(-1.25,1.25,15); v=np.linspace(-1,1,11); g=[]
for a in u:
    for b in v: k=np.sqrt(max(0,1-(b*.80)**2)); g.append([.074*np.sin(a)*(.55+.45*k),-.052-.105*np.cos(a)*(.6+.4*k)-.012*(b<-.2),.796+.084*b])
M.add(H(np.array(g)),[(i*11+j,(i+1)*11+j,(i+1)*11+j+1,i*11+j+1) for i in range(14) for j in range(10)],(.02,.026,.03,.0))
rim=[H(np.array([g[i*11+j]]))[0] for i,j in [(i,0) for i in range(15)]+[(14,j) for j in range(1,11)]+[(i,10) for i in range(13,-1,-1)]+[(0,j) for j in range(9,-1,-1)]]; M.tube(rim,.008,BLK,6)
o0=H(np.array([[0,-.158,.752]]))[0]; M.lathe(o0,(0,-1,-.25),[(.036,-.03),(.036,.012),(.030,.026),(.0005,.028)],BLK,14); M.tube(cat([o0+[0,-.02,-.01],o0+[.09,-.03,-.10],o0+[.12,.02,-.22],P0[6]+[.196,-.02,-.06]],6),.011,BLK,8)
mask=solid(M,'Maske','Kopf')
export(f'{OUT}/einsatzkraft.glb',[arm,fig,noz,scba,mask])
# ---------- Zivilpersonen
base=ba['positions'].reshape(-1,3).astype(float)
def civ(name,W_,outfit,hair,skin_,haircol,eyes):
    bpy.ops.wm.read_factory_settings(use_empty=True); V[:]=base
    for n,w in W_.items(): i,d=target(n); V[i]+=d*w
    J.clear(); J.update({k:V[v].mean(0) for k,v in bm['joints'].items()}); K=fk(P1); dz=0; meshes=[]
    imgs=[]; low=0
    for key,f,tex in(('o',f'proxies/outfit_{outfit}.pack',f'outfit_{outfit}.jpg'),('h',f'proxies/hair_{hair}.pack',f'hair_{hair}.png'),('e','proxies/eyes_low-poly.pack',f'eyes_{eyes}.png')):
        p,r,w,a=fit(f); sk=np.einsum('vk,vkb->vb',w,S[r]); sk=np.clip(sk,0,None); sk/=sk.sum(1,keepdims=True)
        meshes.append((key,Z(skin(p,sk,P1)),a['faceVerts'].reshape(-1,4),a['faceUVs'].reshape(-1,4),a['uvs'].reshape(-1,2),sk@GR,p)); imgs.append((key,tex))
    B=np.unique(F); bp=Z(skin(V,S,P1)); hw=(S@GR)[:,IDX['Kopf']]; d,_=cKDTree(meshes[0][6]).query(V); hide=(d<.35)&(hw<.3); hands=(S@GR)[:,[IDX['HandL'],IDX['HandR']]].sum(1)>.6
    q=np.all(~hide[F]|hands[F],1)&((hw[F].mean(1)>.02)|hands[F].all(1)|((S@GR)[:,[IDX['UnterarmL'],IDX['UnterarmR']]].sum(1)[F].min(1)>.5)); meshes.append(('s',bp,F[q],FU[q],UV,S@GR,V)); imgs.append(('s',f'skin_{skin_}.jpg'))
    foot=min(m[1][np.unique(m[2][m[2]>=0].ravel() if m[2].dtype.kind=='i' else m[2].ravel()),2].min() for m in meshes); dz=-foot
    AT=Image.new('RGBA',(2048,2048)); Q=dict(o=(0,0),s=(1,0),h=(0,1),e=(1,1))
    for k,t in imgs:
        im=Image.open(TEXDIR+t).convert('RGBA').resize((1024,1024),Image.LANCZOS)
        if k=='h':
            a=np.asarray(im,'f'); g=a[...,:3].mean(-1,keepdims=True)/max(1,a[...,:3][a[...,3]>128].mean()); im=Image.fromarray(np.dstack([np.clip(np.array(haircol)*g*255,0,255),a[...,3]]).astype('u1'))
        elif k=='e': a=np.asarray(im).copy(); a[...,3]=np.where(a[...,3]>90,255,0); im=Image.fromarray(a)
        AT.paste(im,(Q[k][0]*1024,Q[k][1]*1024))
    AT.save(f'{OUT}/{name}.png'); arm=armature(K,dz,'Skelett'); os_=[]
    for k,v,f,fu,uv,W,_ in meshes:
        used=np.unique(f); mp=-np.ones(len(v),int); mp[used]=np.arange(len(used)); me=bpy.data.meshes.new(k); me.from_pydata([tuple(x) for x in v[used]+[0,0,dz]],[],[tuple(dict.fromkeys(int(i) for i in q)) for q in mp[f]]); u=me.uv_layers.new(name='UVMap'); li=0
        for q,pol in zip(fu,me.polygons):
            for z_,l in zip(q,pol.loop_indices): x,y=uv[z_]; x%=1.0000001; y%=1.0000001; u.data[l].uv=((x+Q[k][0])/2,(y+1-Q[k][1])/2)
        me.shade_smooth(); o=bpy.data.objects.new(k,me); bpy.context.scene.collection.objects.link(o); bindw(o,W[used],arm)
        lim=dict(o=5000,s=3200,h=2200,e=200)[k]; n=sum(len(p.vertices)-2 for p in me.polygons)
        if n>lim: m=o.modifiers.new('d','DECIMATE'); m.ratio=lim/n; sel([o]); bpy.ops.object.modifier_move_to_index(modifier='d',index=0); bpy.ops.object.modifier_apply(modifier='d')
        print(name,k,n,len(o.data.polygons)); os_.append(o)
    f=join(os_,'Person'); f.data.materials.clear(); f.data.materials.append(bpy.data.materials.new('Person')); export(f'{OUT}/{name}.glb',[arm,f])
civ('person_a',{'macrodetails/caucasian-male-young':1,'macrodetails/universal-male-young-averagemuscle-averageweight':1},'male_casualsuit01','short02','young_caucasian_male',(.20,.13,.08),'brown')
civ('person_b',{'macrodetails/caucasian-female-young':1,'macrodetails/universal-female-young-averagemuscle-averageweight':1},'female_casualsuit01','bob01','young_caucasian_female',(.42,.26,.12),'blue')
