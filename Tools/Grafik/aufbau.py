"""Löschfahrzeuge und Gerätewagen im Stil eines echten HLF 20 (nach Fotos): kurzes Fahrerhaus, weiße Stoßstange und
Kotflügel, Mannschaftsraum im Aufbau mit schwarzem Glasband, Ortsbild auf den Rollläden. Selbst gebaut, ohne
Herstellerzeichen; Wappen und Ortsbild sind erfunden. Aufruf: python aufbau.py <Ausgabe> [hlf20|lf10|tlf|rw|gw|gwl]"""
import os,sys; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from lkw import *
from koffer import *
W=2.5; H=W/2; ARCH=.64; FLARE=.19; SLATS=False; TRIM=('Weiss','Weiss','Visier')    # Stoßfänger, Kotflügel, Sonnenblende

def layout(length,rear,roof=3.14,crew_length=0,top=2.98,sill=1.80):
    """Maße des nächsten Fahrzeugs: Länge, hinterer Überhang, Dachhöhe des Aufbaus, Länge des Mannschaftsraums, Höhe des
    Fahrerhauses, Unterkante der Frontscheibe. Der gelbe Streifen läuft in dieser Höhe um das ganze Fahrzeug."""
    global L,F,R,AX,RX,CAB,CREW,ROOF,TOP,SILL,STRIPE
    L,ROOF,TOP,SILL=length,roof,top,sill; F=L/2; R=-F+.10; AX=F-1.55; RX=-F+rear; CAB=F-1.81; CREW=(F-1.835,F-1.835-crew_length); STRIPE=(sill-.21,sill-.01)

class ShortCab(Cab):
    """Hohes, kantiges Fahrerhaus: steile Front, enge Ecken, flaches Dach. Der Teil über der Scheibenkante folgt der Dachhöhe."""
    def __init__(s):
        u=TOP-SILL; up=lambda *k:[SILL+u*q for q in k]
        super().__init__(F,H-.02,CAB,TOP); s.sill,s.head=SILL,SILL+.77*u
        s.F=Curve([.40,.95,1.30]+up(0,.35,.77,.86,.93,.975,1),[F-.02,F-.01,F]+[F-d for d in(.03,.10,.23,.30,.41,.55,.72)])
        s.H=Curve([.40,1.2]+up(0,.35,.77,.88,.95,.985,1),[H-.03]+[H-d for d in(.015,.02,.045,.09,.13,.20,.29,.40)])
        s.R=Curve([.40,1.2]+up(0,.77,1),[.17,.19,.21,.23,.30])

class Screen:
    """Koordinaten der Frontscheibe: Sie wird nach oben im gleichen Maß schmaler wie die Kabine."""
    def __init__(s,cab): s.cab=cab
    def pt(s,g): return lambda p,z,o=0:s.cab.front(p*s.cab.H(z)/s.cab.H(SILL),z,o)

def on_front(M,C,m,rows,n=20,close=True):
    """Fläche auf der Front aus Zeilen (Höhe, halbe Breite, Abstand). Mit Rand bis auf das Blech."""
    if close: rows=[(rows[0][0],rows[0][1],-.01)]+list(rows)+[(rows[-1][0],rows[-1][1],-.01)]
    u=np.linspace(-1,1,n); v=[tuple(C.front(q*w,z,o)) for z,w,o in rows for q in u]; f=[(i*n+j,(i+1)*n+j,(i+1)*n+j+1,i*n+j+1) for i in range(len(rows)-1) for j in range(n-1)]
    if close:
        for e in(0,n-1):    # seitlicher Rand
            k=len(v); v+=[tuple(C.front(u[e]*w,z,-.02)) for z,w,_ in rows]; f+=[(i*n+e,k+i,k+i+1,(i+1)*n+e) for i in range(len(rows)-1)]
    o=M.raw(v,f,m)
    if close: M._bev(o.data,0)
    return o

def slats(M,C,f0,top):
    """Front eines schweren Fahrgestells: rotes Blech bis unter die Scheibe, darin breite rote Lamellen mit Chromkante über dunklen Schlitzen."""
    low=1.02; M.text('FEUERWEHR',f0(0,top-.085,.010),.105,'Weiss','+y',.86)
    for x in(-1,1): Shape(C,0,*sorted((x*.62,x*.86)),top-.125,top-.055,.02,8).patch(M,'Schwarz',.008,3)
    n=4; step=(top-.19-low)/n; half=lambda z:.80-.10*(top-z)
    on_front(M,C,'Schwarz',[(z,half(z)+.02,.008) for z in np.linspace(top-.17,low-.01,8)])
    for i in range(n):
        a=top-.19-i*step; b=a-step*.60; on_front(M,C,'Lack',[(z,half(z),.016+.040*np.sin(k*np.pi*.5)) for k,z in zip(np.linspace(0,1,5),np.linspace(a,b,5))]); on_front(M,C,'Chrom',[(b+.012,half(b)-.01,.060),(b-.004,half(b)-.01,.060)],close=False)

