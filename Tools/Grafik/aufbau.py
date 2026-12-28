"""Löschfahrzeuge und Gerätewagen im Stil eines echten HLF 20 (nach Fotos): kurzes Fahrerhaus, weiße Stoßstange und
Kotflügel, Mannschaftsraum im Aufbau mit schwarzem Glasband, Ortsbild auf den Rollläden. Selbst gebaut, ohne
Herstellerzeichen; Wappen und Ortsbild sind erfunden. Aufruf: python aufbau.py <Ausgabe> [hlf20|lf10|tlf|rw|gw|gwl]"""
import os,sys; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from lkw import *
from koffer import *
W=2.5; H=W/2; ARCH=.64; STRIPE=(1.20,1.36)

def layout(length,rear,roof=3.12,crew_length=0,top=2.80):
    """Maße des nächsten Fahrzeugs: Länge, hinterer Überhang, Dachhöhe, Länge des Mannschaftsraums, Höhe des Fahrerhauses."""
    global L,F,R,AX,RX,CAB,CREW,ROOF,TOP
    L,ROOF,TOP=length,roof,top; F=L/2; R=-F+.10; AX=F-1.36; RX=-F+rear; CAB=F-1.81; CREW=(F-1.88,F-1.88-crew_length)

class ShortCab(Cab):
    """Fahrerhaus mit hoher, gewölbter Frontscheibe und breiter, senkrechter Maske."""
    def __init__(s):
        up=lambda z:np.where(np.array(z)>1.70,1.70+(np.array(z)-1.70)*(TOP-1.70)/1.10,z)    # niedriges Fahrerhaus: nur der obere Teil schrumpft
        super().__init__(F,H-.02,CAB,TOP); s.sill,s.head=1.70,float(up(2.50))
        s.F=Curve(up([.40,.95,1.20,1.45,1.70,2.10,2.50,2.62,2.72,2.78,2.80]),[F-.02,F-.01,F,F-.01,F-.05,F-.17,F-.33,F-.41,F-.54,F-.72,F-.90])
        s.H=Curve(up([.40,1.0,1.55,1.75,2.50,2.62,2.72,2.78,2.80]),[H-.03,H-.02,H-.02,H-.03,H-.115,H-.15,H-.22,H-.34,H-.48])
        s.R=Curve(up([.40,1.2,1.70,2.50,2.80]),[.27,.29,.33,.36,.38])

