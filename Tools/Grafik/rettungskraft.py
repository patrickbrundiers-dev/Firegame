"""Kleidet die Zivilpersonen als Rettungskräfte und Polizei ein, dazu alle drei Dienste in Dienstkleidung für die Wache: nur eine neue Textur, das Modell bleibt. Aufruf: python rettungskraft.py <Figuren-Ordner>"""
import sys,bpy,numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter,distance_transform_edt
D=sys.argv[1]
def raster(uv,val,n):
    """Trägt Eckenwerte jedes Dreiecks in die Textur ein."""
    out=np.full((n,n,val.shape[-1]),np.nan,np.float32)
    for t,w in zip(uv*n,val):
        a,b=np.floor(t.min(0)).astype(int),np.ceil(t.max(0)).astype(int)+1; x,y=np.meshgrid(np.arange(max(a[0],0),min(b[0],n))+.5,np.arange(max(a[1],0),min(b[1],n))+.5)
        d=(t[1,1]-t[2,1])*(t[0,0]-t[2,0])+(t[2,0]-t[1,0])*(t[0,1]-t[2,1])
        if abs(d)<1e-9 or x.size==0: continue
        p=((t[1,1]-t[2,1])*(x-t[2,0])+(t[2,0]-t[1,0])*(y-t[2,1]))/d; q=((t[2,1]-t[0,1])*(x-t[2,0])+(t[0,0]-t[2,0])*(y-t[2,1]))/d; r=1-p-q; m=(p>-.02)&(q>-.02)&(r>-.02)
        out[y[m].astype(int),x[m].astype(int)]=p[m][:,None]*w[0]+q[m][:,None]*w[1]+r[m][:,None]*w[2]
    return out
for name in('person_a','person_b'):
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=f'{D}/{name}.glb'); o=[o for o in bpy.data.objects if o.type=='MESH' and len(o.data.vertices)>500][0]; me=o.data; me.calc_loop_triangles()
    co=np.array([o.matrix_world@v.co for v in me.vertices]); uv=np.array([l.uv for l in me.uv_layers[0].data]); L=np.array([t.loops for t in me.loop_triangles]); V=np.array([t.vertices for t in me.loop_triangles])
    U=uv[L]; U[...,1]=1-U[...,1]; keep=(U[...,0].max(1)<=.5)&(U[...,1].max(1)<=.5); im=Image.open(f'{D}/{name}.png').convert('RGBA'); a=np.array(im).astype(np.float32); n=a.shape[0]
    P=raster(U[keep],co[V[keep]],n); miss=np.isnan(P[...,0]); i=distance_transform_edt(miss,return_distances=False,return_indices=True); near=distance_transform_edt(miss)<6; P=P[i[0],i[1]]; z=P[...,2]; x=np.abs(P[...,0]); h=co[:,2].max(); print(name,h,np.nanmin(z),x.max())
    lum=a[...,:3].mean(-1); base=np.where(near&~miss,lum,np.nan); 
    def shade(mask): m=np.nanmedian(np.where(mask,base,np.nan)); return np.clip(1+(lum-m)/m*.55,.45,1.5)
    waist=.60*h; top=z>=waist; legs=(z<waist)&(z>.055*h); red=np.array((176,20,16.)); yellow=np.array((205,224,28.)); silver=np.array((205,208,206.)); navy=np.array((26,30,44.))
    c=np.where((z>.735*h)[...,None],yellow,red); arm=x>.145*h/1.0
    s=shade(top&~miss); t=np.where(legs,shade(legs&~miss),s); c=np.where(legs[...,None],red,c)
    police=np.where((top&~arm&(z<.80*h))[...,None],yellow,navy)
    band=np.zeros_like(z,bool)
    for q in(.635,.700): band|=(np.abs(z/h-q)<.0115)
    for q in(.17,.215): band|=(np.abs(z/h-q)<.0105)
    def daily(shirt,trousers): return np.where(top[...,None],np.array(shirt),np.array(trousers))
    none=np.zeros_like(band); stripe=top&(np.abs(z/h-.752)<.010)
    fire=np.where(stripe[...,None],red,daily((34,42,66.),(24,28,40.)))
    for word,color,bands in(('rettungskraft',c,band),('polizei',police,band&top&~arm),('wache_feuerwehr',fire,none),('wache_rettung',daily((214,216,214.),(150,22,18.)),none),('wache_polizei',daily((112,146,190.),(24,28,44.)),none)):
        b=a.copy(); out=np.where(bands[...,None],silver,color)*t[...,None]; sel=near&(top|legs); shoes=near&~top&~legs
        b[...,:3]=np.where(sel[...,None],np.clip(out,0,255),b[...,:3]); b[...,:3]=np.where(shoes[...,None],lum[...,None]*.25,b[...,:3])
        Image.fromarray(b.astype('u1'),im.mode).save(f'{D}/{word}_{name[-1]}.png')
