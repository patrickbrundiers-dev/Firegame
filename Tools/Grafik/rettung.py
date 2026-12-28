"""Rettungswagen, Notarztfahrzeug und Streifenwagen, selbst gebaut nach der üblichen Bauart, ohne Herstellerzeichen. Aufruf: python rettung.py <Ausgabe> [Name ...]"""
import os,sys; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import lkw
from lkw import *
from aufbau import skyline
STRIPE=(1.20,1.36)
OUT=sys.argv[1]

def more(): mat('Milchglas',(.42,.46,.48),.35); mat('Lackrot',(.52,.012,.010),.35)

class Van(Cab):
    """Transporterfront mit kurzer Haube. f Bug, h halbe Breite, yb Rückwand; k staucht Haube und Dach für das niedrigere Fahrzeug."""
    farbe='Leuchtrot'    # Farbband an den Seiten
    def __init__(s,f,h,yb,top,sill,head,hood,rake):
        s.f,s.h,s.yb,s.top,s.sill,s.head,s.hood,s.stripe,s.band=f,h,yb,top,sill,head,hood,sill-.42,.09
        s.F=Curve([.26,.40,.60,sill-.42,sill-.27,sill-.10,sill,head,head+(top-head)*.55,top],[f-.05,f,f-.005,f-.03,f-.10,f-hood*.58,f-hood,f-hood-rake,f-hood-rake-.16,f-hood-rake-.55])
        s.H=Curve([.26,.45,.80,sill-.10,sill+.02,head,head+(top-head)*.6,top],[h-.05,h-.01,h,h-.015,h-.05,h-.17,h-.27,h-.46])
        s.R=Curve([.26,.60,sill-.2,sill,head,top],[.24,.34,.42,.32,.26,.30])

def alloy(name,x,y,r,w=.23):
    """PKW-Rad mit Leichtmetallfelge und fünf Doppelspeichen, außen bei +x."""
    M=Mesh(name); e=w/2; q=r*.70
    M.lathe((0,0,0),'x',[(q-.01,-e+.02),(q+.03,-e),(r-.03,-e+.005),(r-.008,-e+.03),(r,-e+.06),(r,-.03),(r-.007,-.025),(r-.007,-.01),(r,-.005),(r,.03),(r-.007,.035),(r-.007,.05),(r,.055),(r-.008,e-.03),(r-.03,e-.005),(q+.03,e),(q-.01,e-.015)],'Gummi',40)
    M.lathe((0,0,0),'x',[(q+.004,e-.012),(q-.004,e-.004),(q-.018,e-.010),(q-.026,e-.06),(q-.03,-e+.03)],'Felge',40); M.lathe((0,0,0),'x',[(q-.02,-.02),(.0005,-.03)],'Schwarz',24); M.lathe((0,0,0),'x',[(q*.62,-.018),(q*.62,.012),(.0005,.014)],'Stahl',24)
    for k in np.linspace(0,2*np.pi,5,endpoint=False):
        for d in(-.17,.17):
            a,b=np.array((e-.040,.045*np.cos(k+d*1.5),.045*np.sin(k+d*1.5))),np.array((e-.022,(q-.012)*np.cos(k+d),(q-.012)*np.sin(k+d))); M.tube(a,b,.017,'Felge',6)
        M.lathe((0,.048*np.cos(k+.63),.048*np.sin(k+.63)),'x',[(.009,e-.04),(.009,e-.022),(.0005,e-.02)],'Chrom',6)
    M.lathe((0,0,0),'x',[(.075,e-.07),(.070,e-.030),(.030,e-.022),(.0005,e-.018)],'Felge',20); o=M.join(); o.location=(x,y,r); return o

def tyre(name,x,y,r,dual):
    o=wheel(name,dual); o.data.transform(Matrix.Diagonal((.80,r/.5,r/.5,1))); o.location=(x,y,r); return o

