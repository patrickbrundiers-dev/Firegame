"""Autos in der Stadt, freie Entwürfe ohne Vorbild eines Herstellers. Front +y. Aufruf: python autos.py <Ausgabe>"""
import os,sys; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import lkw
from lkw import *
OUT=sys.argv[1]; r_=.318
class Body(Cab):
    """Karosserie aus einem Guss: Bug F, Heck B, halbe Breite H und Eckradius R hängen nur von der Höhe ab."""
    def __init__(s,L,top,hood,rear):
        f=L/2; s.f=f; s.top=top; k=top/1.45; zg=1.32*k
        s.F=Curve([.19,.30,.48,.60,.69,.76,.83,.90,.93,zg,1.39*k,1.43*k,top],f-np.array([.10,.02,.0,.02,.09,.26,hood*.52,hood*.90,hood,hood+.72,hood+.93,hood+1.02,hood+1.18]))
        s.B=Curve(*[np.array(q) for q in zip(*[(z,-f+d) for z,d in rear])]); s.zg=zg
        s.H=Curve([.19,.32,.52,.72,.84,.91,.96,zg,1.385*k,1.43*k,top],[.79,.855,.885,.892,.875,.84,.805,.665,.605,.50,.34]); s.R=Curve([.19,.6,.8,.95,zg,top],[.30,.36,.46,.40,.30,.24])
    def side(s,g,y,z,o=0):
        r=s.R(z); d=np.clip(max(y-(s.F(z)-r),(s.B(z)+r*.7)-y),0,r*.98); return np.array((g*(s.H(z)-(r-np.sqrt(r*r-d*d))+o),y,z))
    def back(s,x,z,o=0):
        r=s.R(z)*.7; d=np.clip(abs(x)-(s.H(z)-r),0,r*.999); return np.array((x,s.B(z)+(r-np.sqrt(r*r-d*d))-o,z))
    def pt(s,g): return (lambda p,z,o=0:s.back(p,z,o)) if g==2 else Cab.pt(s,g)
    def outline(s,z,t=0):
        h,f,b,r=s.H(z),s.F(z),s.B(z),s.R(z); q=r*.7; a=np.linspace(0,np.pi/2,11)
        P=[(h-q+q*np.sin(k),b+q-q*np.cos(k)) for k in a]+[(h,y) for y in np.linspace(b+q,f-r,9)[1:-1]]+[(h-r+r*np.cos(k),f-r+r*np.sin(k)) for k in a]
        return [(x,y,z) for x,y in P]+[(0,f,z)]+[(-x,y,z) for x,y in P[::-1]]+[(0,b,z)]

def rim(M,s,x,y):
    w=.105; M.lathe((s*x,y,r_),'x',[(q,h*s) for q,h in [(.20,-w),(.29,-w),(.312,-w+.02),(r_,-w+.04),(r_,w-.04),(.312,w-.02),(.285,w),(.225,w-.004),(.215,w-.02)]],'Gummi',30)
    M.lathe((s*x,y,r_),'x',[(q,h*s) for q,h in [(.222,w-.006),(.213,w-.002),(.203,w-.03),(.198,-.02)]],'Felge',26); M.lathe((s*x,y,r_),'x',[(.20,.0),(.0005,.0)],'Schwarz',20); M.lathe((s*x,y,r_),'x',[(q,h*s) for q,h in [(.062,.0),(.058,w-.022),(.03,w-.014),(.0005,w-.014)]],'Felge',14)
    for k in np.linspace(0,2*np.pi,5,endpoint=False):
        for d in(-.16,.16):
            c=lambda q,e:(s*(x+w-.030),y+q*np.cos(k+e),r_+q*np.sin(k+e)); M.tube(c(.045,d*2.0),c(.205,d),.017,'Felge',5)

