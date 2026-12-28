"""Macht aus dem hochaufgelösten Muster eine Spielfigur: vereinfachtes Netz, ein Texturatlas, Skelett mit Gewichten.
Aufruf: python spielfigur.py <Ordner mit *.bin> <Ausgabeordner>"""
import os,sys; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
SRC,OUT=sys.argv[1],sys.argv[2]
from pose import *
import bpy,os,time
from mathutils import Vector
from mathutils.kdtree import KDTree
from mathutils.bvhtree import BVHTree
from PIL import Image
from scipy.spatial import cKDTree
from scipy.ndimage import distance_transform_edt
HI,LO=4096,2048
bpy.ops.wm.read_factory_settings(use_empty=True); sc=bpy.context.scene
P1=pose(1); FKM=fk(P1); B=np.unique(F); body=Z(skin(V[B],S[B],P1)); SB=S[B]
def joint(k,end='head'):
    M=FKM[bi[k]]; j=J[f'{k}____{end}']; return Z((M[:3,:3]@j+M[:3,3])[None])[0]
def read(n):
    b=open(f'{SRC}/{n}.bin','rb').read(); N,I=(int(q) for q in np.frombuffer(b[:8],'<i4')); o=8; r=[]
    for w in (3,3,2,2,4): r.append(np.frombuffer(b,'<f4',N*w,o).reshape(N,w).astype(float)); o+=N*w*4
    t=np.frombuffer(b,'<i4',I,o).reshape(-1,3); g=lambda a:np.stack([a[:,0],-a[:,2],a[:,1]],1)
    return g(r[0]),t[:,[0,2,1]],r[2],r[3],r[4]
def comps(n,t):
    p=np.arange(n)
    from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
    return connected_components(coo_matrix((np.ones(len(t)*2),(np.r_[t[:,0],t[:,1]],np.r_[t[:,1],t[:,2]])),(n,n)),False)[1]
PARTS=['jacket','trousers','head','helmet','boots','soles','gloves','guard','hood','hoodrim','strap','black','grey','metal','accent','lens','eyes']
BUDGET=dict(jacket=4200,trousers=2400,head=900,helmet=1100,boots=900,soles=260,gloves=1700,guard=420,hood=600,hoodrim=120,strap=140,black=1300,grey=60,metal=240,accent=160,lens=24,eyes=160)
def weld(v,t,*at):
    k=np.round(v/1e-5).astype(np.int64); _,i,inv=np.unique(k,axis=0,return_index=True,return_inverse=True); return v[i],inv.ravel()[t]
def mk(name,v,t):
    m=bpy.data.meshes.new(name); m.vertices.add(len(v)); m.vertices.foreach_set('co',v.astype('f').ravel()); m.loops.add(len(t)*3); m.loops.foreach_set('vertex_index',t.ravel().astype('i'))
    m.polygons.add(len(t)); m.polygons.foreach_set('loop_start',np.arange(0,len(t)*3,3,dtype='i')); m.polygons.foreach_set('loop_total',np.full(len(t),3,'i')); m.update(calc_edges=True); m.validate()
    m.shade_smooth(); o=bpy.data.objects.new(name,m); sc.collection.objects.link(o); return o
def arr(m,what='vertices',f='co',w=3):
    c=getattr(m,what); a=np.empty(len(c)*w); c.foreach_get(f,a); return a.reshape(-1,w) if w>1 else a