def front(M,C,call,grille):
    f,h=C.f,C.h; lo,hi=grille
    g=Shape(C,0,-.52,.52,lo,hi,.05,12); g.patch(M,'Schwarz',.006); g.ring(M,.016,'Dunkelgrau',.008)
    for z in np.linspace(lo+.04,hi-.04,3): M.tube(C.front(-.48,z,.010),C.front(.48,z,.010),.008,'Alu',5)
    Shape(C,0,-.70,.70,.30,.42,.03,12).patch(M,'Schwarz',.006,3); Shape(C,0,-h+.05,h-.05,.27,.29,.002,14).patch(M,'Schwarz',.008,2)
    q=C.front(0,.50)[1]; M.box((0,q+.012,.50),(.54,.016,.115),'Schwarz',.004); M.box((0,q+.022,.50),(.52,.006,.105),'Weiss'); M.box((.238,q+.0255,.50),(.045,.002,.10),'Plakette'); M.text(call,(-.02,q+.0265,.50),.070,'Schwarz','+y',.36)
    for s in(-1,1):
        l=Shape(C,0,*sorted((s*.60,s*(h-.08))),lambda x:lo+.02+.06*(abs(x)-.6),lambda x:hi+.02+.10*(abs(x)-.6),.04,10); l.patch(M,'Schwarz',.008,4); l.ring(M,.010,'Dunkelgrau',.006)
        inner=Shape(C,0,*sorted((s*.625,s*(h-.10))),lambda x:lo+.045+.06*(abs(x)-.6),lambda x:hi-.005+.10*(abs(x)-.6),.03,10); inner.patch(M,'Alu',.011,4)
        Shape(C,0,*sorted((s*.63,s*(h-.11))),lambda x:hi-.022+.10*(abs(x)-.6),lambda x:hi-.004+.10*(abs(x)-.6),.002,10).patch(M,'Scheinwerfer',.016,2)
        for x,rr in((.675,.038),(.775,.042)):
            if x+rr<h-.10: c=C.front(s*x,(lo+hi)/2+.008); M.lathe((c[0],c[1],c[2]),'y',[(rr+.014,.004),(rr+.014,.016),(rr,.018)],'Schwarz',18); M.lathe((c[0],c[1],c[2]),'y',[(rr,.014),(rr*.5,.019),(.0005,.021)],'Scheinwerfer',18)
        Shape(C,s,f-.42,f-.30,lo+.05,hi+.04,.01,4).patch(M,'Blinker',.008,3); c=C.front(s*.74,.36); M.lathe((c[0],c[1]-.005,.36),'y',[(.040,0),(.040,.018),(.0005,.022)],'Scheinwerfer',12)

def cab(M,C,ax,ry,doors,wheel_z):
    """Hohle Kabine mit Scheiben und Türen. Rückgabe: Türblätter der rechten Seite."""
    f,h=C.f,C.h; zs=sorted(set(np.round(np.r_[.26,.30,.36,np.linspace(.42,C.sill-.45,5),np.linspace(C.sill-.42,C.sill+.02,12),np.linspace(C.sill+.08,C.head,8),np.linspace(C.head+.03,C.top,8)],3)))
    S=C.solid(M,zs,'Lack'); K=C.solid(M,[.52]+[z for z in zs if .55<z<C.top-.07]+[C.top-.055],'Innen',T); M.o.remove(S); M.o.remove(K); boolean(S,K,'DIFFERENCE')
    for y in ax:
        for s in(-1,1):
            t=np.linspace(0,2*np.pi,44,endpoint=False); c=M.prism([(y+ry*np.cos(k),lkw.WR+.02+ry*np.sin(k)) for k in t],s*(h-.34),s*(h+.2),'Unterboden'); M.o.remove(c); boolean(S,c,'DIFFERENCE')
    ws=Shape(C,0,-h+.17,h-.17,lambda x:C.sill+.03+.03*(abs(x)/h)**2,C.head-.01,.06,20); boolean(S,ws.cutter(M,.12,-.30),'DIFFERENCE'); ws.patch(M,'Scheibe',-.010); ws.ring(M,.030,'Schwarz',.004)
    leaves=[]
    for s in(-1,1):
        for p0,p1,lo,slope,w0,nm in doors:
            D=Shape(C,s,p0,p1,lo,lambda y,slope=slope:min(C.head+.03,slope(y)+.09),.05,14)
            G=Shape(C,s,p0+w0,p1-.10,C.sill+.0,lambda y,slope=slope:min(C.head-.05,slope(y)),.04,16)
            if nm is None: boolean(S,G.cutter(M,.10,-.2),'DIFFERENCE'); G.patch(M,'Scheibe',-.010); G.ring(M,.020,'Schwarz',.003); continue
            
            for gap in(.006,.0072,.0085,.0053):    # Der exakte Löser verliert das Blatt bei ungünstigen Kanten, dann hilft ein anderer Spalt
                leaf=copy(S); boolean(leaf,D.grow(-gap).cutter(M,.10,-.12),'INTERSECT'); boolean(leaf,G.cutter(M,.08+gap,-.11-gap*2,6),'DIFFERENCE')
                if len(leaf.data.polygons)>60: break
                bpy.data.objects.remove(leaf)
            else: raise RuntimeError('Türblatt fehlt: '+nm)
            boolean(S,D.cutter(M,.10,-.12),'DIFFERENCE'); Q=M if s<0 else Mesh(nm); Q.o.append(leaf); G.patch(Q,'Scheibe',-.010); G.ring(Q,.020,'Schwarz',.003)
            y=p0+.15; q=C.side(s,y,C.sill-.14); Q.box((q[0]+s*.020,y,C.sill-.14),(.026,.18,.030),'Schwarz',.010,seg=2); Q.box((s*(h-.085),(p0+p1)/2,.80),(.05,(p1-p0)*.75,.40),'Innen',.02)
            Shape(C,s,p0+.010,p1-.010,C.stripe,C.stripe+C.band,.002,8).patch(Q,C.farbe,.004,6)
            if s>0: Q.hinge=(h-.02,p1-.02,0); leaves.append(Q)
    M.o.append(S)
    for s in(-1,1):
        a=doors[0][1]; r0=C.side(s,a-.08,C.sill+.04); M.tube(r0,(r0[0]+s*.16,a-.04,C.sill+.10),.020,'Schwarz',7); M.box((r0[0]+s*.21,a-.02,C.sill+.20),(.17,.10,.30),'Schwarz',.035,seg=3); M.box((r0[0]+s*.21,a-.073,C.sill+.20),(.14,.006,.25),'Spiegel')
        for y in ax: arch_trim(M,s,h-.012,y,ry,.30,.035)
    M.box((0,f-C.hood-.36,C.sill-.07),(2*h-.34,.42,.20),'Schwarz',.05,seg=2); M.box((0,(doors[0][0]+f-1.0)/2,.55),(2*h-.24,f-1.0-doors[0][0]+.3,.05),'Schwarz'); wc=(-.45,f-C.hood-.64,wheel_z)
    t=np.linspace(0,2*np.pi,17); ring=[(wc[0]+.19*np.cos(k),wc[1]+.08*np.sin(k),wc[2]+.17*np.sin(k)) for k in t]
    for p,q in zip(ring[:-1],ring[1:]): M.tube(p,q,.013,'Schwarz',5)
    for x in(-.45,.45): seat(M,x,doors[0][0]+.36,.82)
    return leaves

