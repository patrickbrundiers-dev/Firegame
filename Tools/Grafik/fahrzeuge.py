"""Eigene Entwürfe für HLF 20, LF 10 und Drehleiter, ohne Vorbild eines Herstellers. Aufruf: python fahrzeuge.py <Ausgabe>"""
import os,sys; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from teile import *
OUT=sys.argv[1]; WR=.50
def arc(yc,zb,r,n=9):    # Radausschnitt, von vorn nach hinten, am unteren Rand zb
    a0=np.arcsin((zb-WR)/r); t=np.linspace(a0,np.pi-a0,n); return [(yc+r*np.cos(k),WR+r*np.sin(k)) for k in t]
def wheel(M,x,y,tw=.30,dual=False):
    sg=np.sign(x); pr=[(.27,-tw/2),(.44,-tw/2),(.49,-tw/2+.035),(WR,-tw/2+.08),(WR,tw/2-.08),(.49,tw/2-.035),(.44,tw/2),(.29,tw/2)]
    M.lathe((x,y,WR),'x',pr if sg>0 else [(r,-h) for r,h in pr],'Gummi',28)
    rim=[(.30,tw/2-.005),(.285,tw/2-.05),(.24,tw/2-(.13 if dual else .06)),(.15,tw/2-(.13 if dual else .02)),(.13,tw/2-.01),(.10,tw/2+.03),(.0005,tw/2+.035)]; M.lathe((x,y,WR),'x',[(r,h*sg) for r,h in rim],'Alu',20)
    for k in np.linspace(0,2*np.pi,8,endpoint=False): M.lathe((x+sg*(tw/2-(.13 if dual else .03)),y+.195*np.cos(k),WR+.195*np.sin(k)),'x',[(.016,0),(.016,.03*sg),(.0005,.032*sg)],'Stahl',6)
def poly_panel(M,pts,x,m,t=.012):
    sg=np.sign(x); M.prism(pts,x,x+sg*t,m,0)