def front(M,C):
    f0=lambda x,z,o=0:tuple(C.front(x,z,o))
    # Schriftfeld in Weiß unter der Scheibe
    Shape(C,0,-.98,.98,1.415,lambda x:1.635+.02*abs(x),.05,16).patch(M,'Weiss',.006,4); M.text('FEUERWEHR',f0(0,1.53,.013),.135,'Schwarz','+y',1.42)
    # Kühlermaske: nach unten schmaler, vier breite Lamellen mit heller Kante
    g=Shape(C,0,-.88,.88,lambda x:.99+.10*max(0,abs(x)-.62)/.26,1.395,.07,16); g.patch(M,'Schwarz',.004); g.ring(M,.022,'Dunkelgrau',.024)
    for z in(1.07,1.155,1.24,1.325):
        w=.83; xs=np.linspace(-w,w,13)
        for p,q in zip(xs[:-1],xs[1:]):
            A,B=C.front(p,z,.028),C.front(q,z,.028); m=(A+B)/2; M.box(m,(abs(q-p)+.003,.05,.056),'Dunkelgrau'); M.box(m+(0,.027,.022),(abs(q-p)+.003,.006,.014),'Chrom')
    # Wischer
    for x in(-.70,.06):
        M.tube(C.front(x,1.665,.035),C.front(x+.42,1.86,.022),.011,'Schwarz',5); M.tube(C.front(x+.10,1.735,.014),C.front(x+.78,1.93,.014),.010,'Schwarz',5); q=C.front(x,1.665,.02); M.lathe(tuple(q),'y',[(.032,0),(.032,.03),(.0005,.035)],'Schwarz',8)
    # Sonnenblende
    xs=np.linspace(-.94,.94,17); v=[]
    for x in xs: b=C.front(x,C.head+.07); v+=[b,b+(0,.16,-.13),b+(0,.165,-.145),b+(0,0,-.03)]
    o=M.raw(v,[(4*i+j,4*i+(j+1)%4,4*i+4+(j+1)%4,4*i+4+j) for i in range(16) for j in range(4)]+[(0,1,2,3),(64,65,66,67)],'Glas'); M._bev(o.data,0)
    # Stoßfänger: weiß, Ecken um die Scheinwerfer gezogen, unten schwarzer Unterfahrschutz
    back=AX+ARCH+.03; r=.32; ext=.13
    def corner(x,z,o=0): hh,ff=H+.012,F+ext; return ff-(r-np.sqrt(max(r*r-np.clip(abs(x)-(hh-r),0,r*.995)**2,0)))+o
    def band(z0,z1,o,m,cut=.03):
        V=[]
        for z,e in((z0,-cut),(z0+cut,0),(z1-cut,0),(z1,-cut)):
            hh,ff=H+.012+o+e,F+ext+o+e; q=[(hh,back)]+[(hh-r+r*np.cos(k),ff-r+r*np.sin(k)) for k in np.linspace(0,np.pi/2,10)]; V+=[(x,y,z) for x,y in q]+[(-x,y,z) for x,y in q[::-1]]
        n=len(V)//4; b=M.raw(V,[tuple(range(n)),tuple(range(3*n,4*n))]+[(i*n+j,i*n+(j+1)%n,i*n+n+(j+1)%n,i*n+n+j) for i in range(3) for j in range(n)],m); M._bev(b.data,0)
    band(.50,.975,0,'Weiss'); band(.36,.52,-.05,'Schwarz'); y=F+ext
    M.box((0,y+.001,.80),(1.02,.02,.15),'Schwarz',.012)
    for z in(.765,.80,.835): M.box((0,y+.013,z),(.98,.012,.012),'Dunkelgrau')
    M.box((0,y+.006,.615),(.56,.016,.125),'Schwarz',.004); M.box((0,y+.016,.615),(.52,.006,.105),'Weiss'); M.box((.238,y+.0195,.615),(.045,.002,.10),'Plakette'); M.text('FC  112',(-.02,y+.0205,.615),.070,'Schwarz','+y',.36)
    for s in(-1,1):
        def lamp(x0,x1,z0,z1,o,m,n=12,slant=0):
            xs=np.linspace(x0,x1,n); v=[(s*x,corner(x,z,o),z+(slant*(x-x0) if z==z1 else 0)) for x in xs for z in(z0,z1)]; M.raw(v,[(2*i,2*i+1,2*i+3,2*i+2) if s>0 else (2*i,2*i+2,2*i+3,2*i+1) for i in range(n-1)],m)
        # Klarglas mit zwei Linsen, Tagfahrlicht darunter, Blinker außen
        lamp(.66,H-.03,.69,.895,.004,'Schwarz',14,.05); lamp(.68,H-.05,.705,.885,.007,'Alu',14,.05)
        for x,rr in((.77,.050),(.905,.046)):
            yy=corner(x,.80); M.lathe((s*x,yy,.80),'y',[(rr+.018,.004),(rr+.018,.014),(rr,.018)],'Schwarz',20); M.lathe((s*x,yy,.80),'y',[(rr,.014),(rr*.5,.019),(.0005,.021)],'Scheinwerfer',20)
        lamp(.70,1.06,.712,.728,.012,'Scheinwerfer',10); lamp(1.04,H-.055,.75,.90,.012,'Blinker',5)
        M.lathe((s*.80,y-.015,.595),'y',[(.052,0),(.052,.012),(.040,.014)],'Schwarz',16); M.lathe((s*.80,y-.015,.595),'y',[(.040,.010),(.0005,.018)],'Scheinwerfer',16); M.tube((s*.40,y-.06,.44),(s*.40,y+.03,.44),.030,'Lack',8)
        M.box((s*.60,C.f+.045,.985),(.20,.14,.02),'Riffel',.004)
        # Kotflügel in Weiß und Einstieg
        t=np.linspace(.12,np.pi-.03,22); v=[]
        for k in t:
            for rr,xx in((ARCH-.012,H-.16),(ARCH-.012,H+.022),(ARCH+.115,H+.012),(ARCH+.125,H-.05)): v.append((s*xx,AX+rr*np.cos(k),WR+rr*np.sin(k)))
        n=len(t); o=M.raw(v,[(4*i+j,4*i+(j+1)%4,4*i+4+(j+1)%4,4*i+4+j) for i in range(n-1) for j in range(4)]+[(0,1,2,3),tuple(range(4*n-4,4*n))],'Weiss'); M._bev(o.data,0)
        well(M,AX,ARCH-.015,H)
        yy=F-.36
        for z,d in((.50,.05),(.80,.08)): M.box((s*(H-.10-d),yy,z),(.26,.52,.035),'Riffel',.006)
        M.box((s*(H-.27),yy,.70),(.04,.56,.62),'Schwarz')
        for a in(-.27,.27): M.box((s*(H-.13),yy+a,.66),(.24,.03,.36),'Schwarz',.006)
        # Spiegel in einem hohen schwarzen Gehäuse, Rampenspiegel über der Scheibe
        mx=H+.235; my=F-.20
        dz=min(0,C.head-2.50)
        for z in(1.86+dz/2,2.46+dz): M.tube(C.side(s,F-.52,min(z,C.head-.10),-.02),(s*(mx-.06),my,z),.018,'Schwarz',7)
        M.box((s*mx,my,2.24+dz),(.255,.13,.50),'Schwarz',.05,seg=3); M.box((s*mx,my-.066,2.27+dz),(.205,.006,.34),'Spiegel'); M.box((s*mx,my,1.885+dz),(.255,.13,.20),'Schwarz',.045,seg=3); M.box((s*mx,my-.066,1.885+dz),(.205,.006,.14),'Spiegel')
        # Runde Blaulichter auf Haltern an den Dachecken
        M.box((s*.88,F-.86,TOP-.03),(.30,.26,.09),'Schwarz',.02,seg=2); M.lathe((s*.88,F-.86,TOP+.01),'z',[(.115,0),(.125,.01),(.125,.035),(.105,.04)],'Chrom',24)
    M.tube((1.10,F-.02,.96),(1.12,F+.03,1.60),.007,'Schwarz',5)    # Peilstab
    M.box((0,F-1.10,TOP+.02),(.92,.42,.13),'Weiss',.05,seg=3); M.text('FEUERWEHR',(0,F-.888,TOP+.025),.062,'Lack','+y',.62)