def bar(M,B,s,y,z,w=.46): B.box((s*(w/2+.12),y,z+.055),(w,.24,.10),'Blaulicht',.04,seg=4); M.box((s*(w/2+.12),y,z),(w+.02,.26,.02),'Chrom',.006)

def ambulance():
    reset(); standard(); more(); lack=MATS['Lack']; lack.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.74,.74,.71,1)
    r=lkw.WR=.36; L,W=6.6,2.2; f=L/2; top=2.42; yb=1.02; roof=2.78; M=Mesh('Aufbau'); C=Van(f,1.02,yb,top,1.40,2.06,.66,.64); C.stripe,C.band=.86,.20; ax,rx=f-.98,-f+1.35; a=f-1.14
    leaves=cab(M,C,[ax],.44,[(yb+.13,a,lambda y:max(.50,(lkw.WR+.02+np.sqrt(max(0,.47**2-(y-ax)**2))) if abs(y-ax)<.47 else .50),lambda y:1.46+(a-.12-y)*1.55+.12,.09,'TuerVorn')],1.52)
    front(M,C,'FC  831',(.74,.98))
    # Kofferaufbau mit gerundeten Kanten und Radausschnitt
    ya=yb-.03; b=-f+.10; arch=.45; z0=.42; h=W/2; a0=np.arcsin((z0-r)/arch); t=np.linspace(a0,np.pi-a0,20)
    O=M.prism([(ya,z0),(ya,roof-.10),(ya-.12,roof),(b+.05,roof),(b,roof-.05),(b,z0)]+[(rx-arch*np.cos(k),r+arch*np.sin(k)) for k in t],-h,h,'Lack',.05,4)
    M.box((0,ya+.10,2.26),(1.9,.34,.84),'Lack',.08,seg=3)    # Übergang zur Kabine
    for s in(-1,1):
        fc='+x' if s>0 else '-x'; well(M,rx,arch-.004,h); arch_trim(M,s,h,rx,arch,z0,.035); e=h+.004
        # Rotes Band, darüber Leuchtgelb mit demselben Ortsbild wie an den Löschfahrzeugen
        M.box((s*e,(ya+b)/2,1.02),(.006,ya-b-.10,.34),'Leuchtrot'); skyline(M,s,s*(e+.002),[(ya-.05,b+.05)],-.43,.75,STRIPE)
        M.text('RETTUNGSDIENST',(s*(h+.006),(ya-1.25+b)/2-.05 if s>0 else ya-2.15,2.37),.15,'Lackrot',fc,2.0)
        M.box((s*(h+.002),(ya+b)/2,roof-.085),(.006,ya-b-.2,.05),'Leuchtgelb')
        for y in(ya-.5,b+.5): M.box((s*(h+.012),y,roof-.20),(.035,.34,.07),'Scheinwerfer',.008)
        # Fenster mit Milchglas, Türfugen, Klappen
        def seam(y0,y1,z1,z2):
            for q in(y0,y1): M.box((s*(h+.001),q,(z1+z2)/2),(.006,.012,z2-z1),'Fuge')
            for q in(z1,z2): M.box((s*(h+.001),(y0+y1)/2,q),(.006,abs(y1-y0),.012),'Fuge')
        def pane(y,z,w,hh): M.box((s*(h+.004),y,z),(.012,w,hh),'Schwarz',.03,seg=2); M.box((s*(h+.012),y,z),(.006,w-.06,hh-.06),'Milchglas')
        if s>0: seam(ya-.12,ya-1.22,.50,2.45); pane(ya-.67,1.92,.80,.62); M.box((s*(h+.022),ya-1.10,1.30),(.03,.05,.20),'Schwarz',.01); M.box((s*(h+.02),ya-1.35,2.47),(.03,2.4,.04),'Alu')
        else: seam(ya-.10,ya-.95,.50,2.30); M.box((s*(h+.018),ya-.86,1.42),(.03,.05,.16),'Schwarz',.01); pane(ya-1.75,1.98,.95,.50)
        seam(b+.75,b+.12,.50,.80 if s>0 else 1.95); [M.box((s*(h-.02),(p+q)/2,z0-.01),(.06,p-q,.06),'Alu',.01) for p,q in((ya-.05,rx+.5),(rx-.5,b+.05))]
    # Heck: Doppeltür, Fenster, Warnstreifen, Leuchten
    y=b-.004
    for s in(-1,1):
        M.box((s*.42,y,1.50),(.80,.010,1.98),'Fuge'); M.box((s*.42,y-.004,1.50),(.775,.012,1.955),'Lack',.004); M.box((s*.42,y-.012,2.02),(.56,.012,.52),'Schwarz',.03,seg=2); M.box((s*.42,y-.019,2.02),(.50,.006,.46),'Milchglas')
        M.box((s*.10,y-.03,1.45),(.035,.04,.34),'Schwarz',.01); M.tube((s*.80,y-.03,.60),(s*.80,y-.03,2.40),.014,'Alu',6)
        chevrons(M,s*.42,y-.014,.62,1.34,.74,s)
        for k,m in enumerate(('Blinker','Ruecklicht','Ruecklicht')): M.box((s*(h-.11),b-.012,1.20-k*.20),(.12,.03,.17),m,.012,seg=2)
        M.box((s*(h-.11),b-.012,2.52),(.12,.03,.10),'Blinker',.01)
    M.text('RETTUNGSDIENST',(0,y-.006,2.60),.13,'Lackrot','-y',1.45); M.box((0,b-.08,.50),(W-.12,.22,.08),'Riffel',.01); M.box((0,b-.14,.40),(W-.10,.16,.14),'Dunkelgrau',.03,seg=2)
    M.box((0,b-.225,.40),(.54,.015,.115),'Schwarz',.004); M.box((0,b-.234,.40),(.52,.006,.105),'Weiss'); M.box((-.238,b-.238,.40),(.045,.002,.10),'Plakette'); M.text('FC  831',(.02,b-.239,.40),.070,'Schwarz','-y',.36)
    # Dach: Klimagerät, Luke, Antennen
    M.box((0,-.55,roof+.09),(1.05,.90,.18),'Weiss',.05,seg=3); M.box((0,-.55,roof+.185),(.6,.5,.02),'Dunkelgrau',.008); M.box((0,-2.1,roof+.04),(.6,.6,.07),'Dunkelgrau',.02)
    for x in(-.5,.5): M.tube((x,.35,roof),(x,.28,roof+.5),.006,'Schwarz',5)
    M.box((0,ya-.24,roof+.07),(.24,.22,.12),'Weiss',.02); M.text('RETTUNG',(0,ya+.274,2.535),.16,'Lackrot','+y',1.0)
    for i,s in enumerate((-1,1)):
        B=Mesh(f'Blaulicht{i}'); bar(M,B,s,ya-.24,roof+.01,.60); B.box((s*(h-.16),b+.18,roof+.055),(.20,.22,.10),'Blaulicht',.04,seg=3); M.box((s*(h-.16),b+.18,roof+.0),(.22,.24,.02),'Chrom'); c=C.front(s*.36,.98); B.box((c[0],c[1]+.018,.98),(.16,.03,.055),'Blaulicht',.012,seg=2); B.join()
    M.box((0,(rx+ax)/2,.40),(1.1,ax-rx,.14),'Unterboden'); M.tube((-W/2+.3,rx,r),(W/2-.3,rx,r),.06,'Unterboden',8); [Shape(C,g,a+.012,f-.50,C.stripe,C.stripe+C.band,.002,6).patch(M,'Leuchtrot',.004,6) for g in(-1,1)]
    M.join(); alloy('RadVorn',1.02-.12,ax,r); tyre('RadHinten',h-.14,rx,r,True)
    for d in leaves: part(d,d.hinge)
    finish('rtw',f'{OUT}/rtw.glb',OUT,('RadVorn','RadHinten'))