def front(M,C):
    f0=lambda x,z,o=0:tuple(C.front(x,z,o)); top,mid,low=SILL-.055,SILL-.36,.985
    if SLATS: slats(M,C,f0,top)
    else:
        # Weißes Schriftfeld, darunter die dunkle Maske. Beide laufen nach unten zu, daneben bleiben die roten Wangen.
        on_front(M,C,'Weiss',[(z,np.interp(z,(mid,top),(.945,.99)),.008) for z in np.linspace(top,mid+.012,4)]); M.text('FEUERWEHR',f0(.0,(top+mid)/2+.01,.016),.200,'Schwarz','+y',1.62)
        def half(z): d=max(0,low+.10-z); return np.interp(z,(low,mid),(.865,.94))-(.10-np.sqrt(max(0,.01-d*d)) if d>0 else 0)*1.2
        on_front(M,C,'Schwarz',[(z,half(z),.012) for z in np.linspace(mid,low,9)])
        # Drei kräftige Lamellen, jede unten vorgezogen, mit feinen Rillen
        n=3; step=(mid-low-.055)/n
        for i in range(n):
            a=mid-.012-i*step; b=a-step+.020; g=np.linspace(a,b,7); on_front(M,C,'Dunkelgrau',[(z,half(z)-.030,.018+.050*k**.8+(.004 if q%2 else 0)) for q,(k,z) in enumerate(zip(np.linspace(0,1,7),g))])
            on_front(M,C,'Schwarz',[(b+.012,half(b)-.036,.073),(b+.004,half(b)-.036,.073)],close=False)
        e=C.front(0,mid-.10,.070); M.lathe(tuple(e),'y',[(.105,-.03),(.105,.004),(.090,.010),(.090,.002),(.0005,.002)],'Chrom',28); M.lathe(tuple(e),'y',[(.088,.003),(.0005,.004)],'Schwarz',24)
        M.raw([(e[0]+a,e[1]+.007,e[2]+b) for a,b in((0,.070),(.028,.022),(.044,-.020),(.028,-.055),(0,-.068),(-.028,-.055),(-.044,-.020),(-.018,.010))],[tuple(range(8))],'Chrom')    # erfundenes Zeichen: Flamme
    # Wischer
    for x in(-.78,-.02):
        M.tube(C.front(x,SILL+.02,.035),C.front(x+.46,SILL+.17,.022),.012,'Schwarz',5); M.tube(C.front(x+.08,SILL+.085,.014),C.front(x+.84,SILL+.235,.014),.011,'Schwarz',5); q=C.front(x,SILL+.02,.02); M.lathe(tuple(q),'y',[(.032,0),(.032,.03),(.0005,.035)],'Schwarz',8)
    # Sonnenblende: dunkles Schild über die ganze Breite, um die Ecken gezogen
    xs=np.linspace(-1.09,1.09,25); v=[]; u=TOP-SILL
    for x in xs:
        d=.20*(1-.35*(abs(x)/1.09)**6); x*=C.H(C.head)/C.H(SILL); a=C.front(x,C.head-.005*u,.004)+(0,d*.86,-.035); b=C.front(x,C.head+.10*u,.004)+(0,d*.62,0); c=C.front(x*.97,TOP-.045*u,.008); v+=[a,b,c,C.front(x*.97,TOP-.045*u,-.01),b-(0,.025,.008),a-(0,.016,-.006)]
    m=len(xs); o=M.raw(v,[(6*i+j,6*i+(j+1)%6,6*i+6+(j+1)%6,6*i+6+j) for i in range(m-1) for j in range(6)]+[tuple(range(6)),tuple(range(6*m-6,6*m))],TRIM[2]); M._bev(o.data,0)
    # Stoßfänger: hoch, weiß, um die Ecken gezogen; dahinter hängt der Einstieg
    back=F-.29; r=.22; ext=.12; y=F+ext
    def corner(x,z,o=0): hh,ff=H+.012,F+ext; return ff-(r-np.sqrt(max(r*r-np.clip(abs(x)-(hh-r),0,r*.995)**2,0)))+o
    def band(z0,z1,o,m,cut=.03,taper=0):
        V=[]
        for z,e in((z0,-cut-taper),(z0+cut,-taper),((z0+z1)/2,0),(z1-cut,0),(z1,-cut)):
            hh,ff=H+.012+o+e,F+ext+o+e; q=[(hh,back)]+[(hh-r+r*np.cos(k),ff-r+r*np.sin(k)) for k in np.linspace(0,np.pi/2,24)]; V+=[(x,yy,z) for x,yy in q]+[(-x,yy,z) for x,yy in q[::-1]]
        n=len(V)//5; b=M.raw(V,[tuple(range(n)),tuple(range(4*n,5*n))]+[(i*n+j,i*n+(j+1)%n,i*n+n+(j+1)%n,i*n+n+j) for i in range(4) for j in range(n)],m); M._bev(b.data,0); return b
    B=band(.415,.985,0,TRIM[0],taper=.02); band(.37,.46,-.10,'Schwarz')
    # Mittlere Mulde mit Kennzeichen, Hupen und Suchscheinwerfer
    M.o.remove(B); cut=M.prism([(y+.1,.80),(y-.10,.80),(y-.10,.47),(y+.1,.47)],-.56,.56,'Schwarz',.03); M.o.remove(cut); boolean(B,cut,'DIFFERENCE'); M.o.append(B)
    M.box((0,y-.10,.635),(1.16,.02,.36),'Schwarz')
    for z in(.50,.535,.57): M.box((0,y-.085,z),(1.10,.012,.012),'Dunkelgrau')
    M.box((0,y-.012,.73),(.56,.016,.125),'Schwarz',.004); M.box((0,y-.002,.73),(.52,.006,.105),'Weiss'); M.box((-.238,y+.0015,.73),(.045,.002,.10),'Plakette'); M.text('FC  112',(.02,y+.0025,.73),.070,'Schwarz','+y',.36)
    for x in(-.40,.30,.42): M.lathe((x,y-.09,.565),'y',[(.050,0),(.054,.05),(.054,.075),(.044,.080)],'Chrom',18); M.lathe((x,y-.09,.565),'y',[(.044,.072),(.0005,.080)],'Scheinwerfer',18)
    M.tube((-.14,y-.10,.40),(-.14,y+.02,.35),.016,'Dunkelgrau',8); M.tube((.14,y-.10,.40),(.14,y+.02,.35),.016,'Dunkelgrau',8); M.tube((-.145,y+.02,.35),(.145,y+.02,.35),.016,'Dunkelgrau',8)
    for s in(-1,1):
        # Breiter Klarglasscheinwerfer, innen schräg, außen um die Ecke hochgezogen
        def lamp(x0,x1,lo,hi,o,m,n=22):
            xs=np.linspace(x0,x1,n); v=[(s*x,corner(x,z,o),z) for x in xs for z in(lo(x),hi(x))]; M.raw(v,[(2*i,2*i+1,2*i+3,2*i+2) if s>0 else (2*i,2*i+2,2*i+3,2*i+1) for i in range(n-1)],m)
        x0,x1=.655,H-.015; slope=lambda x:(x-x0)/(x1-x0); round_=lambda x,e:.05*(max(0,1-(x-x0-e)/.06)**2+max(0,1-(x1-e-x)/.05)**2)
        lo=lambda e:lambda x:.665+e+round_(x,e)+.012*slope(x); hi=lambda e:lambda x:.885-e-round_(x,e)*.6+.045*slope(x)
        lamp(x0,x1,lo(0),hi(0),.008,'Schwarz',40); lamp(x0+.014,x1-.012,lo(.014),hi(.014),.014,'Alu',40)
        for x,rr in((.80,.070),(.99,.064)):
            yy=corner(x,.76); M.lathe((s*x,yy,.765),'y',[(rr+.014,.010),(rr+.014,.020),(rr,.023)],'Dunkelgrau',22); M.lathe((s*x,yy,.765),'y',[(rr,.020),(rr*.5,.027),(.0005,.029)],'Scheinwerfer',22)
        lamp(x0+.05,1.05,lambda x:.853+.030*slope(x),lambda x:.868+.032*slope(x),.020,'Scheinwerfer',14); lamp(1.135,x1-.03,lambda x:.71,lambda x:.90,.020,'Blinker',12)
        q=np.linspace(.86,1.06,8); M.raw([(s*x,corner(x,z,.004),z) for x in q for z in(.505,.575)],[(2*i,2*i+1,2*i+3,2*i+2) if s>0 else (2*i,2*i+2,2*i+3,2*i+1) for i in range(7)],'Schwarz')
        # Schweller und offener Einstieg mit zwei Gitterstufen
        a1=AX+ARCH+FLARE-.03; M.box((s*(H-.10),(back+a1)/2,.915),(.22,back-a1+.02,.14),TRIM[1],.01)
        for z,x in((.80,.0),(.365,-.01)):
            M.box((s*(H-.14+x),(back+a1)/2,z),(.27,back-a1-.02,.035),'Riffel',.006)
            for k in range(6): M.box((s*(H-.14+x),a1+.045+k*(back-a1-.09)/5,z+.020),(.25,.010,.010),'Alu')
        for yy in(a1+.02,back-.02):
            for xx in(H-.045,H-.25): M.box((s*xx,yy,.58),(.028,.018,.43),'Alu',.004)
        M.box((s*(H-.32),(back+a1)/2,.66),(.03,back-a1,.56),'Schwarz')
        # Breiter weißer Kotflügel
        t=np.linspace(.27,np.pi-.42,24); v=[]
        for k in t:
            for rr,xx in((ARCH-.012,H-.16),(ARCH-.012,H+.020),(ARCH+.02,H+.034),(ARCH+FLARE-.02,H+.018),(ARCH+FLARE,H-.05)): v.append((s*xx,AX+rr*np.cos(k),WR+rr*np.sin(k)))
        n=len(t); o=M.raw(v,[(5*i+j,5*i+(j+1)%5,5*i+5+(j+1)%5,5*i+5+j) for i in range(n-1) for j in range(5)]+[tuple(range(5)),tuple(range(5*n-5,5*n))],TRIM[1]); M._bev(o.data,0)
        well(M,AX,ARCH-.015,H); k=1.95; rr=ARCH+.10; M.lathe((s*(H+.024),AX+rr*np.cos(k),WR+rr*np.sin(k)),'x',[(.030,0),(.026,s*.018),(.0005,s*.022)],'Blinker',14)
        M.box((s*(H-.22),AX-ARCH-.04,.56),(.40,.02,.40),'Gummi')
        # Spiegel: hohes Gehäuse an einem Arm über der Tür, darunter der Weitwinkelspiegel
        mx=H+.17; my=F-.24; zt=C.head-.02
        for d in(0,.10): M.tube(C.side(s,F-.50,zt-d,-.02),(s*(mx-.03),my,zt-d),.017,'Schwarz',7)
        h=min(.50,.62*u-.18); zc=zt-.02-h/2; M.box((s*mx,my,zc),(.235,.13,h),'Schwarz',.045,seg=3); M.box((s*mx,my-.066,zc),(.190,.006,h-.08),'Spiegel'); zc-=h/2+.115; M.box((s*mx,my,zc),(.235,.13,.20),'Schwarz',.045,seg=3); M.box((s*mx,my-.066,zc),(.190,.006,.14),'Spiegel')
        M.box((s*.30,F-.50,TOP+.035),(.07,.10,.07),'Schwarz',.02,seg=2); M.lathe((s*.30,F-.45,TOP+.075),'y',[(.045,-.06),(.050,.0),(.042,.01)],'Chrom',14)    # Dachhörner
        # Blaulicht an der Dachkante auf einem flachen Halter, mit Schutzbügel
        x,yy,z=beacon_place(s); M.box((x,yy,z-.045),(.40,.34,.05),'Schwarz',.015,seg=2); M.lathe((x,yy,z-.02),'z',[(.115,0),(.125,.01),(.125,.035),(.105,.04)],'Schwarz',24)
        for a in(-.15,.15):
            pts=[(x-.15,yy+a,z-.02),(x-.15,yy+a,z+.20),(x-.11,yy+a,z+.25),(x+.11,yy+a,z+.25),(x+.15,yy+a,z+.20),(x+.15,yy+a,z-.02)]
            for p,q in zip(pts[:-1],pts[1:]): M.tube(p,q,.007,'Schwarz',5)
        for p in((-.11,.25),(.11,.25)): M.tube((x+p[0],yy-.15,z+p[1]),(x+p[0],yy+.15,z+p[1]),.007,'Schwarz',5)
    M.tube((-1.12,F+.05,.98),(-1.15,F+.09,1.62),.007,'Schwarz',5)    # Peilstab