def cab(M):
    """Fahrerhaus mit ausgeschnittenen Türen, Scheiben und Inneneinrichtung."""
    C=ShortCab(); k=(TOP-1.70)/1.10; zs=sorted(set(np.round([.60,.8,.95,1.1,1.25,1.4,1.5,1.6]+[1.70+(z-1.70)*k for z in [1.7,1.85,2.0,2.15,2.3,2.4]+list(np.linspace(2.5,2.72,7))+[2.745,2.765,2.78,2.79,2.80]],3))); roof_in=TOP-.08
    S=C.solid(M,zs,'Lack'); K=C.solid(M,[1.0]+[z for z in zs if 1.05<z<roof_in-.015]+[roof_in],'Innen',T); M.o.remove(S); M.o.remove(K); boolean(S,K,'DIFFERENCE')
    t=np.linspace(0,2*np.pi,48,endpoint=False)
    for s in(-1,1): c=M.prism([(AX+ARCH*np.cos(k),WR+ARCH*np.sin(k)) for k in t],s*(H-.62),s*(H+.2),'Schwarz'); M.o.remove(c); boolean(S,c,'DIFFERENCE')
    ws=Shape(C,0,-H+.14,H-.14,lambda x:C.sill+.03*(abs(x)/H)**2,C.head,.09,24); boolean(S,ws.cutter(M,.12,-.35),'DIFFERENCE'); ws.patch(M,'Scheibe',-.012); ws.ring(M,.040,'Schwarz',.005)
    p1=F-.47; p0=CAB+.13; leaves=[]
    for s in(-1,1):
        lo=lambda y:arch_z(y,AX,ARCH+.13,1.0); D=Shape(C,s,p0,p1,lo,C.head+.03,.07,14); leaf=copy(S); boolean(leaf,D.grow(-.007).cutter(M,.10,-.12),'INTERSECT'); boolean(S,D.cutter(M,.10,-.12),'DIFFERENCE')
        # Unterkante des Fensters fällt nach vorn ab
        G=Shape(C,s,p0+.09,p1-.10,lambda y:1.70-.20*np.clip((y-(p1-.62))/.34,0,1),lambda y:min(C.head-.05,1.98*(1 if TOP>2.7 else .95)+(p1-.10-y)*2.6),.07,20)
        boolean(leaf,G.cutter(M,.10,-.2),'DIFFERENCE'); Q=M if s<0 else Mesh('TuerVorn'); Q.o.append(leaf); G.patch(Q,'Scheibe',-.012); G.ring(Q,.026,'Schwarz',.004)
        q=C.side(s,p0+.15,1.45); Q.box((q[0]+s*.002,p0+.15,1.45),(.012,.21,.09),'Schwarz',.004); Q.box((q[0]+s*.022,p0+.15,1.465),(.030,.175,.034),'Schwarz',.010,seg=2)
        Q.box((s*(H-.11),(p0+p1)/2,1.36),(.05,(p1-p0)*.8,.36),'Innen',.02); Q.box((s*(H-.15),(p0+p1)/2,1.56),(.06,.45,.05),'Schwarz',.01)
        lz=lambda y:max(lo(y)+.02,STRIPE[0]); Shape(C,s,p0+.012,p1-.012,lz,lambda y:max(lo(y)+.03,STRIPE[1]),.002,14).patch(Q,'Leuchtgelb',.0035,3)
        # Erfundenes Wappen: Schild mit Flamme
        x=float(C.side(s,p0+.55,1.42,.008)[0]); y0=p0+.60; sh=[(-.085,.10),(.085,.10),(.085,-.02),(.05,-.09),(0,-.125),(-.05,-.09),(-.085,-.02)]
        def flat(P,m,o,k=1): Q.raw([(x+s*o,y0+a*k,1.47+b*k) for a,b in P],[tuple(range(len(P)))[::-1 if s>0 else 1]],m)
        flat(sh,'Weiss',.0,1); flat(sh,'Lack',.002,.86); flat([(0,.075),(.030,.025),(.045,-.02),(.028,-.065),(0,-.08),(-.028,-.065),(-.045,-.02),(-.018,.01)],'Gelb',.004)
        if s>0: Q.hinge=(H-.03,p1-.02,0); leaves.append(Q)
        Shape(C,s,p1+.012,F-.20,*STRIPE,.002,6).patch(M,'Leuchtgelb',.0035,2); Shape(C,s,CAB+.005,p0-.012,*STRIPE,.002,3).patch(M,'Leuchtgelb',.0035,2)
        A,B=C.side(s,p0-.06,1.45,.04),C.side(s,p0-.06,C.head-.35,.04); M.tube(A,B,.014,'Schwarz',7)
        for z in(1.47,C.head-.37): M.tube(C.side(s,p0-.06,z,-.01),C.side(s,p0-.06,z,.04),.011,'Schwarz',5)
    M.o.append(S)
    M.box((0,F-.50,1.50),(W-.36,.40,.26),'Schwarz',.05,seg=2); M.box((0,(F+CAB)/2-.1,1.03),(W-.2,F-CAB-.3,.05),'Schwarz'); wc=np.array((-.60,F-.78,1.68)); t=np.linspace(0,2*np.pi,17)
    ring=[wc+(.21*np.cos(k),.10*np.sin(k),.18*np.sin(k)) for k in t]
    for p,q in zip(ring[:-1],ring[1:]): M.tube(p,q,.015,'Schwarz',5)
    M.tube(wc+(0,.12,-.18),wc,.03,'Schwarz',6)
    for x in(-.60,.60): seat(M,x,F-1.26,1.22)
    return C,leaves