def paint(m,rgb): MATS[m].node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(*rgb,1)

class Closed(Van):
    """Kastenwagen: dieselbe Front, die Karosserie läuft als ein Stück bis zum Heck."""
    def __init__(s,f,h,top,sill,head,hood,rake):
        Van.__init__(s,f,h,-f,top,sill,head,hood,rake)
        s.H=Curve([.26,.45,.80,sill-.05,sill+.05,head,top-.20,top-.07,top],[h-.05,h-.01,h,h-.012,h-.03,h-.10,h-.15,h-.22,h-.40])
        s.B=Curve([.26,.45,.70,sill,head,top-.12,top],[-f+.06,-f,-f,-f+.015,-f+.06,-f+.12,-f+.30])
    def back(s,x,z,o=0): q=s.R(z)*.5; d=np.clip(abs(x)-(s.H(z)-q),0,q*.999); return np.array((x,s.B(z)+(q-np.sqrt(q*q-d*d))-o,z))
    def pt(s,g): return (lambda p,z,o=0:s.back(p,z,o)) if g==2 else Cab.pt(s,g)
    def side(s,g,y,z,o=0):
        q=s.R(z); d=np.clip(max(y-(s.F(z)-q),(s.B(z)+q*.5)-y),0,q*.98); return np.array((g*(s.H(z)-(q-np.sqrt(q*q-d*d))+o),y,z))
    def outline(s,z,t=0):
        hh,ff,b,q=s.H(z)-t,s.F(z)-t,s.B(z)+t,s.R(z)-t; e=q*.5; a=np.linspace(0,np.pi/2,9)
        P=[(hh-e+e*np.sin(k),b+e-e*np.cos(k)) for k in a]+[(hh,y) for y in np.linspace(b+e,ff-q,12)[1:-1]]+[(hh-q+q*np.cos(k),ff-q+q*np.sin(k)) for k in a]
        return [(x,y,z) for x,y in P]+[(0,ff,z)]+[(-x,y,z) for x,y in P[::-1]]+[(0,b,z)]

