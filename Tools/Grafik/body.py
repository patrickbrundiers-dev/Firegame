import os,sys; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from pack import *
bm,ba,_,_=load('base.pack'); tm,ta,_,_=load('targets.pack')
def target(n):
    o,c,s=tm['targets'][n]; sl=slice(o,o+c)
    idx=np.cumsum(ta['idx'][sl].astype(np.uint32)).astype(np.uint16)
    f=lambda a:np.cumsum((ta[a+'lo'][sl].astype(np.uint16)|(ta[a+'hi'][sl].astype(np.uint16)<<8)).astype(np.uint32)).astype(np.uint16).astype(np.int16)*s
    return idx,np.stack([f('x'),f('y'),f('z')],1)
V=ba['positions'].reshape(-1,3).astype(float).copy()
W={'macrodetails/caucasian-male-young':.8,'macrodetails/caucasian-male-old':.2,
'macrodetails/universal-male-young-averagemuscle-averageweight':.5,'macrodetails/universal-male-young-maxmuscle-averageweight':.3,
'macrodetails/universal-male-old-averagemuscle-averageweight':.2,
'head/head-square':.35,'chin/chin-width-incr':.4,'chin/chin-bones-incr':.45,'head/head-age-incr':.35,'chin/chin-prominent-incr':.25,
}
def addt(n,w):
    i,d=target(n); V[i]+=d*w
for n,w in W.items(): addt(n,w)
def fit(f):
    m,a,_,_=load(f); r=a['refs'].reshape(-1,3); w=a['weights'].reshape(-1,3); o=a['offsets'].reshape(-1,3)
    sc=[abs(V[s[0],k]-V[s[1],k])/s[2] if s else 1 for k,s in enumerate(m['scale'])]
    p=(V[r]*w[...,None]).sum(1)+o*np.array(sc)
    return p,r,w,a
J={k:V[v].mean(0) for k,v in bm['joints'].items()}
bones=bm['bones']; bi={b['name']:i for i,b in enumerate(bones)}; NB=len(bones)
S=np.zeros((len(V),NB))
wo=ba['wOff']; vi=np.repeat(np.arange(len(V)),np.diff(wo)); np.add.at(S,(vi,ba['wBone']),ba['wVal']); S/=np.maximum(S.sum(1,keepdims=True),1e-9)
def rot(ax,deg):
    ax=np.array(ax,float); ax/=np.linalg.norm(ax); a=np.radians(deg); K=np.array([[0,-ax[2],ax[1]],[ax[2],0,-ax[0]],[-ax[1],ax[0],0]])
    return np.eye(3)+np.sin(a)*K+(1-np.cos(a))*K@K
def fk(pose):
    """pose: bone-> list of (axis,deg) in world(rest) axes"""
    G={}
    def g(n):
        if n in G: return G[n]
        b=bones[bi[n]]; M=np.eye(4); h=J[b['head']]
        R=np.eye(3)
        for ax,d in pose.get(n,[]): R=rot(ax,d)@R
        M[:3,:3]=R; M[:3,3]=h-R@h
        G[n]=(g(b['parent'])@M) if b['parent'] else M
        return G[n]
    return np.stack([g(b['name']) for b in bones])
def skin(P,Sk,pose):
    M=np.einsum('vb,bij->vij',Sk,fk(pose)); return np.einsum('vij,vj->vi',M[:,:3,:3],P)+M[:,:3,3]
def Z(P): return np.stack([P[:,0],-P[:,2],P[:,1]],1)*.1   # blender z-up metres
F=ba['faceVerts'].reshape(-1,4); FU=ba['faceUVs'].reshape(-1,4); UV=ba['uvs'].reshape(-1,2)
if __name__=='__main__':
    B=np.unique(F); print('body verts',len(B),'h',V[B].min(0),V[B].max(0))
    for j in ['head____head','head____tail','neck01____head','upperarm01.L____head','lowerarm01.L____head','wrist.L____head','wrist.L____tail','root____head','upperleg01.L____head','lowerleg01.L____head','foot.L____head','clavicle.L____head','finger3-1.L____head','finger3-3.L____tail','finger1-1.L____head']: print(j,J[j].round(2))
