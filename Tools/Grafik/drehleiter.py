"""Drehleiter mit eigenem Aufbau und dem gemeinsamen Fahrerhaus aus aufbau.py. Aufruf: python drehleiter.py <Ausgabe>"""
import aufbau
from aufbau import *

def truss(name,w,LL,h,m='Weiss'):
    """Leiterteil mit Untergurt, Obergurt, Fachwerk und Sprossen."""
    T=Mesh(name); n=max(1,int(LL/.62)); st=LL/n
    for s in(-1,1):
        x=s*w/2; T.box((x,LL/2,0),(.050,LL,.075),m,.008); T.box((x,LL/2,h),(.036,LL,.042),m,.006)
        for i in range(n): y=st*i; T.tube((x,y+.01,.02),(x,y+st/2,h),.0125,m,5); T.tube((x,y+st/2,h),(x,y+st-.01,.02),.0125,m,5)
    for y in np.arange(.2,LL,.30): T.box((0,y,.015),(w,.030,.024),'Alu')
    T.join()

def ladder(name,out):
    aufbau.layout(10.0,2.55,top=2.50,sill=1.62); L,f,ax,rx,yb,top=aufbau.L,aufbau.F,aufbau.AX,aufbau.RX,aufbau.CAB,aufbau.TOP
    start(); M=Mesh('Aufbau'); C,doors=cab(M); front(M,C); r=-f+.08; ya=yb-.08; deck=1.38
    z1=deck-.13; spans=[(ya-.10,ya-1.55),(ya-1.68,rx+.80),(rx-.80,r+.38)]; N=[((s*W/2,(a+b)/2,(.62+z1)/2),(.12,a-b,z1-.62)) for a,b in spans for s in(-1,1)]; shell(M,W,ya,r,deck,rx,.6,N,arch=.64)
    treads(M,-W/2+.05,W/2-.05,r+.05,ya-.05,deck+.006)
    for s in(-1,1):
        fc='+x' if s>0 else '-x'; well(M,rx,.635,W/2)
        for a,b in spans:
            shutter(M,s,W,a-.004,b+.004,.62,z1); e=s*(W/2+.004)
            for y in(a+.016,b-.016): M.box((e,y,(.62+z1)/2),(.012,.032,z1-.62+.06),'Alu',.003)
            for z in(.604,z1+.016): M.box((e,(a+b)/2,z),(.012,a-b+.06,.032),'Alu',.003)
        M.box((s*(W/2+.002),(ya+r)/2,deck-.045),(.005,ya-r-.08,.045),'Leuchtgelb')
        # Geländer am Podium
        x=s*(W/2-.07); ys=np.linspace(ya-.75,r+2.55,5)
        for y in ys: M.tube((x,y,deck),(x,y,deck+.62),.016,'Alu',7)
        for z in(.34,.62): M.tube((x,ys[0],deck+z),(x,ys[-1],deck+z),.016,'Alu' if z<.5 else 'Leuchtgelb',7)
        M.box((s*(W/2-.03),rx,deck+.03),(.05,1.2,.06),'Alu',.01)
        # Stützenkästen mit Warnstreifen
        for y in(.55,-(f-.55)):
            for k in range(3): M.box((s*(W/2+.0035),y-.12+k*.12,.55),(.006,.06,.10),'Leuchtrot' if k%2 else 'Leuchtgelb')
        chevrons(M,s*(W/2-.26),r-.004,.98,deck-.04,.42,s); M.box((s*.42,ya-.42,deck+.24),(.74,.62,.46),'Lack' if s>0 else 'Alu',.025,seg=2); M.box((s*.42,ya-.735,deck+.24),(.62,.012,.36),'Rollladen',.0)
    M.text('FEUERWEHR',(0,r-.006,1.17),.15,'Weiss','-y',1.35); rear_lights(M,W,r,.80); M.box((0,r-.05,.44),(1.4,.24,.03),'Riffel')
    M.lathe((0,-(f-1.5),deck),'z',[(1.03,0),(1.03,.07),(.97,.09),(.97,.15),(.90,.17),(.0005,.17)],'Stahl',44)
    for k in np.linspace(0,2*np.pi,24,endpoint=False): M.lathe((.935*np.cos(k),-(f-1.5)+.935*np.sin(k),deck+.16),'z',[(.018,0),(.018,.025),(.0005,.025)],'Alu',6)
    M.box((0,yb+.12,top+.10),(.80,.10,.26),'Dunkelgrau',.02); M.box((0,yb+.12,top+.25),(.86,.16,.05),'Gummi',.01)      # Leiterauflage
    horns(M,f-1.50,top-.02,0); beacons(M,C,(W/2-.17,r+.18,deck)); chassis(M,W,L,ax,rx,f-.45); M.join(); wheels(W,ax,rx)
    for d in doors: part(d,d.hinge)
    D=Mesh('Drehkranz')    # Ursprung = Drehpunkt der Leiter in Höhe 2,55 m
    z0=deck+.17-2.55; D.lathe((0,0,z0),'z',[(.88,0),(.88,.09),(.84,.12),(.0005,.12)],'Dunkelgrau',36)
    for s in(-1,1):
        D.prism([(.55,z0+.12),(.42,z0+.40),(.16,.10),(-.16,.14),(-.34,-.10),(-.72,z0+.12)],s*.615-.045,s*.615+.045,'Lack',.015); D.lathe((s*.615,0,0),'x',[(.11,-.07),(.11,.07),(.0005,.075)],'Alu',18) if s>0 else D.lathe((s*.615,0,0),'x',[(.11,.07),(.11,-.07),(.0005,-.075)],'Alu',18)
        D.tube((s*.40,.62,z0+.20),(s*.40,1.05,-.33),.075,'Lack',14); D.tube((s*.40,1.05,-.33),(s*.40,1.45,-.12),.042,'Chrom',12)
        for k in range(3): D.box((s*.663,-.30+k*.16,z0+.30),(.004,.07,.07),'Leuchtgelb')
    # Bedienstand links der Leiter mit Sitz, Pult und Schutzbügel
    D.box((-1.02,-.05,z0+.20),(.68,1.35,.05),'Riffel',.01); seat(D,-1.02,-.28,z0+.36); D.box((-1.02,.28,z0+.62),(.50,.22,.52),'Dunkelgrau',.04,rot=('X',-.25),seg=2); D.box((-1.02,.24,z0+.90),(.44,.05,.26),'Schwarz',.02,rot=('X',-.45)); D.box((-1.02,.222,z0+.91),(.34,.012,.18),'Spiegel',.0,rot=('X',-.45))
    for x in(-.14,.14): D.tube((-1.02+x,.16,z0+.86),(-1.02+x,.10,z0+1.0),.014,'Schwarz',6)
    for x in(-1.34,-.70): D.tube((x,-.62,z0+.22),(x,-.62,z0+1.30),.018,'Alu',7)
    D.tube((-1.34,-.62,z0+1.30),(-.70,-.62,z0+1.30),.018,'Alu',7); D.tube((-1.34,-.62,z0+.75),(-1.34,.55,z0+.75),.018,'Leuchtgelb',7); D.tube((-1.34,.55,z0+.22),(-1.34,.55,z0+.75),.018,'Alu',7)
    D.box((1.0,-.12,z0+.46),(.46,.98,.62),'Lack',.04,seg=2); D.box((1.235,-.12,z0+.46),(.012,.74,.42),'Rollladen'); D.box((1.0,-.12,z0+.80),(.36,.5,.07),'Dunkelgrau',.02); D.box((0,-.66,z0+.38),(1.0,.22,.46),'Dunkelgrau',.04,seg=2); D.join()
    LL=L-1.5; truss('Leiter',1.00,LL,.40); truss('Leiterteil1',.86,LL,.34); truss('Leiterteil2',.73,LL,.285); truss('Leiterteil3',.60,LL,.235)
    K=Mesh('Korb'); w,d,h=1.62,.92,1.06; y0=.12; z0=-.44    # Ursprung = Leiterspitze, der Korb hängt davor
    K.box((0,d/2+y0,z0),(w,d,.05),'Riffel',.01); K.box((0,d/2+y0,z0-.05),(w-.1,d-.1,.05),'Stahl')
    for z in(z0+.36,z0+.70,z0+h):
        for y in(y0,y0+d): K.tube((-w/2+.05,y,z),(w/2-.05,y,z),.021,'Alu' if z<z0+1 else 'Leuchtgelb',8)
        for s in(-1,1): K.tube((s*w/2,y0+.05,z),(s*w/2,y0+d-.05,z),.021,'Alu' if z<z0+1 else 'Leuchtgelb',8); K.tube((s*w/2,y0+.05,z),(s*(w/2-.05),y0,z),.021,'Alu',6); K.tube((s*w/2,y0+d-.05,z),(s*(w/2-.05),y0+d,z),.021,'Alu',6)
    for s in(-1,1):
        for y in(y0,y0+d): K.tube((s*(w/2-.05),y,z0),(s*(w/2-.05),y,z0+h),.022,'Alu',8)
        K.box((s*(w/2+.012),y0+d/2,z0+.20),(.018,d-.12,.34),'Lack',.004)
        for k in range(4): K.box((s*(w/2+.023),y0+.16+k*.2,z0+.20),(.004,.09,.10),'Leuchtgelb')
        K.box((s*.58,y0+d+.07,z0+h-.02),(.24,.10,.17),'Dunkelgrau',.02); K.box((s*.58,y0+d+.123,z0+h-.02),(.20,.008,.13),'Scheinwerfer')
    K.box((0,y0+d+.015,z0+.20),(w-.12,.020,.36),'Lack',.004); K.text('FEUERWEHR',(0,y0+d+.027,z0+.21),.155,'Weiss','+y',1.22)
    for s in(-1,1): K.box((s*.73,y0+d+.027,z0+.20),(.05,.004,.36),'Leuchtgelb')
    K.box((.0,y0+.12,z0+.82),(.40,.14,.24),'Dunkelgrau',.03,seg=2); K.lathe((.0,y0+d-.02,z0+h),'z',[(.05,0),(.05,.10),(.035,.12),(.0005,.13)],'Lack',12); K.tube((0,y0+d-.10,z0+h+.13),(0,y0+d+.34,z0+h+.20),.036,'Lack',10); K.lathe((0,y0+d+.34,z0+h+.20),'y',[(.036,0),(.055,.09),(.045,.12),(.0005,.1)],'Schwarz',12)
    K.box((0,.06,-.12),(.62,.16,.34),'Stahl',.02); K.join()
    S=Mesh('Stuetzen')
    for y in(.55,-(f-.55)):
        S.box((0,y,.50),(W+1.5,.17,.16),'Stahl',.015)
        for s in(-1,1):
            X=s*(W/2+.68); S.box((X,y,.50),(.20,.24,.24),'Lack',.02); S.tube((X,y,.10),(X,y,.60),.055,'Chrom',14); S.tube((X,y,.38),(X,y,.86),.082,'Dunkelgrau',14); S.box((X,y,.05),(.50,.50,.06),'Schwarz',.02); S.lathe((X,y,.08),'z',[(.17,0),(.15,.05),(.07,.08),(.0005,.08)],'Stahl',18)
            for k in range(4): S.box((s*(W/2+.16+k*.12),y,.50),(.06,.176,.166),'Leuchtrot' if k%2 else 'Leuchtgelb')
    S.join(); finish(name,f'{out}/{name}.glb',out,('RadVorn','RadHinten','Drehkranz','Leiter','Leiterteil1','Leiterteil2','Leiterteil3','Korb','Stuetzen'))

if __name__=='__main__': ladder('dlk',sys.argv[1])