def van(crew=False):
    """Kastenwagen mit Schiebetür. Einsatzleitwagen in Feuerwehrrot mit Markise rechts, Teleskopmast und Funkantennen, oder
    kürzerer, niedriger Mannschaftswagen in Weiß mit rotem Band."""
    reset(); standard(); more(); paint('Lack',(.74,.74,.71) if crew else (.47,.014,.010)); r=lkw.WR=.35 if crew else .36; L,W=(4.95,2.0) if crew else (5.9,2.08); f=L/2; h=W/2; top=2.06 if crew else 2.50; sill,head=(1.22,1.72) if crew else (1.38,2.02); word='MANNSCHAFT' if crew else 'EINSATZLEITUNG'; tint='Weiss' if crew else 'Lackrot'; plate='FC  119' if crew else 'FC  811'; M=Mesh('Aufbau')
    C=Closed(f,h,top,sill,head,.62,.62); C.stripe,C.band=(.76,.24) if crew else (.84,.22); band=C.farbe='Leuchtrot' if crew else 'Leuchtgelb'; z1=C.stripe+C.band; ax,rx=f-.98,-f+(.95 if crew else 1.15); a=f-1.14; bp=.52 if crew else .92
    cut=lambda y,x0:(r+.02+np.sqrt(max(0,.47**2-(y-x0)**2))) if abs(y-x0)<.47 else .48
    leaves=cab(M,C,[ax,rx],.44,[(bp,a,lambda y:max(.48,cut(y,ax)),lambda y:sill+.06+(a-.12-y)*1.55+.12,.09,'TuerVorn')],sill+.12)
    front(M,C,plate,(.66,.88) if crew else (.72,.96)); y0,y1=(-.62 if crew else -.42),bp-.05    # Schiebetür
    for s in(-1,1):
        fc='+x' if s>0 else '-x'
        for u0,u1 in((y0+.12,y1-.14),(-f+.22,y0-.10)) if crew else ((y0+.12,y1-.14),(-1.62,y0-.10),(-f+.22,-1.74)):
            g=Shape(C,s,u0,u1,sill+.07,head,.07,14); g.patch(M,'Glas',.006); g.ring(M,.022,'Schwarz',.005)
        if s>0:
            Shape(C,s,y0,y1,.46,head+.09,.05,14).ring(M,.010,'Fuge',.003); M.box((C.side(1,(y0-f)/2,sill-.12)[0]+.012,(y0-f+.25)/2,sill-.12),(.020,f+y0-.30,.035),'Schwarz',.006); q=C.side(s,y1-.12,sill-.14); M.box((q[0]+.022,y1-.12,sill-.14),(.03,.05,.20),'Schwarz',.01)
            Shape(C,s,y0+.012,y1-.012,C.stripe,z1,.002,8).patch(M,band,.004,6)
        else: Shape(C,s,y0,y1,C.stripe,z1,.002,8).patch(M,band,.004,6)
        Shape(C,s,-f+.16,y0-.012,C.stripe,z1,.002,14).patch(M,band,.004,6); Shape(C,s,-f+.16,bp-.02,z1+.06,z1+.09,.002,14).patch(M,band if crew else 'Weiss',.004,2); Shape(C,s,a+.012,f-.50,C.stripe,z1,.002,8).patch(M,band,.004,6)
        zt=(C.stripe+z1)/2; w=C.side(s,-1.15,zt); M.text(word,(w[0]+s*.008,-1.12 if crew else -1.22,zt),.13,tint,fc,.92 if crew else 1.25)
        for y in(ax,rx): well(M,y,.438,h)
        for y in() if crew else (-2.3,.4): q=C.side(s,y,2.20); M.box((q[0]+s*.012,y,2.20),(.03,.30,.055),'Scheinwerfer',.008)
        M.box((s*(h-.02),(ax+rx)/2,.36),(.06,ax-rx-1.0,.10),'Schwarz',.02,seg=2)
        # Heckleuchten
        l=Shape(C,2,*sorted((s*(h-.16),s*(h-.035))),.86 if crew else .92,1.30 if crew else 1.52,.03,8); l.patch(M,'Ruecklicht',.010,4); l.ring(M,.008,'Schwarz',.009); Shape(C,2,*sorted((s*(h-.155),s*(h-.04))),1.02,1.12,.01,6).patch(M,'Blinker',.013,3)
        g=Shape(C,2,*sorted((s*.06,s*(h-.24))),sill+.08,head-.02,.06,10); g.patch(M,'Glas',.008); g.ring(M,.022,'Schwarz',.007)
        chevrons(M,s*.42,-f-.006,.56,sill-.04,.74,s); M.box((s*.055,-f-.010,sill+.03),(.03,.03,.16),'Schwarz',.008)
    M.box((0,-f-.004,(.47+head)/2),(.012,.012,head-.40),'Fuge'); M.box((0,-f-.03,.42),(W-.12,.14,.14),'Dunkelgrau',.03,seg=2)
    y=-f-.108; M.box((0,y,.42),(.54,.016,.115),'Schwarz',.004); M.box((0,y-.010,.42),(.52,.006,.105),'Weiss'); M.box((-.238,y-.0135,.42),(.045,.002,.10),'Plakette'); M.text(plate,(.02,y-.0145,.42),.070,'Schwarz','-y',.36)
    # Dach: eingerollte Markise rechts, liegender Teleskopmast links, Klimagerät, Antennen, Kennung
    if not crew:
        M.tube((h-.22,-2.35,top-.03),(h-.22,.75,top-.03),.065,'Weiss',14); M.box((h-.20,-.8,top-.11),(.10,3.2,.05),'Alu',.01)
        for k in(-2.35,.75): M.box((h-.22,k,top-.03),(.16,.05,.16),'Dunkelgrau',.02,seg=2)
        for q,e in((.055,.0),(.042,.35),(.030,.65)): M.tube((-.62,-2.45,top+.12),(-.62,.10+e,top+.12),q,'Alu',12)
        M.box((-.62,-2.45,top+.08),(.20,.24,.20),'Dunkelgrau',.03,seg=2); M.box((-.62,.0,top+.05),(.16,.08,.12),'Dunkelgrau',.01); M.box((-.62,.82,top+.13),(.26,.12,.12),'Scheinwerfer',.02)
        M.box((.02,-1.0,top+.08),(.72,.86,.15),'Weiss',.05,seg=3); M.box((.02,-1.0,top+.158),(.42,.46,.02),'Dunkelgrau',.008)
    for x,yy,hh in((.0,-.2,.45),) if crew else ((.28,.30,.62),(-.22,.30,.62),(.30,-1.95,.48),(-.10,-1.95,.48)): M.lathe((x,yy,top-.01),'z',[(.034,0),(.022,.045),(.006,.06),(.0045,hh),(.0005,hh)],'Schwarz',8)
    yb=bp+.06; M.box((0,yb,top+.055),(.26,.24,.11),'Weiss',.02); M.text('112' if crew else 'ELW',(0,yb+.122,top+.055),.075,'Lackrot','+y',.21)
    for i,s in enumerate((-1,1)):
        B=Mesh(f'Blaulicht{i}'); bar(M,B,s,yb,top+.01,.52); B.box((s*(h-.52),-f+.55,top+.05),(.18,.20,.10),'Blaulicht',.04,seg=3); M.box((s*(h-.52),-f+.55,top+.0),(.20,.22,.02),'Chrom'); c=C.front(s*.36,.98); B.box((c[0],c[1]+.018,.98),(.16,.03,.055),'Blaulicht',.012,seg=2); B.join()
    M.box((0,(rx+ax)/2,.36),(1.1,ax-rx,.14),'Unterboden'); M.tube((-W/2+.3,rx,r),(W/2-.3,rx,r),.06,'Unterboden',8)
    # Besprechungstisch hinter den Scheiben
    if not crew: M.box((-.35,-.9,1.12),(1.0,1.1,.04),'Alu',.01)
    for x,yy in((-.5,-.35),(0,-.35),(.5,-.35),(-.5,-1.3),(0,-1.3),(.5,-1.3)) if crew else ((.45,-1.5),(.45,-.6)): seat(M,x,yy,.70 if crew else .82)
    M.join(); alloy('RadVorn',h-.12,ax,r); alloy('RadHinten',h-.12,rx,r)
    for d in leaves: d.text('FEUERWEHR',tuple(C.side(1,(bp+a)/2+.02,zt,.010)),.13,tint,'+x',.72); part(d,d.hinge)
    name='mtw' if crew else 'elw'; finish(name,f'{OUT}/{name}.glb',OUT,('RadVorn','RadHinten'))