def cab(M,L,W,yb,top,ax,crew,low=False):
    f=L/2; h=W/2; zb=.62
    pr=[(f-.02,zb),(f,1.0),(f-.02,1.52),(f-.24,top-.24),(f-.42,top-.05),(f-.62,top),(yb,top),(yb,zb)]+arc(ax,zb,.64)[::-1]
    M.prism(pr,-h,h,'Lack',.07,3)
    # Frontscheibe leicht gewölbt aus drei Feldern
    zs,zt=1.56,top-.28; sl=(.22)/(top-.24-1.52); ys=lambda z:f-.02-(z-1.52)*sl
    for a,b,d in((-h+.10,-h+.36,1),(-h+.36,h-.36,0),(h-.36,h-.10,-1)):
        ya=lambda x:.006-.05*max(0,(abs(x)-(h-.36))/.26); M.raw([(a,ys(zs)+ya(a),zs),(b,ys(zs)+ya(b),zs),(b,ys(zt)+ya(b),zt),(a,ys(zt)+ya(a),zt),(a,ys(zs)-.05,zs),(b,ys(zs)-.05,zs),(b,ys(zt)-.05,zt),(a,ys(zt)-.05,zt)],[(0,3,2,1),(3,7,6,2),(0,1,5,4)],'Glas')
    M.box((0,ys(zs)+.015,zs-.03),(W-.18,.05,.05),'Schwarz',.01)
    for x in(-.45,.35): M.tube((x,ys(zs)+.03,zs),(x+.42,ys(zs+.30)+.028,zs+.33),.010,'Schwarz',5)
    # Front: Grill, Stoßfänger, Leuchten
    M.box((0,f+.0,1.32),(W-.46,.05,.20),'Schwarz',.012); 
    for z in(1.265,1.32,1.375): M.box((0,f+.03,z),(W-.52,.02,.016),'Stahl')
    M.text('FEUERWEHR',(0,f+.018,1.12),.125,'Weiss','+y',1.25)
    M.box((0,f+.02,.76),(W+.01,.30,.36),'Weiss',.05,seg=2); M.box((0,f+.165,.70),(1.15,.02,.14),'Schwarz',.005); M.box((0,f+.175,.86),(.52,.015,.11),'Weiss'); M.box((0,f+.05,.56),(W-.3,.2,.07),'Schwarz',.02)
    for s in(-1,1):
        M.box((s*(h-.27),f+.165,.80),(.40,.04,.19),'Schwarz',.015); M.lathe((s*(h-.21),f+.18,.80),'y',[(.075,0),(.075,.012),(.055,.02),(.0005,.022)],'Scheinwerfer',16); M.lathe((s*(h-.37),f+.18,.80),'y',[(.055,0),(.055,.012),(.0005,.018)],'Scheinwerfer',14); M.box((s*(h-.03),f+.13,.80),(.05,.10,.13),'Blinker',.01)
    # Seiten: Fenster, Türen, Tritte, Spiegel
    dw=1.02; y0=f-.40; doors=[(y0,y0-dw)]+([(y0-dw-.10,yb+.16)] if crew else [])
    for s in(-1,1):
        x=s*(h+.001)
        for i,(a,b) in enumerate(doors):
            zt2=top-.26; zlo=1.56; pts=[(a-.02,zlo),(a-.02-(.17 if i==0 else 0),zt2),(b+.06,zt2),(b+.06,zlo)]; poly_panel(M,pts,x,'Glas')
            for (p,q) in(((a+.02,.74 if i==0 else 1.18),(a+.02-(.16 if i==0 else 0),top-.17)),((b,1.18),(b,top-.17))): M.tube((x,p[0],p[1]),(x,q[0],q[1]),.007,'Fuge',4)
            M.tube((x,a+.02-(.16 if i==0 else 0),top-.17),(x,b,top-.17),.007,'Fuge',4); M.box((x+s*.014,b+.16,1.44),(.03,.17,.035),'Schwarz',.008); M.tube((x+s*.03,b-.05,1.0),(x+s*.03,b-.05,1.75),.013,'Alu',6)
        for z in(.47,.70): M.box((s*(h-.10),f-.42,z),(.20,.40,.035),'Alu')
        M.tube((s*h,f-.10,top-.18),(s*(h+.24),f+.10,top-.22),.016,'Schwarz',6); M.tube((s*h,f-.05,1.62),(s*(h+.24),f+.10,1.66),.016,'Schwarz',6); M.box((s*(h+.25),f+.10,top-.45),(.20,.07,.42),'Schwarz',.03,seg=2); M.box((s*(h+.25),f+.062,top-.45),(.16,.006,.36),'Glas')
        M.box((s*(h+.002),(f-.25+yb)/2,1.26),(.012,f-.25-yb,.035),'Gelb')
    M.box((0,yb-.05,1.6),(W-.5,.10,1.6),'Schwarz')
    return zb
def stripes(M,W,ya,yb,z0,z1):
    for s in(-1,1): M.box((s*(W/2+.004),(ya+yb)/2,z0),(.012,ya-yb,.05),'Gelb'); M.box((s*(W/2+.004),(ya+yb)/2,(z0+z1)/2+.06),(.010,ya-yb,z1-z0),'Weiss')
def beacons(L,W,top,rear,zr,low=False):
    for i,s in enumerate((-1,1)):
        B=Mesh(f'Blaulicht{i}'); y=L/2-.95; B.box((s*.66,y,top+.115),(.62,.30,.15),'Blaulicht',.045,seg=3); B.box((s*.62,L/2+.035,1.32),(.17,.03,.07),'Blaulicht',.01)
        B.box((s*(W/2-.16),rear-.01,zr),(.16,.05,.10),'Blaulicht',.015); B.join()