def crew(M):
    """Mannschaftsraum als vorderer Teil des Aufbaus: hohler Körper, schwarzes Glasband, Tür mit Trittstufen."""
    a,b=CREW; prof=[(a,ROOF),(b,ROOF),(b,.52),(a-.10,.52),(a,.62)]
    S=M.prism(prof,-H,H,'Lack',.035,3); M.o.remove(S); K=M.box((0,(a+b)/2,(ROOF+.74)/2),(W-.12,a-b-.10,ROOF-1.10),'Innen'); M.o.remove(K); boolean(S,K,'DIFFERENCE')
    d1=a-.20; d0,z0,z1=d1-.97,.94,ROOF-.42; leaves=[]
    for s in(-1,1):
        cut=M.box((s*H,(d0+d1)/2,(z0+z1)/2),(.34,d1-d0,z1-z0),'Schwarz',.0); M.o.remove(cut); boolean(S,cut,'DIFFERENCE')
        rec=M.box((s*H,(d0+d1)/2,.73),(.62,d1-d0-.10,.36),'Schwarz'); M.o.remove(rec); boolean(S,rec,'DIFFERENCE')
        e=s*(H+.004)
        def pane(Q,y0,y1,za,zb,m,o=.0,t=.010): Q.box((e+s*o,(y0+y1)/2,(za+zb)/2),(t,y1-y0,zb-za),m,.003)
        pane(M,d1+.010,a-.045,1.02,z1,'Glas'); pane(M,b+.05,d0-.010,1.02,z1,'Glas'); pane(M,d1+.012,a-.045,*STRIPE,'Leuchtgelb',.004); pane(M,b+.05,d0-.012,*STRIPE,'Leuchtgelb',.004)
        Q=M if s<0 else Mesh('TuerHinten'); wy,wz=(d0+.12,d1-.12),(1.52,z1-.12)
        leaf=Q.box((s*(H-.025),(d0+d1)/2,(z0+z1)/2),(.05,d1-d0-.014,z1-z0-.014),'Glas',.0); Q.o.remove(leaf); w=Q.box((s*H,sum(wy)/2,sum(wz)/2),(.3,wy[1]-wy[0],wz[1]-wz[0]),'Schwarz',.05,seg=3); Q.o.remove(w); boolean(leaf,w,'DIFFERENCE'); Q.o.append(leaf)
        Q.box((s*(H-.020),sum(wy)/2,sum(wz)/2),(.012,wy[1]-wy[0]+.02,wz[1]-wz[0]+.02),'Scheibe'); pane(Q,d0+.010,d1-.010,z0+.01,1.05,'Lack',-.002); pane(Q,d0+.010,d1-.010,*STRIPE,'Leuchtgelb',.002)
        Q.box((s*(H+.012),d0+.17,1.43),(.02,.20,.085),'Schwarz',.006); Q.box((s*(H+.034),d0+.17,1.44),(.03,.17,.034),'Dunkelgrau',.010,seg=2); Q.box((s*(H-.075),(d0+d1)/2,1.22),(.05,.72,.42),'Innen',.02)
        if s>0: Q.hinge=(H-.03,d1-.02,0); leaves.append(Q)
        M.text('FEUERWEHR',(e+s*.008,(d0+b)/2+.005,1.12),.050,'Weiss','+x' if s>0 else '-x',.26)
        for z,x in((.58,.12),(.80,.24)): M.box((s*(H-x),(d0+d1)/2,z),(.26,d1-d0-.13,.035),'Riffel',.006); M.box((s*(H-x+.128),(d0+d1)/2,z),(.008,d1-d0-.16,.030),'Leuchtgelb')
        M.tube((s*(H+.045),d0-.09,1.55),(s*(H+.045),d0-.09,z1-.25),.015,'Leuchtgelb',7)
        for z in(1.57,z1-.27): M.tube((s*(H-.01),d0-.09,z),(s*(H+.045),d0-.09,z),.011,'Schwarz',5)
    M.o.append(S); M.box((0,(a+b)/2,.93),(W-.2,a-b-.12,.04),'Riffel')
    for x in(-.78,-.26,.26,.78): seat(M,x,b+.42,1.10); M.lathe((x,b+.16,1.42),'z',[(.0005,0),(.075,.03),(.08,.45),(.04,.52),(.0005,.53)],'Leuchtgelb',12)
    return leaves