def beacon_place(s): return s*.87,F-.66,TOP+.025

def striped(Q,C,s,a,b,lo=None):
    """Gelber Streifen mit blauer Linie auf der Kabinenseite. lo: Unterkante der Tür, damit er sie nicht verlässt."""
    if SLATS: return
    lz=(lambda y:max(lo(y)+.02,STRIPE[0])) if lo else STRIPE[0]
    Shape(C,s,a,b,lz,(lambda y:max(lo(y)+.03,STRIPE[1])) if lo else STRIPE[1],.002,14).patch(Q,'Leuchtgelb',.0035,3); Shape(C,s,a,b,STRIPE[1]+.004,STRIPE[1]+.034,.002,14).patch(Q,'Plakette',.0035,2)

def cab(M):
    """Fahrerhaus mit ausgeschnittenen Türen, Scheiben und Inneneinrichtung."""
    C=ShortCab(); u=TOP-SILL; zs=sorted(set(np.round([.93,1.0,1.1,1.25,1.4,1.5,1.6]+[SILL+u*k for k in(0,.12,.25,.35,.48,.62,.70,.77,.80,.83,.86,.89,.92,.94,.96,.975,.988,1)],3))); roof_in=TOP-.08
    S=C.solid(M,zs,'Lack'); K=C.solid(M,[1.0]+[z for z in zs if 1.05<z<roof_in-.015]+[roof_in],'Innen',T); M.o.remove(S); M.o.remove(K); boolean(S,K,'DIFFERENCE')
    t=np.linspace(0,2*np.pi,48,endpoint=False)
    for s in(-1,1): c=M.prism([(AX+ARCH*np.cos(k),WR+ARCH*np.sin(k)) for k in t],s*(H-.62),s*(H+.2),'Schwarz'); M.o.remove(c); boolean(S,c,'DIFFERENCE')
    ws=Shape(Screen(C),0,-H+.13,H-.13,C.sill+.01,C.head,.06,30); boolean(S,ws.cutter(M,.12,-.35),'DIFFERENCE'); ws.patch(M,'Scheibe',-.010); ws.ring(M,.052,'Schwarz',.005)
    for s in(-1,1): e=sorted((s*(H-.134),s*(H-.066))); Shape(Screen(C),0,*e,C.sill+.05,C.head-.02,.001,6).patch(M,'Schwarz',.006,14)    # dunkle Säulen neben der Scheibe
    p1=F-.43; p0=CAB+.13; leaves=[]
    for s in(-1,1):
        lo=lambda y:arch_z(y,AX,ARCH+FLARE+.02,.995); D=Shape(C,s,p0,p1,lo,C.head+.10*u,.06,18); leaf=copy(S); boolean(leaf,D.grow(-.007).cutter(M,.10,-.12),'INTERSECT'); boolean(S,D.cutter(M,.10,-.12),'DIFFERENCE')
        # Großes Fenster, die Unterkante fällt nach vorn ab, vorn folgt es der steilen Säule
        a,b=p0+.09,p1-.09; G=Shape(C,s,a,b,lambda y:SILL+.02+.17*u*(b-y)/(b-a),lambda y:min(C.head+.02*u,SILL+.50*u+(b-y)*4.5),.06,24)
        boolean(leaf,G.cutter(M,.10,-.2),'DIFFERENCE'); Q=M if s<0 else Mesh('TuerVorn'); Q.o.append(leaf); G.patch(Q,'Scheibe',-.010); G.ring(Q,.024,'Schwarz',.004); A=C.side(s,b-.26,SILL+.06,-.004); B=C.side(s,b-.26,SILL+.50*u+.9,-.004); B[2]=C.head; B[0]=C.side(s,b-.26,C.head,-.004)[0]; Q.tube(A,B,.009,'Schwarz',5)
        zh=(STRIPE[0]+STRIPE[1])/2; q=C.side(s,p0+.15,zh); Q.box((q[0]+s*.004,p0+.15,zh),(.014,.21,.09),'Schwarz',.004); Q.box((q[0]+s*.024,p0+.15,zh+.015),(.030,.175,.034),'Schwarz',.010,seg=2)
        Q.box((s*(H-.11),(p0+p1)/2,SILL-.30),(.05,(p1-p0)*.8,.30),'Innen',.02); Q.box((s*(H-.15),(p0+p1)/2,SILL-.14),(.06,.45,.05),'Schwarz',.01)
        striped(Q,C,s,p0+.012,p1-.012,lo)
        # Sicken unter dem Streifen und Reflexband an der Unterkante vor dem Rad
        for z in(STRIPE[0]-.10,STRIPE[0]-.27):
            yy=[y for y in np.linspace(p0+.03,p1-.02,30) if lo(y)<z-.04]
            if len(yy)>2: Shape(C,s,yy[0],yy[-1],z-.006,z+.006,.002,12).patch(Q,'Fuge',.0025,2)
        yy=AX+ARCH+FLARE+.06
        if p1-.012-yy>.05: Shape(C,s,yy,p1-.012,1.005,1.045,.002,6).patch(Q,'Leuchtgelb',.0035,2)
        # Erfundenes Wappen: Schild mit Flamme
        x=float(C.side(s,p0+.55,zh,.008)[0]); y0=p0+.62; sh=[(-.085,.10),(.085,.10),(.085,-.02),(.05,-.09),(0,-.125),(-.05,-.09),(-.085,-.02)]
        def flat(P,m,o,k=1): Q.raw([(x+s*o,y0+a*k,zh+.01+b*k) for a,b in P],[tuple(range(len(P)))[::-1 if s>0 else 1]],m)
        flat(sh,'Weiss',.0,1.05); flat(sh,'Lack',.002,.90); flat([(0,.075),(.030,.025),(.045,-.02),(.028,-.065),(0,-.08),(-.028,-.065),(-.045,-.02),(-.018,.01)],'Gelb',.004)
        if s>0: Q.hinge=(H-.03,p1-.02,0); leaves.append(Q)
        striped(M,C,s,CAB+.005,p0-.012)
        A,B=C.side(s,p0-.06,SILL+.05,.04),C.side(s,p0-.06,C.head-.10,.04); M.tube(A,B,.014,'Schwarz',7)
        for z in(SILL+.07,C.head-.12): M.tube(C.side(s,p0-.06,z,-.01),C.side(s,p0-.06,z,.04),.011,'Schwarz',5)
    M.o.append(S)
    M.box((0,F-.46,SILL-.15),(W-.36,.40,.26),'Schwarz',.05,seg=2); M.box((0,(F+CAB)/2-.1,1.03),(W-.2,F-CAB-.3,.05),'Schwarz'); wc=np.array((-.60,F-.76,SILL+.04)); t=np.linspace(0,2*np.pi,17)
    ring=[wc+(.21*np.cos(k),.10*np.sin(k),.18*np.sin(k)) for k in t]
    for p,q in zip(ring[:-1],ring[1:]): M.tube(p,q,.015,'Schwarz',5)
    M.tube(wc+(0,.12,-.18),wc,.03,'Schwarz',6)
    for x in(-.60,.60): seat(M,x,F-1.26,SILL-.42)
    return C,leaves