def shutter(M,s,W,ya,yb,z0,z1):
    n=int((z1-z0)/.075); v=[];f=[]; x=s*(W/2+.0); 
    for i in range(n):
        a=z0+(z1-z0)*i/n; b=z0+(z1-z0)*(i+1)/n
        for z,o in((a,.002),(a+.012,.016),(b-.012,.016),(b,.002)): v+=[(x+s*o,ya,z),(x+s*o,yb,z)]
    k=len(v)//2; f=[(2*i,2*i+1,2*i+3,2*i+2) if s>0 else (2*i,2*i+2,2*i+3,2*i+1) for i in range(k-1)]; M.raw(v,[q[::-1] for q in f],'Alu')
    for y in(ya+.02,yb-.02): M.box((x+s*.014,y,(z0+z1)/2),(.035,.045,z1-z0+.06),'Alu')
    M.box((x+s*.016,(ya+yb)/2,z1+.03),(.04,ya-yb,.06),'Alu',.01); M.box((x+s*.028,(ya+yb)/2,z0+.09),(.03,(ya-yb)*.5,.03),'Schwarz')
def rear_lights(M,W,r,z):
    for s in(-1,1): M.box((s*(W/2-.18),r-.02,z),(.30,.05,.11),'Ruecklicht',.012); M.box((s*(W/2-.38),r-.02,z),(.08,.05,.11),'Blinker',.01)
    M.box((0,r-.05,z-.17),(W-.2,.14,.10),'Schwarz',.02); M.box((0,r-.035,z),(.50,.02,.11),'Weiss')
def chassis(M,W,L,ax,rx):
    for s in(-1,1): M.box((s*.42,-.1,.68),(.09,L-1.0,.22),'Schwarz')
    for y in(ax,rx): M.tube((-W/2+.3,y,WR),(W/2-.3,y,WR),.07,'Schwarz',8)
    for s in(-1,1): wheel(M,s*(W/2-.17),ax); wheel(M,s*(W/2-.17),rx,.30,True); wheel(M,s*(W/2-.50),rx,.28,True); M.box((s*(W/2-.35),(ax+rx)/2,.60),(.5,.9,.34),'Stahl' ,.05)
def engine(name,L,W,rear_overhang,crew_back,roof,nsh,top=2.72):
    reset(); standard(); M=Mesh('Aufbau'); f=L/2; ax=f-1.42; rx=-f+rear_overhang; yb=f-crew_back
    cab(M,L,W,yb,top,ax,True); ya=yb-.10; r=-f+.06
    zb=.62; M.prism([(ya,zb),(ya,roof),(r,roof),(r,zb)]+arc(rx,zb,.66)[::-1],-W/2,W/2,'Lack',.03,2)
    span=ya-r-.10; edges=np.linspace(ya-.05,r+.05,nsh+1)
    for s in(-1,1):
        for a,b in zip(edges[:-1],edges[1:]):
            zl=1.22 if abs((a+b)/2-rx)<.75 else .80; shutter(M,s,W,a-.04,b+.04,zl,roof-.30)
        M.box((s*(W/2+.004),(ya+r)/2,roof-.12),(.012,ya-r-.05,.13),'Weiss'); M.box((s*(W/2+.004),(ya+r)/2,roof-.215),(.012,ya-r-.05,.035),'Gelb')
        M.text('FEUERWEHR',(s*(W/2+.014),(ya+r)/2,roof-.12),.10,'Lack','+x' if s>0 else '-x',1.5)
        M.box((s*(W/2-.05),(ya+r)/2,roof+.07),(.06,ya-r-.1,.14),'Alu',.015)
    # Türschrift
    for s in(-1,1): M.text('112',(s*(W/2+.004),f-.95,1.40),.13,'Weiss','+x' if s>0 else '-x')
    # Heck
    v0=.95; z1=roof-.32; n=14; hw=W/2-.32
    for i in range(n): a=v0+(z1-v0)*i/n; b=v0+(z1-v0)*(i+1)/n; M.box((0,r-.008,(a+b)/2),(2*hw,.022,(b-a)*.82),'Alu')
    for s in(-1,1):
        M.box((s*(hw+.04),r-.01,(v0+z1)/2),(.07,.05,z1-v0+.05),'Alu')
        for k in range(6): M.box((s*(W/2-.13),r-.004,1.05+k*.23),(.20,.012,.10),'Gelb' if k%2 else 'Lack')
    M.text('FEUERWEHR',(0,r-.006,roof-.15),.12,'Weiss','-y',1.3); rear_lights(M,W,r,.80)
    M.box((0,(ya+r)/2,roof+.02),(W-.2,ya-r-.1,.03),'Stahl')
    # Dach: Steckleiter, Kasten, Lichtmast, Monitor
    x0=.55; yl0,yl1=r+.05,ya-.25
    for lay in(0,1):
        for s in(-.20,.20): M.box((x0+s,(yl0+yl1)/2,roof+.16+lay*.11),(.04,yl1-yl0,.07),'Alu')
        for y in np.arange(yl0+.15,yl1,.30): M.tube((x0-.2,y,roof+.16+lay*.11),(x0+.2,y,roof+.16+lay*.11),.015,'Alu',5)
    M.box((-.62,(ya+r)/2-.2,roof+.17),(.62,(ya-r)*.55,.28),'Alu',.02); M.lathe((-.1,ya-.45,roof+.03),'z',[(.12,0),(.12,.10),(.06,.14),(.06,.30),(.0005,.31)],'Lack',12); M.tube((-.1,ya-.45,roof+.28),(-.1,ya+.15,roof+.38),.045,'Schwarz',8)
    M.box((0,ya-.16,roof+.10),(.9,.12,.12),'Schwarz',.02)
    for s in(-.3,-.1,.1,.3): M.box((s*1.0,ya-.09,roof+.10),(.13,.02,.09),'Scheinwerfer')
    M.box((0,L/2-.95,top+.02),(1.95,.36,.05),'Schwarz',.015); M.tube((.5,yb+.3,top),(.5,yb+.25,top+.7),.007,'Schwarz',4)
    chassis(M,W,L,ax,rx); M.join(); beacons(L,W,top,r,roof-.12); export(f'{OUT}/{name}.glb')
