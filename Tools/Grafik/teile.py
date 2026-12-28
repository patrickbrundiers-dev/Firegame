"""Gemeinsame Bausteine für harte Körper (Fahrzeuge, Stadtmöbel). Blender-Achsen: x rechts, y vorn, z oben."""
import bpy,bmesh,numpy as np
from mathutils import Vector,Matrix
MATS={}
def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True); MATS.clear()
def mat(n,rgb,rough=.5,metal=0.,emit=None):
    m=bpy.data.materials.new(n); m.use_nodes=True; b=m.node_tree.nodes['Principled BSDF']; b.inputs['Base Color'].default_value=(*rgb,1); b.inputs['Roughness'].default_value=rough; b.inputs['Metallic'].default_value=metal
    if emit: b.inputs['Emission Color'].default_value=(*emit,1); b.inputs['Emission Strength'].default_value=1
    m.use_backface_culling=True; MATS[n]=m
def standard():
    """Farben in linearen Werten, Rot nach RAL 3000, Leuchtgelb nach RAL 1026."""
    mat('Lack',(.47,.014,.010),.22); mat('Weiss',(.76,.76,.74),.32); mat('Schwarz',(.016,.016,.018),.55); mat('Dunkelgrau',(.055,.057,.062),.5); mat('Glas',(.012,.017,.022),.06); mat('Scheibe',(.02,.03,.035),.04); mat('Spiegel',(.55,.6,.65),.03,1.)
    mat('Alu',(.50,.51,.53),.36,.8); mat('Riffel',(.36,.37,.39),.42,.75); mat('Stahl',(.22,.23,.25),.45,.6); mat('Chrom',(.72,.73,.75),.12,1.); mat('Felge',(.40,.41,.43),.38,.7); mat('Rollladen',(.42,.43,.45),.40,.7)
    mat('Gelb',(.70,.62,.02),.45); mat('Leuchtgelb',(.60,.84,.02),.40); mat('Leuchtrot',(.80,.045,.012),.40); mat('Gummi',(.016,.016,.017),.88); mat('Unterboden',(.012,.012,.013),.95); mat('Innen',(.045,.045,.05),.85); mat('Sitz',(.03,.035,.05),.9); mat('Schlauch',(.62,.52,.30),.9)
    mat('Scheinwerfer',(.85,.88,.92),.08,0,(1,.95,.85)); mat('Ruecklicht',(.42,.008,.005),.18,0,(.5,.01,.005)); mat('Blaulicht',(.01,.05,.55),.10); mat('Blinker',(.75,.22,.01),.2); mat('Fuge',(.02,.004,.004),.8); mat('Plakette',(.02,.06,.45),.4)