def crew(M):
    """Mannschaftsraum in Höhe des Fahrerhauses: schwarzes Glasband bis unter das Dach, darunter weißer Holm, Trittstufe und Kasten."""
    a,b=CREW; z0,z1=1.38,TOP-.10; S=M.prism([(a,TOP),(b,TOP),(b,.52),(a,.52)],-H,H,'Lack',.035,3); K=M.box((0,(a+b)/2,(1.24+TOP-.09)/2),(W-.12,a-b-.10,TOP-.09-1.24),'Innen'); M.o.remove(S); M.o.remove(K); boolean(S,K,'DIFFERENCE')
    t=np.linspace(0,2*np.pi,48,endpoint=False); d1=a-.42; d0=d1-.93; r1=AX-ARCH-FLARE-.05; leaves=[]
    for s in(-1,1):
        cut=M.box((s*H,(d0+d1)/2,(z0+z1)/2),(.34,d1-d0,z1-z0),'Schwarz',.0); rec=M.box((s*H,(b+.10+r1)/2,1.13),(.50,r1-b-.10,.20),'Schwarz'); arch=M.prism([(AX+ARCH*np.cos(k),WR+ARCH*np.sin(k)) for k in t],s*(H-.62),s*(H+.2),'Schwarz')
        for q in(cut,rec,arch): M.o.remove(q); boolean(S,q,'DIFFERENCE')
        e=s*(H+.004); fc='+x' if s>0 else '-x'
        def pane(Q,y0,y1,za,zb,m,o=.0,t=.010): Q.box((e+s*o,(y0+y1)/2,(za+zb)/2),(t,y1-y0,zb-za),m,.002)
        def stripe(Q,y0,y1): pane(Q,y0,y1,*STRIPE,'Leuchtgelb',.003); pane(Q,y0,y1,STRIPE[1]+.004,STRIPE[1]+.034,'Plakette',.003)
        for y0,y1 in((d1+.006,a-.02),(b+.02,d0-.006)): pane(M,y0,y1,z0,z1,'Glas'); stripe(M,y0,y1)
        Q=M if s<0 else Mesh('TuerHinten'); wy,wz=(d0+.09,d1-.09),(STRIPE[1]+.12,z1-.10)
        leaf=Q.box((s*(H-.021),(d0+d1)/2,(z0+z1)/2),(.06,d1-d0-.012,z1-z0-.0),'Glas',.0); Q.o.remove(leaf); w=Q.box((s*H,sum(wy)/2,sum(wz)/2),(.3,wy[1]-wy[0],wz[1]-wz[0]),'Schwarz',.05,seg=3); Q.o.remove(w); boolean(leaf,w,'DIFFERENCE'); Q.o.append(leaf)
        Q.box((s*(H+.001),sum(wy)/2,sum(wz)/2),(.012,wy[1]-wy[0]+.02,wz[1]-wz[0]+.02),'Glas'); stripe(Q,d0+.006,d1-.006)
        Q.box((s*(H+.012),d0+.17,STRIPE[0]-.09),(.02,.20,.085),'Schwarz',.006); Q.box((s*(H+.034),d0+.17,STRIPE[0]-.08),(.03,.17,.034),'Dunkelgrau',.010,seg=2); Q.box((s*(H-.085),(d0+d1)/2,STRIPE[0]-.02),(.05,.72,.36),'Innen',.02)
        Q.text('FEUERWEHR',(e+s*.0095,(d0+d1)/2,sum(STRIPE)/2),.105,'Plakette',fc,.80)
        if s>0: Q.hinge=(H-.03,d1-.02,0); leaves.append(Q)
        # Weißer Holm läuft aus dem Kotflügel nach hinten, darunter Trittstufe und Gerätekasten
        M.box((s*(H+.004),(b+.02+AX-.30)/2,1.31),(.030,AX-.30-b-.02,.125),'Weiss',.008)
        M.box((s*(H-.13),(b+.10+r1)/2,1.045),(.28,r1-b-.12,.035),'Riffel',.006); M.box((s*(H+.012),(b+.10+r1)/2,1.045),(.012,r1-b-.12,.032),'Leuchtgelb')
        for y0,y1,za,zb in((b+.10,r1,.985,.994),(b+.10,b+.109,.54,.99),(r1-.009,r1,.54,.99)): pane(M,y0,y1,za,zb,'Fuge',-.002)
        pane(M,b+.03,r1,.535,.580,'Leuchtgelb',-.001); M.box((s*(H+.010),(b+r1)/2+.05,.80),(.02,.16,.05),'Schwarz',.008)
        M.tube((s*(H+.045),d0-.05,STRIPE[1]+.12),(s*(H+.045),d0-.05,z1-.20),.014,'Schwarz',7)
        for z in(STRIPE[1]+.14,z1-.22): M.tube((s*(H-.01),d0-.05,z),(s*(H+.045),d0-.05,z),.011,'Schwarz',5)
        M.box((s*(H+.002),(a+b)/2,TOP-.050),(.006,a-b-.02,.040),'Leuchtgelb')
    M.o.append(S); M.box((0,(a+b)/2,1.25),(W-.2,a-b-.12,.04),'Riffel')
    for x in(-.78,-.26,.26,.78): seat(M,x,b+.42,1.40); M.lathe((x,b+.16,1.72),'z',[(.0005,0),(.075,.03),(.08,.45),(.04,.52),(.0005,.53)],'Leuchtgelb',12)
    return leaves