def truss(name,w,LL,h=.34,m='Weiss'):
    T=Mesh(name)
    for s in(-1,1):
        x=s*w/2; T.box((x,LL/2,0),(.06,LL,.09),m); T.box((x,LL/2,h),(.045,LL,.05),m); n=int(LL/.55)
        for i in range(n): y=LL*i/n; T.tube((x,y,0),(x,y+LL/n/2,h),.014,m,4); T.tube((x,y+LL/n/2,h),(x,y+LL/n,0),.014,m,4)
    for y in np.arange(.2,LL,.32): T.tube((-w/2,y,.01),(w/2,y,.01),.016,'Alu',5)
    T.join()
def ladder(name,L,W):
    reset(); standard(); M=Mesh('Aufbau'); f=L/2; ax=f-1.42; rx=-f+2.45; yb=f-1.75; top=2.42; cab(M,L,W,yb,top,ax,False,True); r=-f+.06; ya=yb-.12; zb=.62; deck=1.36
    M.prism([(ya,zb),(ya,deck),(r,deck),(r,zb)]+arc(rx,zb,.66)[::-1],-W/2,W/2,'Lack',.03,2); M.box((0,(ya+r)/2,deck+.012),(W-.12,ya-r-.08,.03),'Stahl')
    for s in(-1,1):
        for a,b in((ya-.10,rx+.85),(rx-.80,r+.10)):
            if a-b>.4: shutter(M,s,W,a,b,.74,deck-.17)
        M.box((s*(W/2+.004),(ya+r)/2,deck-.06),(.012,ya-r-.05,.05),'Gelb'); M.text('112',(s*(W/2+.004),f-.95,1.40),.13,'Weiss','+x' if s>0 else '-x')
        for y in np.linspace(ya-.1,r+2.7,5): M.tube((s*(W/2-.06),y,deck),(s*(W/2-.06),y,deck+.42),.016,'Alu',5)
        M.tube((s*(W/2-.06),ya-.1,deck+.42),(s*(W/2-.06),r+2.7,deck+.42),.018,'Alu',6)
        for k in range(3): M.box((s*(W/2-.13),r-.004,.95+k*.13),(.2,.012,.08),'Gelb' if k%2 else 'Weiss')
        M.box((s*(W/2-.16),r+.10,deck+.08),(.18,.10,.14),'Schwarz',.02)
    M.text('FEUERWEHR',(0,r-.006,1.18),.13,'Weiss','-y',1.4); rear_lights(M,W,r,.80)
    M.box((-.70,ya-.55,deck+.22),(.75,.8,.40),'Alu',.02); M.box((.70,ya-.55,deck+.22),(.75,.8,.40),'Lack',.02)
    M.lathe((0,-(L/2-1.5),deck),'z',[(1.0,0),(1.0,.12),(.92,.16),(.0005,.16)],'Stahl',28)
    M.box((0,yb+.25,top+.10),(.9,.10,.22),'Stahl',.02); M.box((0,L/2-.95,top+.02),(1.95,.36,.05),'Schwarz',.015)
    chassis(M,W,L,ax,rx); M.join(); beacons(L,W,top,r,deck+.09)
    D=Mesh('Drehkranz')   # Ursprung = Drehpunkt der Leiter in Höhe 2,55 m
    z0=deck+.16-2.55; D.lathe((0,0,z0),'z',[(.86,0),(.86,.16),(.72,.22),(.0005,.22)],'Stahl',28)
    for s in(-1,1): D.prism([(.35,z0+.2),(.16,.42),(-.20,.42),(-.75,z0+.2)],s*.60-.05,s*.60+.05,'Lack',.02); D.tube((s*.42,.55,z0+.25),(s*.42,1.7,.22),.07,'Alu',8)
    D.box((.98,-.30,z0+.62),(.50,.62,.10),'Schwarz',.03); D.box((.98,-.58,z0+.90),(.46,.10,.55),'Schwarz',.03); D.box((.98,.10,z0+.72),(.55,.18,.62),'Lack',.04); D.box((.98,-.1,z0+.24),(.62,1.0,.06),'Stahl'); D.box((-.92,-.1,z0+.48),(.42,.9,.52),'Lack',.03); D.join()
    LL=L-1.5; truss('Leiter',1.02,LL,.42); truss('Leiterteil1',.86,LL,.35); truss('Leiterteil2',.72,LL,.29); truss('Leiterteil3',.58,LL,.24)
    K=Mesh('Korb')   # Ursprung = Leiterspitze, Korbboden hängt davor
    w,d,h=1.5,.85,1.05; K.box((0,d/2+.12,-.42),(w,d,.06),'Alu')
    for z in(-.05,.30,h-.45):
        K.tube((-w/2,.12,z),(w/2,.12,z),.022,'Lack',6); K.tube((-w/2,d+.12,z),(w/2,d+.12,z),.022,'Lack',6)
        for s in(-1,1): K.tube((s*w/2,.12,z),(s*w/2,d+.12,z),.022,'Lack',6)
    for s in(-1,1):
        for y in(.12,d+.12): K.tube((s*w/2,y,-.42),(s*w/2,y,h-.45),.025,'Alu',6)
    K.box((0,d+.13,-.22),(w-.05,.03,.34),'Weiss'); K.text('FEUERWEHR',(0,d+.150,-.22),.14,'Lack','+y',1.15)
    for s in(-.5,.5): K.box((s,d+.18,h-.40),(.20,.08,.14),'Scheinwerfer',.01)
    K.lathe((0,d+.05,h-.42),'z',[(.05,0),(.05,.16),(.0005,.17)],'Lack',10); K.tube((0,d,h-.28),(0,d+.55,h-.20),.045,'Schwarz',8); K.join()
    S=Mesh('Stuetzen')
    for y in(.55,-(L/2-.55)):
        S.box((0,y,.66),(W+1.5,.20,.18),'Stahl',.02)
        for s in(-1,1): S.tube((s*(W/2+.68),y,.10),(s*(W/2+.68),y,.86),.07,'Alu',10); S.box((s*(W/2+.68),y,.05),(.46,.46,.08),'Schwarz',.02); S.box((s*(W/2+.76),y,.66),(.04,.22,.20),'Gelb')
    S.join(); export(f'{OUT}/{name}.glb')
engine('hlf20',8.5,2.5,2.35,2.95,3.0,3)
engine('lf10',7.5,2.5,1.95,2.85,2.85,2,2.62)
ladder('dlk',10.0,2.5)