class Mesh:
    def __init__(s,name): s.name=name; s.o=[]
    def raw(s,v,f,m,smooth=False,loc=(0,0,0)):
        me=bpy.data.meshes.new('p'); me.from_pydata([tuple(map(float,p)) for p in v],[],f); me.materials.append(MATS[m]); o=bpy.data.objects.new('p',me); o.location=loc; bpy.context.scene.collection.objects.link(o); s.o.append(o); return o
    def _bev(s,me,b,seg=2,ang=.6):
        bm=bmesh.new(); bm.from_mesh(me); bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:])
        if b>0: bmesh.ops.bevel(bm,geom=[e for e in bm.edges if e.is_manifold and e.calc_face_angle(0)>ang],offset=b,segments=seg,profile=.5,affect='EDGES',clamp_overlap=True)
        bm.to_mesh(me); bm.free()
    def box(s,c,size,m,b=.0,rot=None,seg=1):
        x,y,z=np.array(size)/2; v=[(i,j,k) for i in(-x,x) for j in(-y,y) for k in(-z,z)]
        if rot is not None: R=np.array(Matrix.Rotation(rot[1],3,rot[0])); v=[R@np.array(p) for p in v]
        o=s.raw(np.array(v)+np.array(c),[(0,1,3,2),(4,6,7,5),(0,4,5,1),(2,3,7,6),(0,2,6,4),(1,5,7,3)],m); s._bev(o.data,b,seg); return o
    def prism(s,poly,x0,x1,m,b=0.,seg=2):
        """Profil in (y,z), entlang x ausgezogen."""
        n=len(poly); v=[(x0,y,z) for y,z in poly]+[(x1,y,z) for y,z in poly]; f=[tuple(range(n)),tuple(range(2*n-1,n-1,-1))]+[(i,(i+1)%n,n+(i+1)%n,n+i) for i in range(n)]
        o=s.raw(v,f,m); s._bev(o.data,b,seg,.45); return o
    def lathe(s,c,axis,prof,m,n=24):
        a=np.linspace(0,2*np.pi,n,endpoint=False); ax={'x':0,'y':1,'z':2}[axis]; u,w=[(1,2),(2,0),(0,1)][ax]; v=[]
        for r,h in prof:
            for t in a: p=np.zeros(3); p[ax]=h; p[u]=r*np.cos(t); p[w]=r*np.sin(t); v.append(p+np.array(c))
        o=s.raw(v,[(i*n+k,i*n+(k+1)%n,(i+1)*n+(k+1)%n,(i+1)*n+k) for i in range(len(prof)-1) for k in range(n)],m); s._bev(o.data,0); return o
    def tube(s,a,b,r,m,n=6):
        a,b=np.array(a,float),np.array(b,float); d=b-a; d/=np.linalg.norm(d); u=np.cross(d,(0,0,1.) if abs(d[2])<.9 else (1.,0,0)); u/=np.linalg.norm(u); w=np.cross(d,u); t=np.linspace(0,2*np.pi,n,endpoint=False)
        v=[p+(u*np.cos(k)+w*np.sin(k))*r for p in(a,b) for k in t]; o=s.raw(v,[(k,(k+1)%n,n+(k+1)%n,n+k) for k in range(n)]+[tuple(range(n)),tuple(range(2*n-1,n-1,-1))],m); s._bev(o.data,0); return o
    def text(s,t,c,h,m,facing,width=None,depth=.004):
        cu=bpy.data.curves.new('t','FONT'); cu.body=t; cu.font=bpy.data.fonts.load('/usr/share/fonts/truetype/liberation/LiberationSans-Bold.ttf',check_existing=True); cu.align_x='CENTER'; cu.align_y='CENTER'; cu.size=1; cu.extrude=0; cu.resolution_u=2; cu.materials.append(MATS[m])
        o=bpy.data.objects.new('t',cu); bpy.context.scene.collection.objects.link(o); me=bpy.data.meshes.new_from_object(o); bpy.data.objects.remove(o); v=np.array([p.co[:] for p in me.vertices]); v[:,:2]-=(v[:,:2].min(0)+v[:,:2].max(0))/2; k=h/np.ptp(v[:,1]); sx=k if width is None else width/np.ptp(v[:,0]); x,y=v[:,0]*sx,v[:,1]*k
        P={'+y':np.c_[-x,0*x,y],'-y':np.c_[x,0*x,y],'+x':np.c_[0*x,x,y],'-x':np.c_[0*x,-x,y],'z':np.c_[x,y,0*x]}[facing]+np.array(c); return s.raw(P,[tuple(p.vertices) for p in me.polygons],m)
    def join(s):
        bpy.ops.object.select_all(action='DESELECT'); [o.select_set(True) for o in s.o]; bpy.context.view_layer.objects.active=s.o[0]; bpy.ops.object.join() if len(s.o)>1 else None; o=bpy.context.view_layer.objects.active; bpy.ops.object.transform_apply(location=True); o.name=s.name; o.data.name=s.name
        o.data.shade_smooth(); bpy.ops.object.shade_smooth_by_angle(angle=np.radians(32)); me=o.data
        mo=o.modifiers.new('t','TRIANGULATE'); bpy.ops.object.modifier_apply(modifier='t'); print(s.name,len(me.polygons)); return o
def export(path,uv=False):
    bpy.ops.object.select_all(action='SELECT'); bpy.ops.export_scene.gltf(filepath=path,export_format='GLB',export_yup=True,export_materials='EXPORT',export_animations=False,export_texcoords=uv,export_image_format='NONE')