def skyline(M,s,x,parts,shift=0,height=1,stripe=None):
    """Erfundenes Ortsbild über den Rollläden: Hügel, Dächer und ein Kirchturm, als Fläche unter einer blauen Linie."""
    P=[(.70,1.36),(.35,1.38),(.10,1.46),(-.18,1.43),(-.45,1.55),(-.60,1.50),(-.80,1.50),(-.80,1.66),(-.95,1.78),(-1.10,1.66),(-1.10,1.52),(-1.32,1.52),(-1.32,1.74),(-1.40,1.86),(-1.47,2.32),(-1.54,1.86),(-1.62,1.74),(-1.62,1.50),(-1.85,1.50),(-2.02,1.64),(-2.19,1.50),(-2.50,1.46),(-2.85,1.56),(-3.25,1.42),(-4.02,1.38)]
    ys,zs=np.array(P)[::-1].T; ys=ys+shift; lo,hi=stripe or STRIPE; zs=hi+(zs-1.36)*height; top=lambda y:np.interp(y,ys,zs)
    for a,b in parts:
        k=np.unique(np.r_[b,ys[(ys>b)&(ys<a)],a]); n=len(k); q=lambda v,f,m:M.raw(v,[t if s>0 else t[::-1] for t in f],m); f=[(2*i,2*i+2,2*i+3,2*i+1) for i in range(n-1)]
        q([p for y in k for p in((x,y,lo),(x,y,top(y)))],f,'Leuchtgelb'); q([p for y in k for p in((x+s*.002,y,top(y)-.018),(x+s*.002,y,top(y)+.018))],f,'Plakette')