def skyline(M,s,x,parts,shift=0,height=1):
    """Erfundenes Ortsbild über den Rollläden: Hügel, Dächer und ein Kirchturm, als Fläche unter einer blauen Linie."""
    P=[(.70,1.36),(.35,1.38),(.10,1.46),(-.18,1.43),(-.45,1.55),(-.60,1.50),(-.80,1.50),(-.80,1.66),(-.95,1.78),(-1.10,1.66),(-1.10,1.52),(-1.32,1.52),(-1.32,1.74),(-1.40,1.86),(-1.47,2.32),(-1.54,1.86),(-1.62,1.74),(-1.62,1.50),(-1.85,1.50),(-2.02,1.64),(-2.19,1.50),(-2.50,1.46),(-2.85,1.56),(-3.25,1.42),(-4.02,1.38)]
    ys,zs=np.array(P)[::-1].T; ys=ys+shift; zs=STRIPE[1]+(zs-STRIPE[1])*height; top=lambda y:np.interp(y,ys,zs)
    for a,b in parts:
        k=np.unique(np.r_[b+.012,ys[(ys>b+.012)&(ys<a-.012)],a-.012]); n=len(k); q=lambda v,f,m:M.raw(v,[t if s>0 else t[::-1] for t in f],m); f=[(2*i,2*i+2,2*i+3,2*i+1) for i in range(n-1)]
        q([p for y in k for p in((x,y,STRIPE[0]),(x,y,top(y)))],f,'Leuchtgelb'); q([p for y in k for p in((x+s*.002,y,top(y)-.018),(x+s*.002,y,top(y)+.018))],f,'Plakette')

