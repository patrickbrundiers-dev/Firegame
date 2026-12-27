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

def cabin(M,L,W,yb,top,ax,crew,call):
    """Fertige Kabine. Rückgabe: Kabine und Türblätter der rechten Seite."""
    f=L/2; h=W/2; C=Cab(f,h,yb,top); zb=.60; zs=[zb,.8,.95,1.1,1.25,1.4,1.5,1.58,1.66,1.8,1.95,2.1,2.25]+[z for z in np.linspace(top-.42,top-.12,5)]+[top-.09,top-.06,top-.035,top-.015,top]
    zs=sorted(set(np.round(zs,3))); S=C.solid(M,zs,'Lack'); K=C.solid(M,[1.0]+[z for z in zs if 1.05<z<top-.09]+[top-.075],'Innen',T); M.o.remove(S); M.o.remove(K); boolean(S,K,'DIFFERENCE')
    ry=.63
    for s in(-1,1):
        t=np.linspace(0,2*np.pi,48,endpoint=False); c=M.prism([(ax+ry*np.cos(k),WR+ry*np.sin(k)) for k in t],s*(h-.62),s*(h+.2),'Schwarz'); M.o.remove(c); boolean(S,c,'DIFFERENCE')
    # Frontscheibe
    ws=Shape(C,0,-h+.115,h-.115,lambda x:C.sill+.035*(abs(x)/h)**2,C.head,.07,22); boolean(S,ws.cutter(M,.12,-.35),'DIFFERENCE'); ws.patch(M,'Scheibe',-.012); ws.ring(M,.035,'Schwarz',.004)
    # Türen: Umriss, Fenster darin
    a=f-.40; doors=[(a-1.00,a,lambda y:1.16,lambda y:C.head+.04-.0*y,'Vorn')]
    if crew: doors.append((yb+.10,min(a-1.12,ax-.36),lambda y:arch_z(y,ax,ry+.06,.74),lambda y:C.head+.04,'Hinten'))
    leaves=[]
    for s in(-1,1):
        for p0,p1,lo,hi,nm in doors:
            first=nm=='Vorn'; D=Shape(C,s,p0,p1,lo,hi,.06,12); leaf=copy(S); boolean(leaf,D.grow(-.007).cutter(M,.10,-.12),'INTERSECT'); boolean(S,D.cutter(M,.10,-.12),'DIFFERENCE')
            wl=(lambda y,p1=p1:1.60-.13*np.clip((y-(p1-.42))/.30,0,1)) if first else (lambda y:1.60); w1=p1-(.13 if first else .09)
            slope=lambda y,w1=w1,first=first:min(C.head-.055,(1.60+(w1-y)*3.9+.25) if first else 9)
            G=Shape(C,s,p0+.09,w1,wl,slope,.05,16); boolean(leaf,G.cutter(M,.10,-.2),'DIFFERENCE'); Q=M if s<0 else Mesh('Tuer'+nm); Q.o.append(leaf); G.patch(Q,'Scheibe',-.012); G.ring(Q,.022,'Schwarz',.003)
            y=p0+.13; q=C.side(s,y,1.42); Q.box((q[0]+s*.002,y,1.42),(.012,.20,.085),'Schwarz',.004); Q.box((q[0]+s*.022,y,1.435),(.028,.165,.032),'Schwarz',.010,seg=2)      # Griffmulde und Griff
            Q.box((s*(h-.085),(p0+p1)/2,1.30 if first else 1.15),(.05,(p1-p0)*.8,.40),'Innen',.02); Q.box((s*(h-.125),(p0+p1)/2,1.48),(.06,.45,.05),'Schwarz',.01)
            st=Shape(C,s,p0+.012,p1-.012,lambda y,lo=lo:max(lo(y)+.03,1.215),lambda y,lo=lo:max(lo(y)+.05,1.335),.002,8); st.patch(Q,'Leuchtgelb',.0035,3)
            if first: Q.text('112',tuple(C.side(s,(p0+p1)/2+.12,1.275,.006)),.085,'Lack','+x' if s>0 else '-x')
            if s>0: Q.hinge=(h-.02,p1-.02,0); leaves.append(Q)
    # Leuchtstreifen zwischen den Türen, Holm
    for s in(-1,1):
        e=[d[1] for d in doors][1:]+[None]
        if crew: Shape(C,s,doors[1][1]+.012,doors[0][0]-.012,1.215,1.335,.002,3).patch(M,'Leuchtgelb',.0035,2)
        Shape(C,s,a+.012,f-.13,1.215,1.335,.002,6).patch(M,'Leuchtgelb',.0035,2)
    M.o.append(S)
    # Front: Kühlergrill, Schriftzug, Blenden
    g=Shape(C,0,-.80,.80,lambda x:1.02+.02*abs(x),lambda x:1.40+.025*abs(x),.05,14); g.patch(M,'Schwarz',.003); g.ring(M,.022,'Lack',.018); g.grow(.02).ring(M,.010,'Fuge',.004)
    for i,z in enumerate((1.085,1.155,1.225,1.295,1.365)):
        xs=np.linspace(-.76,.76,9)
        for p,q in zip(xs[:-1],xs[1:]): A,B=C.front(p,z,.020),C.front(q,z,.020); M.box((A+B)/2,(abs(q-p)+.002,.035,.026),'Dunkelgrau',.0)
    M.text('FEUERWEHR',tuple(C.front(0,1.505,.030)),.115,'Weiss','+y',1.15)
    for s in(-1,1):
        Shape(C,0,*sorted((s*.86,s*1.07)),1.03,1.42,.03,5).patch(M,'Dunkelgrau',.004,3)      # Luftleitblech neben dem Grill
        M.tube(C.front(s*.55,1.585,.03),C.front(s*.95,1.60,.03),.011,'Alu',6)      # Haltestange
    # Scheibenwischer mit Arm und Blatt
    for x in(-.62,.10):
        A,B=C.front(x,1.60,.035),C.front(x+.44,1.80,.02); M.tube(A,B,.010,'Schwarz',5); P,Q2=C.front(x+.18,1.67,.012),C.front(x+.80,1.86,.012); M.tube(P,Q2,.009,'Schwarz',5); M.lathe(tuple(A-np.array((0,.02,0))),'y',[(.03,0),(.03,.03),(.0005,.035)],'Schwarz',8)
    # Sonnenblende
    xs=np.linspace(-1.03,1.03,15); v=[]
    for x in xs: b=C.front(x,C.head+.05); v+=[b+(0,.0,.0),b+(0,.17,-.10),b+(0,.175,-.115),b+(0,.0,-.03)]
    vis=M.raw(v,[(4*i+j,4*i+(j+1)%4,4*i+4+(j+1)%4,4*i+4+j) for i in range(14) for j in range(4)]+[(0,1,2,3),(56,57,58,59)],'Glas'); M._bev(vis.data,0); M.text(call,(.78,C.front(.78,C.head)[1]+.155,C.head-.0),.07,'Weiss','+y')
    # Stoßfänger, vorn weiß, unten schwarz
    B=Cab(f,h,yb,top); yk=ax+ry+.045
    def bump(z0,z1,o,m,back=None):
        V=[]
        for z,e in((z0,-.03),(z0+.03,0),(z1-.03,0),(z1,-.03)):
            hh,ff,r=h+o+e-.005,f+o+e+.10,.30; q=[(hh,yk)]+[(hh-r+r*np.cos(k),ff-r+r*np.sin(k)) for k in np.linspace(0,np.pi/2,9)]; V+=[(x,y,z) for x,y in q]+[(-x,y,z) for x,y in q[::-1]]
        n=len(V)//4; o2=M.raw(V,[tuple(range(n)),tuple(range(3*n,4*n))]+[(i*n+j,i*n+(j+1)%n,i*n+n+(j+1)%n,i*n+n+j) for i in range(3) for j in range(n)],m); M._bev(o2.data,0)
    bump(.55,.955,.015,'Weiss'); bump(.40,.575,-.02,'Dunkelgrau'); fy=f+.115
    M.box((0,fy+.002,.76),(1.02,.02,.17),'Schwarz',.01)
    for z in(.72,.76,.80): M.box((0,fy+.014,z),(.98,.012,.012),'Dunkelgrau')
    M.box((0,fy+.012,.632),(.54,.014,.115),'Schwarz',.004); M.box((0,fy+.020,.632),(.52,.006,.105),'Weiss'); M.box((.238,fy+.0235,.632),(.045,.002,.10),'Plakette'); M.text('FC  112',(-.02,fy+.0245,.632),.070,'Schwarz','+y',.36)
    for s in(-1,1):
        # Scheinwerfer um die Ecke gezogen
        q=lambda x,z,o=0:(lambda hh,ff,r:np.array((s*x,ff-(r-np.sqrt(max(r*r-np.clip(x-(hh-r),0,r*.995)**2,0)))+o,z)))(h+.010,f+.115,.30)
        def lamp(x0,x1,z0,z1,o,m,n=10):
            xs=np.linspace(x0,x1,n); v=[q(x,z,o) for x in xs for z in(z0,z1)]; M.raw(v,[(2*i,2*i+1,2*i+3,2*i+2) if s>0 else (2*i,2*i+2,2*i+3,2*i+1) for i in range(n-1)],m)
        lamp(.60,h-.035,.665,.895,.003,'Schwarz',12)
        for x,rr in((.71,.078),(.90,.070)):
            c=q(x,.79); M.lathe((c[0],c[1]-.0,c[2]),'y',[(rr+.012,.0),(rr+.012,.014),(rr,.016)],'Chrom',22); M.lathe((c[0],c[1],c[2]),'y',[(rr,.012),(rr*.55,.017),(.0005,.019)],'Scheinwerfer',22)
        lamp(.62,1.06,.680,.698,.010,'Scheinwerfer',10); lamp(1.03,h-.045,.715,.875,.006,'Blinker',5)
        c=q(.86,.61); M.lathe((c[0],c[1]-.01,.60),'y',[(.052,0),(.052,.018),(.0005,.022)],'Scheinwerfer',16)
        M.tube((s*.42,fy-.02,.50),(s*.42,fy+.03,.50),.028,'Lack',8)
        # Radlauf, Trittstufen, Spritzlappen
        arch_trim(M,s,h,ax,ry,zb); y0,y1=f-.30,yk
        for z,d in((.52,.0),(.80,.03)): M.box((s*(h-.10-d),(y0+y1)/2+.03,z),(.24,y0-y1+.10,.035),'Riffel',.006)
        M.box((s*(h-.23),(y0+y1)/2,.72),(.04,y0-y1+.1,.62),'Schwarz')
        if crew:
            yy=(ax-ry-.05+yb)/2; M.box((s*(h-.10),yy+.04,.50),(.24,ax-ry-yb-.16,.035),'Riffel',.006); M.box((s*(h-.24),yy,.56),(.04,ax-ry-yb-.05,.20),'Schwarz')
        # Spiegel auf zwei Armen, dazu Rampenspiegel
        r0,r1=C.side(s,f-.36,C.head-.02),C.side(s,f-.34,1.66); mx=h+.27; my=f+.02
        M.tube(r0,(s*mx,my,C.head-.12),.017,'Schwarz',7); M.tube(r1,(s*mx,my,1.78),.017,'Schwarz',7)
        M.box((s*(mx+.005),my+.01,2.18),(.235,.10,.44),'Schwarz',.04,seg=3); M.box((s*(mx+.005),my-.043,2.18),(.195,.006,.39),'Spiegel'); M.box((s*(mx+.005),my+.01,1.86),(.235,.10,.19),'Schwarz',.035,seg=3); M.box((s*(mx+.005),my-.043,1.86),(.195,.006,.15),'Spiegel')
        # Haltestangen hinter den Türen
        for y in([doors[0][0]-.055] if crew else [doors[0][0]-.10]):
            A,Bq=C.side(s,y,1.30,.035),C.side(s,y,2.10,.035); M.tube(A,Bq,.013,'Leuchtgelb',7)
            for z in(1.32,2.08): M.tube(C.side(s,y,z,-.01),C.side(s,y,z,.035),.011,'Schwarz',5)
    # Innenraum
    M.box((0,f-.42,1.42),(W-.30,.40,.26),'Schwarz',.05,seg=2); M.box((0,(f+yb)/2-.1,1.03),(W-.2,f-yb-.3,.05),'Schwarz'); wc=(-.62,f-.70,1.60)
    t=np.linspace(0,2*np.pi,17); ring=[(wc[0]+.21*np.cos(k),wc[1]+.10*np.sin(k),wc[2]+.18*np.sin(k)) for k in t]
    for p,q3 in zip(ring[:-1],ring[1:]): M.tube(p,q3,.015,'Schwarz',5)
    M.tube((wc[0],wc[1]+.12,1.42),wc,.03,'Schwarz',6)
    for x in(-.62,.62)+((0,) if not crew else ()): seat(M,x,f-1.18,1.18)
    if crew:
        for x in(-.80,-.27,.27,.80): seat(M,x,yb+.42,1.08)
        for x in(-.80,.80): M.lathe((x,yb+.20,1.35),'z',[(.0005,0),(.075,.03),(.08,.45),(.04,.52),(.0005,.53)],'Leuchtgelb',12)
    return C,leaves