def car(name,L,top,hood,rear,axf,axr,estate):
    M=Mesh(name); C=Body(L,top,hood,rear); f=L/2; ax,rx=f-axf,-f+axr
    zs=sorted(set(np.round(np.r_[.19,.22,.26,.32,np.linspace(.38,.62,6),np.linspace(.65,.95,14),np.linspace(.97,C.zg,8),np.linspace(C.zg+.01,top,10)],4))); S=C.solid(M,zs,'Lack'); M.o.remove(S)
    for y in(ax,rx):
        for s in(-1,1): t=np.linspace(0,2*np.pi,40,endpoint=False); c=M.prism([(y+.375*np.cos(k),r_+.01+.375*np.sin(k)) for k in t],s*.58,s*1.1,'Unterboden'); M.o.remove(c); boolean(S,c,'DIFFERENCE')
    M.o.append(S); g=np.linspace(.955,C.zg+.02,40); Fy=[float(C.F(z)) for z in g]; By=[float(C.B(z)) for z in g]
    M.box((0,0,.20),(1.45,L-.9,.06),'Unterboden')
    # Scheiben
    w=Shape(C,0,-.70,.70,.975,C.zg-.005,.05,18); w.p=np.array([p for p in w.p]); w.patch(M,'Glas',.011); w.ring(M,.018,'Schwarz',.010)
    zr0=.985 if estate else 1.035; w=Shape(C,2,-.62,.62,zr0,C.zg-.02,.05,16); w.patch(M,'Glas',.011); w.ring(M,.016,'Schwarz',.010)
    hi=lambda y:min(C.zg+.0,float(np.interp(-(y+.13),[-q for q in Fy],g)),float(np.interp(y-.15,By,g)) if By[-1]>By[0] else 9)
    y0=float(C.B(1.0))+.24; y1=float(C.F(.99))-.17; bp=(ax+rx)/2+.02; cuts=[y0]+([rx+.30] if estate else [rx+.36])+[bp,y1]
    for s in(-1,1):
        for a,b in zip(cuts[:-1],cuts[1:]):
            if b-a<.2: continue
            G=Shape(C,s,a+.022,b-.022,.965,lambda y:max(hi(y)-.02,.98),.025,12); G.patch(M,'Glas',.010,5); G.ring(M,.013,'Schwarz',.009)
        # Türfugen, Griffe, Schweller, Spiegel, Zierleiste
        def seam(ps):
            P=[C.side(s,y,z,.0015) for y,z in ps]
            for p,q in zip(P[:-1],P[1:]): M.tube(p,q,.0045,'Fuge',4)
        d0=y1-.02; seam([(d0,.95),(d0+.02,.80),(d0+.02,.45),(d0-.02,.36),(bp+.3,.34),(bp,.34)]); seam([(bp,z) for z in(.95,.8,.65,.5,.34)]); rb=rx+.42; seam([(bp,.34),(rb+.10,.34),(rb+.04,.52),(rb-.04,.70),(rb-.08,.95)])
        for y in(bp+.13,rb+.07): q=C.side(s,y,.80); M.box((q[0]+s*.018,y,.80),(.022,.17,.024),'Lack',.008,seg=2); M.box((q[0]+s*.002,y,.798),(.006,.12,.040),'Schwarz')
        M.box((s*.865,(ax+rx)/2,.235),(.05,ax-rx-.80,.07),'Schwarz',.015); q=C.side(s,y1-.08,.98); M.box((q[0]+s*.12,y1-.10,1.0),(.20,.10,.13),'Lack',.04,seg=3); M.box((q[0]+s*.12,y1-.153,1.0),(.15,.006,.09),'Spiegel'); M.tube((q[0]-s*.02,y1-.08,.95),(q[0]+s*.08,y1-.10,.97),.018,'Schwarz',6)
        # Leuchten um die Ecken gezogen
        l=Shape(C,0,*sorted((s*.47,s*.845)),lambda x:.575+.05*(abs(x)-.47),lambda x:.655+.06*(abs(x)-.47),.03,10); l.patch(M,'Schwarz',.011,4); l.grow(-.012).patch(M,'Scheinwerferglas',.015,4)
        for x in(.56,.68): q=C.front(s*x,.622); M.lathe((q[0],q[1]-.01,.622),'y',[(.030,.024),(.028,.034),(.0005,.036)],'Scheinwerfer',12)
        l=Shape(C,2,*sorted((s*.50,s*.83)),.70 if not estate else .66,.80 if not estate else .90,.03,8) if not estate else Shape(C,2,*sorted((s*.62,s*.83)),.64,.93,.03,8); l.patch(M,'Ruecklicht',.013,4); l.ring(M,.007,'Schwarz',.012)
        q=Shape(C,0,*sorted((s*.52,s*.74)),.31,.40,.02,5); q.patch(M,'Schwarz',.010,3); c=C.front(s*.64,.355); M.lathe((c[0],c[1]-.005,.355),'y',[(.032,0),(.032,.018),(.0005,.022)],'Scheinwerfer',10)
        for y in(ax,rx): rim(M,s,.775,y)
    # Kühlergrill, Lufteinlass, Kennzeichen, Haubenfuge, Heckklappe
    G=Shape(C,0,-.40,.40,.555,.645,.03,10); G.patch(M,'Schwarz',.010,3); G.ring(M,.010,'Chrom',.008)
    for z in(.58,.60,.62): M.tube(C.front(-.38,z,.007),C.front(.38,z,.007),.004,'Dunkelgrau',4)
    Shape(C,0,-.46,.46,.29,.39,.03,10).patch(M,'Schwarz',.010,3); Shape(C,2,-.72,.72,.24,.33,.03,10).patch(M,'Schwarz',.010,3)
    def plate(z,sg):
        y=(C.front(0,z)[1]+.012) if sg>0 else C.back(0,z)[1]-.012; M.box((0,y,z),(.52,.016,.11),'Weiss'); M.box((sg*.238,y+sg*.009,z),(.044,.002,.105),'Plakette'); M.text('FC  '+{'Limousine':'204','Kombi':'718','Kleinwagen':'35'}[name],(-sg*.02,y+sg*.010,z),.070,'Schwarz','+y' if sg>0 else '-y')
    plate(.455,1); plate(.60 if not estate else .56,-1)
    for x in(-.70,.70):
        P=[C.front(x*(1-.10*i/5),z,.002)+(0,0,.003) for i,z in enumerate((.70,.76,.80,.84,.88,.915))]
        for p,q in zip(P[:-1],P[1:]): M.tube(p,q,.0045,'Fuge',4)
    xs=np.linspace(-.70,.70,9); P=[C.front(x,.69,.003) for x in xs]
    for p,q in zip(P[:-1],P[1:]): M.tube(p,q,.0045,'Fuge',4)
    M.box((0,float(C.F(.955))+.035,.945),(1.30,.10,.02),'Schwarz',.006)
    for x in(-.45,.12): M.tube(C.front(x,.965,.012),C.front(x+.48,1.0,.010),.007,'Schwarz',4)
    if estate and name=='Kombi':
        for s in(-1,1): M.tube((s*.53,float(C.F(C.zg))-.25,top-.005),(s*.53,-f+.75,top+.0),.014,'Alu',6)
    M.lathe((0,-f+(1.0 if estate else 1.75),top-.02),'z',[(.03,0),(.02,.04),(.006,.05),(.004,.16),(.0005,.16)],'Schwarz',8); M.join()