def body(M,edges,label=None):
    """Geräteaufbau. edges: Rollläden je Seite als Abstände vom vorderen Rand, None bis zum Heck; dazwischen glatte Wand."""
    ya=CREW[1]-.02; z1=ROOF-.40; parts=[(ya-a,ya-b if b else R+.13) for a,b in edges]; low=[.66 if b>RX+.62 or a<RX-.62 else 1.26 for a,b in parts]; hw=H-.36; art=.5 if label else 1    # unter einer Aufschrift bleibt das Ortsbild flach
    N=[((s*H,(a+b)/2,(zl+z1)/2),(.12,a-b,z1-zl)) for (a,b),zl in zip(parts,low) for s in(-1,1)]+[((0,R,(1+z1)/2),(2*hw,.12,z1-1))]; shell(M,W,ya,R,ROOF,RX,.6,N,arch=.655)
    ends=[ya-.02]+[y for p in parts for y in p]+[R+.05]; walls=[(a-(.0 if i==0 else .032),b+(.0 if i==len(parts) else .032)) for i,(a,b) in enumerate(zip(ends[::2],ends[1::2]))]
    for s in(-1,1):
        e=s*(H+.004); fc='+x' if s>0 else '-x'
        for (a,b),zl in zip(parts,low):
            shutter(M,s,W,a-.004,b+.004,zl,z1)
            for y in(a+.018,b-.018): M.box((e,y,(zl+z1)/2),(.012,.036,z1-zl+.07),'Alu',.003)
            for z in(zl-.018,z1+.018): M.box((e,(a+b)/2,z),(.012,a-b+.07,.036),'Alu',.003)
        skyline(M,s,s*(H-.05+.0135),[(a-.04,b+.04) for a,b in parts],RX+1.72,art)
        if parts: M.text('112',(s*(H-.05+.015),(parts[-1][0]+parts[-1][1])/2,z1-.42),.24,'Plakette',fc,.50)
        for a,b in walls:
            if a-b>.4: skyline(M,s,e,[(a+.012,b-.012)],RX+1.72,art)
            else: M.box((e,(a+b)/2,sum(STRIPE)/2),(.006,a-b,STRIPE[1]-STRIPE[0]),'Leuchtgelb')
        if label: M.text(label[0],(e,ya-label[1],label[2]),label[3]*.15,'Weiss',fc,label[3])
        # Konturlinien oben und unten, Umfeldbeleuchtung, Seitenmarkierung
        for y0,y1,z,h in((CREW[0]-.05,R+.05,ROOF-.10,.05),(CREW[0]-.05,R+.05,ROOF-.30,.022),(RX-.80,R+.05,.585,.05),(ya-.05,RX+.80,.585,.05)): M.box((s*(H+.002),(y0+y1)/2,z),(.006,y0-y1,h),'Leuchtgelb')
        M.text('FEUERWEHR',(e,RX,ROOF-.20),.105,'Weiss',fc,1.35)
        for y in np.linspace(CREW[0]-.4,R+.45,4): M.box((s*(H+.012),y,ROOF-.045),(.035,.36,.045),'Scheinwerfer',.008)
        for y in(ya-.35,RX+1.15,RX-1.1,R+.25): M.box((s*(H+.006),y,.545),(.014,.12,.040),'Blinker',.004)
        well(M,RX,.650,H); M.box((s*(H-.02),(CREW[0]+R)/2,ROOF+.035),(.05,CREW[0]-R-.10,.07),'Alu',.012)
        for y in np.linspace(CREW[0]-.3,R+.2,7): M.tube((s*(H-.05),y,ROOF+.05),(s*(H-.05),y,ROOF+.22),.013,'Alu',6)
        M.tube((s*(H-.05),CREW[0]-.3,ROOF+.22),(s*(H-.05),R+.2,ROOF+.22),.018,'Alu',7)
    # Heck mit Rollladen, Warnstreifen und Aufstiegsleiter
    n=int((z1-1.10)/.062); zz=np.linspace(1.10,z1,n+1); v=[]
    for a,b in zip(zz[:-1],zz[1:]):
        for z,o in((a,.007),(a+.35*(b-a),-.011),(a+.65*(b-a),-.011),(b,.007)): v+=[(-hw,R+.05+o,z),(hw,R+.05+o,z)]
    M.raw(v,[(2*i,2*i+1,2*i+3,2*i+2) for i in range(len(v)//2-1)],'Rollladen'); M.box((0,R+.04,1.05),(2*hw,.03,.10),'Alu',.005); M.tube((-hw+.2,R-.01,1.06),(hw-.2,R-.01,1.06),.013,'Schwarz',8)
    for s in(-1,1): M.box((s*(hw+.018),R-.004,(1+z1)/2),(.036,.012,z1-.93),'Alu',.003); chevrons(M,s*(H-.19),R-.004,1.02,z1+.02,.28,s)
    M.box((0,R-.004,z1+.018),(2*hw,.012,.036),'Alu',.003); M.text('FEUERWEHR',(0,R-.006,ROOF-.17),.15,'Weiss','-y',1.5); rear_lights(M,W,R,.80); M.box((0,R-.05,.42),(W-.5,.24,.03),'Riffel'); M.text('112',(0,R+.036,1.95),.30,'Plakette','-y',.62)
    for x in(hw-.02,hw-.36): M.tube((x,R-.13,1.0),(x,R-.13,ROOF+.32),.018,'Alu',7); M.tube((x,R-.13,ROOF+.32),(x,R+.25,ROOF+.32),.018,'Alu',7); M.tube((x,R-.13,1.05),(x,R,1.05),.014,'Alu',6)
    for z in np.arange(1.1,ROOF+.1,.28): M.tube((hw-.36,R-.13,z),(hw-.02,R-.13,z),.014,'Alu',6)

def roof(M,ladders=2,box=2.9,hoses=True,mast=True,monitor=False):
    """Dach: Leitern rechts, Gerätekasten links, Saugschläuche, Lichtmast, Werfer."""
    y0=CREW[0]; z=ROOF; M.box((0,RX,1.09),(W-.3,.70,.10),'Unterboden')    # verdeckt die Lücke zwischen den Radkästen
    treads(M,-H+.09,H-.09,R+.06,y0-.06,z+.006); end=y0-1.42
    if ladders>0: roof_ladder(M,.80,R+.15,end,z+.14)
    if ladders>1: roof_ladder(M,.36,R+.35,end-.6,z+.14,.40)
    if box:
        c=(R+.55+end-.35)/2; M.box((-.72,c,z+.19),(.62,box,.32),'Alu',.02,seg=2); M.box((-.72,c,z+.355),(.64,box+.02,.02),'Riffel',.004)
        for k in(-.32,0,.32): M.box((-.40,c+k*box,z+.27),(.02,.10,.06),'Schwarz')
    for k in(0,1) if hoses else (): M.tube((-.12+k*.14,R+.4,z+.08),(-.12+k*.14,R+2.0,z+.08),.058,'Schwarz',12); M.lathe((-.12+k*.14,R+2.0,z+.08),'y',[(.07,0),(.07,.09),(.05,.09)],'Alu',12)
    if monitor:    # Werfer auf dem Dach
        y=end-1.0; M.box((-.10,y,z+.08),(.50,.50,.14),'Stahl',.02); M.lathe((-.10,y,z+.14),'z',[(.10,0),(.10,.12),(.06,.14),(.06,.32),(.0005,.33)],'Lack',14); M.tube((-.10,y-.14,z+.42),(-.10,y+.50,z+.52),.048,'Lack',12); M.lathe((-.10,y+.50,z+.52),'y',[(.048,0),(.075,.14),(.062,.18),(.0005,.14)],'Schwarz',14)
    if mast:    # eingeklappter Lichtmast
        y=y0-.92; M.box((-.30,y,z+.07),(1.25,.18,.10),'Dunkelgrau',.02); M.tube((-.80,y,z+.12),(-.80,y,z+.26),.035,'Alu',8)
        for k in range(4): M.box((-.76+k*.28,y,z+.22),(.24,.14,.17),'Dunkelgrau',.015); M.box((-.76+k*.28,y+.074,z+.22),(.21,.008,.14),'Scheinwerfer')
    M.box((.55,y0-.62,z+.07),(.62,.70,.14),'Weiss',.04,seg=2); horns(M,F-1.50,TOP-.02,0); y=y0-.32
    for x in(-.95,-.62): M.tube((x,y,z),(x,y-.05,z+.62),.006,'Schwarz',5); M.lathe((x,y,z),'z',[(.03,0),(.02,.05),(.0005,.05)],'Schwarz',8)

def beacons(M,C,rear):
    """Die Hauben sind eigene Netze, damit das Spiel sie leuchten lässt. rear: Ort der hinteren Blaulichter."""
    x,y,z=rear
    for i,s in enumerate((-1,1)):
        B=Mesh(f'Blaulicht{i}'); B.lathe((s*.88,F-.86,TOP+.05),'z',[(.105,0),(.108,.03),(.102,.15),(.085,.185),(.05,.20),(.0005,.205)],'Blaulicht',24); B.box(C.front(s*.60,1.20,.055),(.20,.035,.055),'Blaulicht',.012,seg=2); B.box((s*x,y,z+.16),(.22,.22,.15),'Blaulicht',.05,seg=3); B.join()
        M.box((s*x,y,z+.07),(.24,.24,.05),'Schwarz',.01)

def start(): reset(); standard(); mat('Glas',(.006,.007,.009),.08)

def truck(name,out,edges,label=None,**top):
    start(); M=Mesh('Aufbau'); C,doors=cab(M); front(M,C)
    if CREW[0]-CREW[1]>.1: doors+=crew(M)
    M.box((0,(CAB+CREW[0])/2,1.75),(W-.30,.10,1.75),'Schwarz')    # Spalt zwischen Fahrerhaus und Aufbau
    body(M,edges,label); roof(M,**top); beacons(M,C,(H-.17,R+.20,ROOF)); chassis(M,W,L,AX,RX,F-.45); M.join(); wheels(W,AX,RX)
    for d in doors: part(d,d.hinge)
    finish(name,f'{out}/{name}.glb',out,('RadVorn','RadHinten'))

JOBS={'hlf20':((8.5,2.53,3.12,1.51),dict(edges=[(.10,1.58),(1.72,3.40),(3.54,None)])),
      'lf10':((7.5,2.15,3.02,1.51),dict(edges=[(.10,1.00),(1.14,2.72),(2.86,None)],box=2.2,hoses=False)),
      'tlf':((8.0,2.35,2.98),dict(edges=[(.10,1.35),(4.55,None)],label=('4000 LITER',2.95,2.10,1.9),ladders=1,monitor=True,mast=False)),
      'rw':((8.2,2.45,3.15),dict(edges=[(.10,1.50),(1.64,2.94),(3.08,4.62),(4.76,None)],ladders=1,hoses=False,box=3.4)),
      'gw':((7.4,2.20,3.10),dict(edges=[(.10,1.15),(4.10,None)],label=('ATEMSCHUTZ',2.62,2.20,2.2),ladders=0,hoses=False,box=0,mast=False)),
      'gwl':((8.8,2.55,3.35),dict(edges=[],label=('LOGISTIK',3.40,2.35,2.6),ladders=0,hoses=False,box=0,mast=False))}
if __name__=='__main__':
    for n in sys.argv[2:] or JOBS: size,look=JOBS[n]; layout(*size); truck(n,sys.argv[1],**look)