def roof_lights(M,C,W,rear_y,rear_z,both=True):
    """Warnbalken vorn und Blaulichter am Heck. Die Hauben sind eigene Netze, damit das Spiel sie leuchten lässt."""
    y=C.f-.98; z=C.top; M.box((0,y,z+.045),(1.80,.30,.05),'Schwarz',.02,seg=2); M.box((0,y,z+.115),(.62,.24,.11),'Weiss',.02,seg=2); M.text('FEUERWEHR',(0,y+.1215,z+.115),.062,'Lack','+y',.54)
    for s in(-1,1):
        for x in(-.18,.18): M.box((x*s,y,z+.01),(.06,.2,.04),'Schwarz')
    for i,s in enumerate((-1,1)):
        B=Mesh(f'Blaulicht{i}'); B.box((s*.605,y,z+.130),(.56,.27,.135),'Blaulicht',.05,seg=4)
        c=C.front(s*.66,1.225); B.box((c[0],c[1]+.040,1.225),(.17,.03,.065),'Blaulicht',.012,seg=2); B.box((s*(W/2-.17),rear_y,rear_z),(.20,.20,.13),'Blaulicht',.045,seg=3); B.join()
        M.box((s*.605,y,z+.066),(.58,.29,.02),'Chrom',.008); M.box((s*(W/2-.17),rear_y,rear_z-.075),(.22,.22,.03),'Schwarz',.008)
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