reset(); standard(); bpy.data.materials.remove(MATS['Lack']); mat('Scheinwerferglas',(.30,.33,.36),.05); mat('Lack',(.5,.5,.5),.25)
sedan=[(.19,.12),(.32,.03),(.50,.0),(.72,.02),(.88,.05),(.95,.12),(.99,.42),(1.02,.56),(1.33,1.12),(1.39,1.30),(1.43,1.46),(1.45,1.66)]
wagon=[(.19,.12),(.32,.03),(.50,.0),(.75,.02),(.92,.05),(1.0,.10),(1.33,.32),(1.40,.45),(1.44,.75),(1.47,1.2)]
small=[(.19,.10),(.32,.03),(.50,.0),(.75,.03),(.92,.08),(1.0,.15),(1.35,.46),(1.42,.62),(1.47,.9),(1.49,1.3)]
car('Limousine',4.4,1.45,1.18,sedan,.84,.95,False); car('Kombi',4.4,1.47,1.18,wagon,.84,.92,True); car('Kleinwagen',3.95,1.49,.98,small,.76,.66,True)
for i,n in enumerate(('Limousine','Kombi','Kleinwagen')): bpy.data.objects[n].location=(i*4,0,0)
finish('autos',f'{OUT}/autos.glb',OUT,(),size=2048)