def sel(objs,act=None):
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active=act or objs[0]
STEP=10.
lows={'figur':[],'strahlrohr':[]}; highs=[]; kind={}
headv=None
for pi,n in enumerate(PARTS):
    v,t,uv,uv2,c0=read(n)
    c=comps(len(v),weld(v,t)[1]) if False else None
    vw,tw=weld(v,t); lab=comps(len(vw),tw); cen=np.array([vw[lab==k].mean(0) for k in range(lab.max()+1)]) if lab.max()<4000 else None
    if n in('black','metal','accent','grey','strap','lens'):
        noz=(cen[:,0]<-.1)&(cen[:,2]<.42)
    else: noz=np.zeros(lab.max()+1,bool)
    if n=='head':   # nur das Gesicht bleibt sichtbar
        keep=(vw[tw].mean(1)[:,1]<.0)&(vw[tw].mean(1)[:,2]>.68); keepH=np.ones(len(t),bool)
    else: keep=np.ones(len(tw),bool)
    c0=c0.copy()
    if n in('head','eyes'): c0[:,:3]=v
    # hoch: alle Attribute, um STEP versetzt
    o=mk('hi_'+n,v+[pi*STEP,0,0],t); me=o.data
    for an,d in (('a0',c0[:,:3]),('a1',np.c_[uv,c0[:,3]]),('a2',np.c_[uv2,np.full(len(v),(pi+1)/32)])):
        at=me.attributes.new(an,'FLOAT_VECTOR','POINT'); at.data.foreach_set('vector',d.astype('f').ravel())
    highs.append(o)
    for tgt,mask in (('strahlrohr',noz[lab[tw[:,0]]]),('figur',~noz[lab[tw[:,0]]]&keep)):
        if not mask.any(): continue
        u,inv=np.unique(tw[mask],return_inverse=True); lo=mk(f'lo_{tgt}_{n}',vw[u],inv.reshape(-1,3))
        r=min(1,BUDGET[n]*(mask.sum()/len(tw) if n in('black','metal','accent') else 1)/mask.sum())
        m=lo.modifiers.new('d','DECIMATE'); m.ratio=r; m.use_collapse_triangulate=True
        sel([lo]); bpy.ops.object.modifier_apply(modifier='d'); lo.data.shade_smooth()
        print(n,tgt,mask.sum(),'->',len(lo.data.polygons)); lo['part']=pi; lows[tgt].append(lo)
# ---- UV
al=lows['figur']+lows['strahlrohr']
for o in al:
    sel([o]); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=np.radians(70),island_margin=0.0,area_weight=.3); bpy.ops.object.mode_set(mode='OBJECT')
sel(al); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode='OBJECT')
SC=dict(head=2.2,eyes=2.,soles=.35,hoodrim=.6,lens=.8,helmet=1.2,gloves=.7,black=.75,metal=.7,guard=.6,hood=.7,boots=.8)
for o in al:
    k=SC.get(PARTS[o['part']],1); u=o.data.uv_layers[0]; a=np.empty(len(u.data)*2,'f'); u.data.foreach_get('uv',a); u.data.foreach_set('uv',a*k)
sel(al); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.select_all(action='SELECT'); bpy.ops.uv.pack_islands(margin=.0025,rotate=True); bpy.ops.object.mode_set(mode='OBJECT')
for o in al: o.location.x=o['part']*STEP
# ---- Backen
sc.render.engine='CYCLES'; sc.cycles.samples=1; sc.cycles.use_denoising=False; sc.render.bake.use_selected_to_active=True; sc.render.bake.cage_extrusion=.012; sc.render.bake.max_ray_distance=.03; sc.render.bake.margin=0
mat=bpy.data.materials.new('hi'); mat.use_nodes=True; nt=mat.node_tree; nt.nodes.clear(); out=nt.nodes.new('ShaderNodeOutputMaterial'); em=nt.nodes.new('ShaderNodeEmission'); at=nt.nodes.new('ShaderNodeAttribute'); nt.links.new(at.outputs['Vector'],em.inputs['Color']); nt.links.new(em.outputs[0],out.inputs[0])
for o in highs: o.data.materials.append(mat)
lm=bpy.data.materials.new('Einsatzkraft'); lm.use_nodes=True; tx=lm.node_tree.nodes.new('ShaderNodeTexImage'); lm.node_tree.nodes.active=tx
for o in al: o.data.materials.append(lm)
def bake(kind,size,fl):
    im=bpy.data.images.new('b',size,size,float_buffer=fl,alpha=True,is_data=True); im.generated_color=(0,0,0,0); tx.image=im
    t0=time.time()
    sel(highs+[JL],JL); bpy.ops.object.bake(type=kind,use_clear=True); a=np.empty(size*size*4,'f'); im.pixels.foreach_get(a); bpy.data.images.remove(im); print('bake',kind,round(time.time()-t0,1),flush=True); return a.reshape(size,size,4)
cp=[]
for o in al:
    c=o.copy(); c.data=o.data.copy(); sc.collection.objects.link(c); cp.append(c)
sel(cp); bpy.ops.object.join(); JL=bpy.context.view_layer.objects.active; JL.name='bake'
A={}
for an in('a0','a1','a2'): at.attribute_name=an; A[an]=bake('EMIT',HI,True)[...,:3]
NM=bake('NORMAL',LO,False)
np.savez(f'{OUT}/bake.npz',a0=A['a0'].astype('f'),a1=A['a1'].astype('f'),a2=A['a2'].astype('f'),n=(NM*255).astype('u1'))
bpy.data.objects.remove(JL)
for o in highs: bpy.data.objects.remove(o)
for o in al: o.location.x=0
bpy.ops.wm.save_as_mainfile(filepath=f'{OUT}/low.blend')