def body(M,edges,label=None):
    """Geräteaufbau. edges: Rollläden je Seite als Abstände vom vorderen Rand, None bis zum Heck; dazwischen glatte Wand."""
    ya=CREW[1]-.02; z1=ROOF-.29; parts=[(ya-a,ya-b if b else R+.13) for a,b in edges]; low=[.93 if b>RX+.62 else 1.08 if a<RX-.62 else 1.28 for a,b in parts]; hw=H-.36; art=.5 if label else 1    # unter einer Aufschrift bleibt das Ortsbild flach
    N=[((s*H,(a+b)/2,(zl+z1)/2),(.12,a-b,z1-zl)) for (a,b),zl in zip(parts,low) for s in(-1,1)]+[((0,R,(1+z1)/2),(2*hw,.12,z1-1))]; shell(M,W,ya,R,ROOF,RX,.6,N,arch=.655)
    ends=[ya-.02]+[y for p in parts for y in p]+[R+.05]; walls=[(a-(.0 if i==0 else .032),b+(.0 if i==len(parts) else .032)) for i,(a,b) in enumerate(zip(ends[::2],ends[1::2]))]
    for s in(-1,1):
        e=s*(H+.004); fc='+x' if s>0 else '-x'
        for (a,b),zl in zip(parts,low):
            shutter(M,s,W,a-.004,b+.004,zl,z1)
            for y in(a+.010,b-.010): M.box((e,y,(zl+z1)/2),(.012,.020,z1-zl+.04),'Dunkelgrau',.003)
            for z in(zl-.010,z1+.010): M.box((e,(a+b)/2,z),(.012,a-b+.04,.020),'Dunkelgrau',.003)
        look=(RX+1.72,art); skyline(M,s,s*(H-.05+.0095),[(a-.036,b+.036) for a,b in parts],*look)
        if parts: M.text('112',(s*(H-.05+.0115),(parts[-1][0]+parts[-1][1])/2,z1-.42),.26,'Plakette',fc,.52)
        if SLATS:    # Koffer mit gelbem Rahmen um jedes Feld
            q=ya-1.05
            for a,b in((ya-.04,q+.03),(q-.03,R+.04)):
                for y in(a-.03,b+.03): M.box((s*(H+.003),y,(ROOF+.62)/2),(.008,.055,ROOF-.72),'Gelb')
                for z in(ROOF-.115,.735 if a>RX+.9 and b>RX+.9 else 1.33): M.box((s*(H+.0045),(a+b)/2,z),(.008,a-b,.055),'Gelb')
            M.box((s*(H+.012),q-.26,1.55),(.03,.03,.62),'Alu',.008)
        else: skyline(M,s,e+s*.004,[(a+.0,b-.0) for a,b in walls],*look)
        # Weiße Verkleidung um das Hinterrad
        y0,y1,zt=RX-.80,RX+.80,1.255 if any(a>RX>b for a,b in parts) else 1.24; t=np.linspace(np.arcsin(.10/.665),np.pi-np.arcsin(.10/.665),24)
        M.prism([(y1,.60),(y1,zt),(y0,zt),(y0,.60)]+[(RX-.665*np.cos(k),WR+.665*np.sin(k)) for k in t],s*(H-.002),s*(H+.008),TRIM[1])
        if label: M.text(label[0],(e,ya-label[1],label[2]),label[3]*.15,'Weiss',fc,label[3])
        # Konturlinien oben und unten, Umfeldbeleuchtung, Seitenmarkierung
        for y0,y1,z,h in() if SLATS else ((ya-.03,R+.03,ROOF-.13,.045),(RX-.81,R+.05,.63,.045),(ya-.05,RX+.81,.555,.045)): M.box((s*(H+.002),(y0+y1)/2,z),(.006,y0-y1,h),'Leuchtgelb')
        if CREW[0]-CREW[1]<.1 and not label: M.text('FEUERWEHR',(e+s*.006,ya-.95,sum(STRIPE)/2),.105,'Plakette',fc,.80)
        for y in np.linspace(ya-.4,R+.45,4): M.box((s*(H+.012),y,ROOF-.045),(.035,.36,.045),'Scheinwerfer',.008)
        for y in(ya-.35,RX+1.15,RX-1.1,R+.25): M.box((s*(H+.006),y,.545),(.014,.12,.040),'Blinker',.004)
        well(M,RX,.650,H); M.box((s*(H-.02),(ya+R)/2,ROOF+.035),(.05,ya-R-.10,.07),'Alu',.012)
        for y in np.linspace(ya-.3,R+.2,7): M.tube((s*(H-.05),y,ROOF+.05),(s*(H-.05),y,ROOF+.17),.013,'Alu',6)
        M.tube((s*(H-.05),ya-.3,ROOF+.17),(s*(H-.05),R+.2,ROOF+.17),.018,'Alu',7)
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
    y0=CREW[1]; z=ROOF; M.box((0,RX,1.09),(W-.3,.70,.10),'Unterboden')    # verdeckt die Lücke zwischen den Radkästen
    treads(M,-H+.09,H-.09,R+.06,y0-.06,z+.006); end=y0-.62
    if ladders>0: roof_ladder(M,.80,R+.15,end,z+.14)
    if ladders>1: roof_ladder(M,.36,R+.35,end-.6,z+.14,.40)
    if box:
        c=(R+.55+end-.35)/2; M.box((-.72,c,z+.19),(.62,box,.32),'Alu',.02,seg=2); M.box((-.72,c,z+.355),(.64,box+.02,.02),'Riffel',.004)
        for k in(-.32,0,.32): M.box((-.40,c+k*box,z+.27),(.02,.10,.06),'Schwarz')
    for k in(0,1) if hoses else (): M.tube((-.12+k*.14,R+.4,z+.08),(-.12+k*.14,R+2.0,z+.08),.058,'Schwarz',12); M.lathe((-.12+k*.14,R+2.0,z+.08),'y',[(.07,0),(.07,.09),(.05,.09)],'Alu',12)
    if monitor:    # Werfer auf dem Dach
        y=end-1.0; M.box((-.10,y,z+.08),(.50,.50,.14),'Stahl',.02); M.lathe((-.10,y,z+.14),'z',[(.10,0),(.10,.12),(.06,.14),(.06,.32),(.0005,.33)],'Lack',14); M.tube((-.10,y-.14,z+.42),(-.10,y+.50,z+.52),.048,'Lack',12); M.lathe((-.10,y+.50,z+.52),'y',[(.048,0),(.075,.14),(.062,.18),(.0005,.14)],'Schwarz',14)
    if mast:    # eingeklappter Lichtmast
        y=y0-.22; M.box((-.30,y,z+.07),(1.25,.18,.10),'Dunkelgrau',.02); M.tube((-.80,y,z+.12),(-.80,y,z+.26),.035,'Alu',8)
        for k in range(4): M.box((-.76+k*.28,y,z+.22),(.24,.14,.17),'Dunkelgrau',.015); M.box((-.76+k*.28,y+.074,z+.22),(.21,.008,.14),'Scheinwerfer')
    # Klimagerät auf dem Fahrerhaus, Antennen auf dem Aufbau
    M.box((.0,CAB+.42,TOP+.055),(1.15,.78,.13),'Weiss',.05,seg=3); M.box((.0,CAB+.42,TOP+.123),(.80,.46,.012),'Dunkelgrau',.004); y=y0-.42
    for x in(-.95,-.62): M.tube((x,y,z),(x,y-.05,z+.62),.006,'Schwarz',5); M.lathe((x,y,z),'z',[(.03,0),(.02,.05),(.0005,.05)],'Schwarz',8)