def car(name,word,plate,police=False,fire=False):
    """Kombi für Notarzt, Polizei oder Feuerwehr. Polizei: Silber mit Blau, Feuerwehr: Rot mit Leuchtgelb."""
    reset(); standard(); more(); paint('Lack',(.50,.52,.54) if police else (.74,.74,.71))
    if police: paint('Leuchtrot',(.006,.045,.40)); paint('Lackrot',(.006,.035,.30))
    if fire: paint('Lack',(.47,.014,.010))
    r=lkw.WR=.35; L,W=4.9,2.0; f=L/2; h=.96; top=1.76; M=Mesh('Aufbau')
    class Suv(Van):
        def __init__(s):
            Van.__init__(s,f,h,-f,top,1.10,1.60,1.12,.72)
            s.F=Curve([.26,.40,.60,.80,.92,1.00,1.10,1.60,1.69,top],[f-.05,f,f-.005,f-.02,f-.09,f-.46,f-1.16,f-1.84,f-2.02,f-2.42])
            s.B=Curve([.26,.45,.70,1.05,1.60,1.72,top],[-f+.06,-f,-f+.01,-f+.05,-f+.24,-f+.34,-f+.70])
        def back(s,x,z,o=0): q=s.R(z)*.7; d=np.clip(abs(x)-(s.H(z)-q),0,q*.999); return np.array((x,s.B(z)+(q-np.sqrt(q*q-d*d))-o,z))
        def pt(s,g): return (lambda p,z,o=0:s.back(p,z,o)) if g==2 else Cab.pt(s,g)
        def side(s,g,y,z,o=0):
            q=s.R(z); d=np.clip(max(y-(s.F(z)-q),(s.B(z)+q*.7)-y),0,q*.98); return np.array((g*(s.H(z)-(q-np.sqrt(q*q-d*d))+o),y,z))
        def outline(s,z,t=0):
            hh,ff,b,q=s.H(z)-t,s.F(z)-t,s.B(z)+t,s.R(z)-t; e=q*.7; a=np.linspace(0,np.pi/2,9)
            P=[(hh-e+e*np.sin(k),b+e-e*np.cos(k)) for k in a]+[(hh,y) for y in np.linspace(b+e,ff-q,9)[1:-1]]+[(hh-q+q*np.cos(k),ff-q+q*np.sin(k)) for k in a]
            return [(x,y,z) for x,y in P]+[(0,ff,z)]+[(-x,y,z) for x,y in P[::-1]]+[(0,b,z)]
    C=Suv(); C.stripe,C.band=.84,.19; C.farbe='Leuchtgelb' if fire else 'Leuchtrot'; top_z=C.stripe+C.band; ax,rx=f-.92,-f+.98; a=f-1.55; bp=.02; cut=lambda y,x0:(r+.02+np.sqrt(max(0,.45**2-(y-x0)**2))) if abs(y-x0)<.45 else .42
    slope=lambda y:1.19+(a-.12-y)*1.05+.06; full=lambda y:9
    leaves=cab(M,C,[ax,rx],.42,[(bp,a,lambda y:max(.42,cut(y,ax)),slope,.07,'TuerVorn'),(bp-1.0,bp-.03,lambda y:max(.42,cut(y,rx)),full,.09,'TuerHinten'),(rx-.42,bp-1.05,.9,lambda y:1.56-max(0,(rx-.05-y))*.55,.12,None)],1.24)
    front(M,C,plate,(.64,.84))
    w=Shape(C,2,-.66,.66,1.12,1.57,.05,14); w.patch(M,'Glas',.008); w.ring(M,.020,'Schwarz',.007)
    for s in(-1,1):
        fc='+x' if s>0 else '-x'
        l=Shape(C,2,*sorted((s*.66,s*.88)),.78,1.08,.03,8); l.patch(M,'Ruecklicht',.010,4); l.ring(M,.008,'Schwarz',.009); Shape(C,s,rx-.44,bp-1.02,C.stripe,top_z,.002,6).patch(M,C.farbe,.004,6); Shape(C,s,a+.012,f-.56,C.stripe,lambda y:top_z-.13*np.clip((y-(f-1.5))/.5,0,1),.002,8).patch(M,C.farbe,.004,6)
        for y in(ax,rx): well(M,y,.418,h)
        for x in(-.55,.55): M.tube((s*.60,-1.55,top-.02),(s*.60,.35,top+.01),.016,'Alu',7)
    chevrons(M,0,-f-.004,.58,.98,1.10,1); q=C.back(0,.48)[1]; M.box((0,q-.012,.48),(.54,.016,.115),'Schwarz',.004); M.box((0,q-.022,.48),(.52,.006,.105),'Weiss'); M.box((-.238,q-.0255,.48),(.045,.002,.10),'Plakette'); M.text(plate,(.02,q-.0265,.48),.070,'Schwarz','-y',.36)
    Shape(C,2,-.80,.80,.28,.37,.03,10).patch(M,'Schwarz',.010,3)
    yb=.10; M.box((0,yb,top+.055),(.30,.24,.09),'Weiss',.02); M.text(word,(0,yb+.122,top+.055),.055,'Lackrot','+y',.27)
    for i,s in enumerate((-1,1)):
        B=Mesh(f'Blaulicht{i}'); bar(M,B,s,yb,top+.02,.46); c=C.front(s*.34,.80); B.box((c[0],c[1]+.030,.80),(.14,.03,.045),'Blaulicht',.012,seg=2); B.join()
        M.box((s*.30,yb,top-.0),(.05,.2,.05),'Schwarz')
    M.box((0,(rx+ax)/2,.34),(1.1,ax-rx,.12),'Unterboden'); M.lathe((0,-1.3,top-.03),'z',[(.03,0),(.02,.04),(.006,.05),(.004,.30),(.0005,.30)],'Schwarz',8); seat(M,-.45,-.62,.74); seat(M,.45,-.62,.74)
    M.join(); alloy('RadVorn',h-.12,ax,r); alloy('RadHinten',h-.12,rx,r)
    for d in leaves:
        if d.name=='TuerVorn': d.text(word,tuple(C.side(1,(bp+a)/2+.09,.935,.010)),.125,'Lackrot' if fire else 'Weiss','+x',.66)
        part(d,d.hinge)
    finish(name,f'{OUT}/{name}.glb',OUT,('RadVorn','RadHinten'))

JOBS={'rtw':ambulance,'elw':van,'nef':lambda:car('nef','NOTARZT','FC  821'),'streifenwagen':lambda:car('streifenwagen','POLIZEI','FC  110',True),'mtw':lambda:van(True)}
for n in sys.argv[2:] or JOBS: JOBS[n]()