def beacons(M,C,rear):
    """Die Hauben sind eigene Netze, damit das Spiel sie leuchten lässt. rear: Ort der hinteren Blaulichter."""
    x,y,z=rear
    for i,s in enumerate((-1,1)):
        bx,by,bz=beacon_place(s); B=Mesh(f'Blaulicht{i}'); B.lathe((bx,by,bz+.02),'z',[(.105,0),(.108,.03),(.102,.15),(.085,.185),(.05,.20),(.0005,.205)],'Blaulicht',24); g=SILL-.36; B.box(C.front(s*.42,g-.62*(g-.985),.075),(.15,.030,.042),'Blaulicht',.010,seg=2); B.box((s*x,y,z+.16),(.22,.22,.15),'Blaulicht',.05,seg=3); B.join()
        M.box((s*x,y,z+.07),(.24,.24,.05),'Schwarz',.01)

def start(): reset(); standard(); mat('Glas',(.006,.007,.009),.08); mat('Visier',(.030,.032,.037),.18); mat('Rollladen',(.55,.56,.58),.42,.45)

def truck(name,out,edges,label=None,heavy=False,**top):
    global SLATS,TRIM
    SLATS=heavy; TRIM=('Dunkelgrau','Schwarz','Lack') if heavy else ('Weiss','Weiss','Visier'); start(); M=Mesh('Aufbau'); C,doors=cab(M); front(M,C)
    if CREW[0]-CREW[1]>.1: doors+=crew(M)
    M.box((0,(CAB+CREW[0])/2,TOP/2+.42),(W-.10,.10,TOP-.92),'Schwarz')    # Spalt zwischen Fahrerhaus und Aufbau
    body(M,edges,label); roof(M,**top); beacons(M,C,(H-.17,R+.20,ROOF)); chassis(M,W,L,AX,RX,F-.45); M.join(); wheels(W,AX,RX)
    for d in doors: part(d,d.hinge)
    finish(name,f'{out}/{name}.glb',out,('RadVorn','RadHinten'))

JOBS={'hlf20':((8.5,2.53,3.14,1.51,3.0),dict(edges=[(.24,1.66),(1.70,3.33),(3.37,None)])),
      'lf10':((7.5,2.15,3.06,1.51,2.94),dict(edges=[(.22,1.05),(1.09,2.72),(2.76,None)],box=1.7,hoses=False)),
      'tlf':((8.0,2.35,3.0),dict(edges=[(.10,1.35),(4.55,None)],label=('4000 LITER',2.95,2.28,1.9),ladders=1,monitor=True,mast=False)),
      'rw':((8.2,2.45,3.15),dict(edges=[(.16,1.52),(1.56,2.92),(2.96,4.62),(4.66,None)],ladders=1,hoses=False,box=3.4)),
      'gw':((7.4,2.20,3.10),dict(edges=[(.10,1.15),(4.10,None)],label=('ATEMSCHUTZ',2.62,2.34,2.2),ladders=0,hoses=False,box=0,mast=False)),
      'gwl':((8.8,2.55,3.35),dict(edges=[],heavy=True,label=('LOGISTIK',3.60,2.35,2.6),ladders=0,hoses=False,box=0,mast=False))}
if __name__=='__main__':
    for n in sys.argv[2:] or JOBS: size,look=JOBS[n]; layout(*size); truck(n,sys.argv[1],**look)
