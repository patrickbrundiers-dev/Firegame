"""Eigene Entwürfe für HLF 20, LF 10, Drehleiter und die Reserve (TLF 4000, RW, GW-Atemschutz), ohne Vorbild eines Herstellers. Aufruf: python fahrzeuge.py <Ausgabe> [Name ...]"""
import os,sys; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from lkw import *
OUT=sys.argv[1]

def chassis(M,W,L,ax,rx,front_end):
    for s in(-1,1):
        M.box((s*.40,(front_end-L/2+.2)/2,.80),(.08,front_end+L/2-.2,.24),'Unterboden'); M.box((s*.40,ax,.62),(.09,1.5,.05),'Unterboden'); M.box((s*.40,rx,.62),(.09,1.5,.06),'Unterboden')
    for y in(ax,rx): M.tube((-W/2+.35,y,WR),(W/2-.35,y,WR),.075,'Unterboden',10)
    M.lathe((0,rx,WR),'x',[(.0005,-.24),(.17,-.17),(.21,0),(.17,.17),(.0005,.24)],'Unterboden',14); M.tube((0,rx,WR),(0,ax-.4,.72),.05,'Unterboden',8)
    for s in(-1,1):    # Schmutzfänger hinten
        M.box((s*(W/2-.36),rx-.70,.44),(.58,.02,.42),'Gummi')

def shutter(M,s,W,ya,yb,z0,z1,depth=.05):
    """Rollladen in seiner Nische, mit Führungsschienen, Griffstange und Schloss."""
    x=s*(W/2-depth); n=int(round((z1-z0-.10)/.062)); zs=np.linspace(z0+.10,z1,n+1); v=[]
    for a,b in zip(zs[:-1],zs[1:]):
        d=b-a
        for z,o in((a,-.007),(a+.10*d,.004),(a+.35*d,.011),(a+.65*d,.011),(a+.90*d,.004),(b,-.007)): v+=[(x+s*o,ya,z),(x+s*o,yb,z)]
    k=len(v)//2; M.raw(v,[(2*i,2*i+1,2*i+3,2*i+2)[::1 if s<0 else -1] for i in range(k-1)],'Rollladen')
    M.box((x+s*.004,(ya+yb)/2,z0+.05),(.030,ya-yb,.10),'Alu',.006)
    for y in(ya-.018,yb+.018): M.box((x+s*.022,y,(z0+z1)/2),(.045,.036,z1-z0),'Alu',.004)
    M.tube((x+s*.048,ya-.10,z0+.055),(x+s*.048,yb+.10,z0+.055),.013,'Schwarz',8); M.box((x+s*.024,(ya+yb)/2,z0+.055),(.03,.09,.05),'Schwarz',.008)

def shell(M,W,ya,r,roof,rx,floor,niches,skirt=.52,arch=.66):
    """Aufbau als Körper mit gerundeten Kanten, Radausschnitt und Nischen."""
    a0=np.arcsin((skirt-WR)/arch); t=np.linspace(a0,np.pi-a0,22); prof=[(ya,skirt),(ya,roof),(r,roof),(r,skirt+.10)]+([(r+.45,skirt)] if rx-arch-r>.6 else [])+[(rx-arch*np.cos(k),WR+arch*np.sin(k)) for k in t]
    o=M.prism(prof,-W/2,W/2,'Lack',.035,3); M.o.remove(o)
    for c,size in niches: q=M.box(c,size,'Alu'); M.o.remove(q); boolean(o,q,'DIFFERENCE')
    M.o.append(o)
    for s in(-1,1): arch_trim(M,s,W/2,rx,arch,skirt,.045)
    # Aluminiumprofile an den senkrechten Kanten
    return o

def rear_lights(M,W,r,z):
    for s in(-1,1):
        M.box((s*(W/2-.20),r-.030,z),(.36,.05,.15),'Schwarz',.012)
        for k,m in enumerate(('Blinker','Ruecklicht','Ruecklicht')): M.lathe((s*(W/2-.085-k*.112),r-.055,z),'y',[(.048,.0),(.046,-.010),(.0005,-.016)],m,18)
        M.box((s*.62,r-.02,z),(.12,.02,.10),'Leuchtrot',.0)
    M.box((0,r-.06,z-.21),(W-.16,.12,.13),'Dunkelgrau',.02); M.box((0,r-.05,z),(.54,.015,.115),'Schwarz',.004); M.box((0,r-.060,z),(.52,.006,.105),'Weiss'); M.box((-.238,r-.0635,z),(.045,.002,.10),'Plakette'); M.text('FC  112',(.02,r-.0645,z),.070,'Schwarz','-y',.36)
    M.lathe((0,r-.12,z-.21),'z',[(.05,-.06),(.05,.06),(.0005,.06)],'Stahl',12)

def reel(M,x,y,r):
    """Fahrbare Haspel mit aufgewickeltem Schlauch am Heck."""
    z=1.02; R=.40; w=.62
    for s in(-1,1):
        t=np.linspace(0,2*np.pi,25)
        for p,q in zip(t[:-1],t[1:]): M.tube((x+s*w/2,y+R*np.cos(p),z+R*np.sin(p)),(x+s*w/2,y+R*np.cos(q),z+R*np.sin(q)),.016,'Alu',5)
        for k in range(3): c,q=np.cos(k*np.pi/3),np.sin(k*np.pi/3); M.tube((x+s*w/2,y-R*c,z-R*q),(x+s*w/2,y+R*c,z+R*q),.012,'Alu',5)
        M.lathe((x+s*(w/2+.055),y,.62+.0),'x',[(.0005,-.03),(.17,-.03),(.19,0),(.17,.03),(.0005,.03)],'Gummi',18)
    for i in range(6): X=x-w/2+.055+i*.102; M.lathe((X,y,z),'x',[(.12,-.05),(.29,-.046),(.325,-.02),(.325,.02),(.29,.046),(.12,.05)],'Schlauch',22)
    M.tube((x-w/2-.04,y,z),(x+w/2+.04,y,z),.03,'Stahl',8)
    for s in(-1,1): M.tube((x+s*.24,y-.10,z-.36),(x+s*.24,y-.38,z+.30),.017,'Lack',6)
    M.tube((x-.24,y-.38,z+.30),(x+.24,y-.38,z+.30),.017,'Schwarz',6); M.box((x,(y+r)/2+.02,.62),(.5,r-y,.05),'Stahl')

def treads(M,x0,x1,y0,y1,z):
    """Riffelblech, angedeutet durch feine Querrippen."""
    M.box(((x0+x1)/2,(y0+y1)/2,z),(x1-x0,abs(y1-y0),.02),'Riffel')
    for y in np.arange(min(y0,y1)+.12,max(y0,y1)-.05,.24): M.box(((x0+x1)/2,y,z+.012),(x1-x0-.08,.03,.008),'Alu')

def roof_ladder(M,x,y0,y1,z,w=.36):
    for lay in(0,1):
        zz=z+lay*.10
        for s in(-1,1): M.box((x+s*w/2,(y0+y1)/2,zz),(.032,y1-y0,.066),'Alu',.006)
        for y in np.arange(y0+.14,y1,.28): M.tube((x-w/2,y,zz),(x+w/2,y,zz),.015,'Alu',6)
    for y in(y0+.5,y1-.5): M.box((x,y,z-.05),(w+.16,.05,.05),'Schwarz'); M.box((x,y,z+.16),(w+.10,.04,.02),'Schwarz')

def engine(name,L,W,rear,crew_back,roof,edges,top,call,reels,crew=True,label=None,ladders=True,monitor=True):
    """label: Beschriftung der glatten Wand als (Text, Abstand von vorn, Höhe über der Straße, Breite)."""
    reset(); standard(); M=Mesh('Aufbau'); f=L/2; ax=f-1.40; rx=-f+rear; yb=f-crew_back; C,doors=cabin(M,L,W,yb,top,ax,crew,call)
    ya=yb-.07; r=-f+(.72 if reels else .10); z1=roof-.34; N=[]; sh=[]
    for i,(a,b) in enumerate(edges):
        a,b=ya-a,(ya-b if b else r+.13); zl=.66 if (b>rx+.62 or a<rx-.62) else 1.26; sh.append((a,b,zl))
        for s in(-1,1): N.append(((s*W/2,(a+b)/2,(zl+z1)/2),(.12,a-b,z1-zl)))
    hw=W/2-.40; N.append(((0,r,(1.0+z1)/2),(2*hw,.12,z1-1.0))); shell(M,W,ya,r,roof,rx,.6,N)
    M.box((0,(ya+yb)/2,1.75),(W-.34,.12,1.9),'Schwarz')
    for s in(-1,1):
        for a,b,zl in sh:
            shutter(M,s,W,a-.004,b+.004,zl,z1)
            e=s*(W/2+.004)
            for y in(a+.018,b-.018): M.box((e,y,(zl+z1)/2),(.012,.036,z1-zl+.07),'Alu',.003)
            for z in(zl-.018,z1+.018): M.box((e,(a+b)/2,z),(.012,a-b+.07,.036),'Alu',.003)
        # Konturstreifen, Schrift, Umfeldbeleuchtung
        M.box((s*(W/2+.002),(ya+r)/2,roof-.255),(.005,ya-r-.10,.045),'Leuchtgelb'); M.text('FEUERWEHR',(s*(W/2+.004),(ya+r)/2,roof-.135),.135,'Weiss','+x' if s>0 else '-x',1.85)
        for y in np.linspace(ya-.45,r+.45,3): M.box((s*(W/2+.012),y,roof-.035),(.035,.34,.045),'Scheinwerfer',.008)
        if label: M.text(label[0],(s*(W/2+.004),ya-label[1],label[2]),label[3]*.17,'Weiss','+x' if s>0 else '-x',label[3])
        M.box((s*(W/2+.002),(rx-.72+r+.1)/2,.60),(.005,max(.05,rx-.72-r-.15),.05),'Leuchtgelb')
        for y in np.linspace(ya-.25,r+.25,3):
            if abs(y-rx)>.8: M.box((s*(W/2+.006),y,.59),(.014,.12,.045),'Blinker',.004)
        well(M,rx,.655,W/2)
        # Trittklappe unter dem ersten Geräteraum, Dachkante
        M.box((s*(W/2-.02),(ya+r)/2,roof+.035),(.05,ya-r-.06,.07),'Alu',.012)
        for y in np.linspace(ya-.2,r+.2,5): M.tube((s*(W/2-.05),y,roof+.05),(s*(W/2-.05),y,roof+.19),.013,'Alu',6)
        M.tube((s*(W/2-.05),ya-.2,roof+.19),(s*(W/2-.05),r+.2,roof+.19),.016,'Alu',7)
    # Heck
    n=int((z1-1.10)/.062); v=[]
    for a,b in zip(np.linspace(1.10,z1,n+1)[:-1],np.linspace(1.10,z1,n+1)[1:]):
        d=b-a
        for z,o in((a,.007),(a+.35*d,-.011),(a+.65*d,-.011),(b,.007)): v+=[(-hw,r+.05+o,z),(hw,r+.05+o,z)]
    M.raw(v,[(2*i,2*i+1,2*i+3,2*i+2) for i in range(len(v)//2-1)],'Rollladen'); M.box((0,r+.04,1.05),(2*hw,.03,.10),'Alu',.005); M.tube((-hw+.2,r-.01,1.06),(hw-.2,r-.01,1.06),.013,'Schwarz',8)
    for s in(-1,1): M.box((s*(hw+.018),r-.004,(1+z1)/2),(.036,.012,z1-.93),'Alu',.003); chevrons(M,s*(W/2-.205),r-.004,1.02,z1+.02,.30,s)
    M.box((0,r-.004,z1+.018),(2*hw,.012,.036),'Alu',.003); M.text('FEUERWEHR',(0,r-.006,roof-.14),.14,'Weiss','-y',1.5); rear_lights(M,W,r,.80)
    if not reels: M.box((.0,r-.05,.42),(W-.5,.24,.03),'Riffel')
    x=hw-.02    # Aufstiegsleiter zum Dach
    if not reels:
        for s in(0,.34): M.tube((x-s,r-.13,1.0),(x-s,r-.13,roof+.25),.018,'Alu',7); M.tube((x-s,r-.13,roof+.25),(x-s,r+.25,roof+.25),.018,'Alu',7); M.tube((x-s,r-.13,1.05),(x-s,r,1.05),.014,'Alu',6)
        for z in np.arange(1.1,roof,.28): M.tube((x-.34,r-.13,z),(x,r-.13,z),.014,'Alu',6)
    else:
        for s in(-1,1): reel(M,s*.56,-f+.45,r)
    # Dach: Riffelblech, Steckleiter, Schiebleiter, Kasten, Lichtmast, Werfer, Saugschläuche
    treads(M,-W/2+.09,W/2-.09,r+.06,ya-.06,roof+.006)
    if ladders: roof_ladder(M,.78,r+.12,ya-.20,roof+.12)
    M.box((-.74,(ya+r)/2-.25,roof+.19),(.62,(ya-r)*.55,.32),'Alu',.02,seg=2); M.box((-.74,(ya+r)/2-.25,roof+.355),(.64,(ya-r)*.55+.02,.02),'Riffel',.004)
    for k in(-1,1): M.box((-.74+.32,(ya+r)/2-.25+k*(ya-r)*.17,roof+.27),(.02,.10,.06),'Schwarz')
    for k in(0,1) if monitor else(): M.tube((.10+k*.14,r+.35,roof+.08),(.10+k*.14,r+1.95,roof+.08),.058,'Schwarz',12); M.lathe((.10+k*.14,r+1.95,roof+.08),'y',[(.07,0),(.07,.09),(.05,.09)],'Alu',12)
    y=ya-.42
    if monitor: M.box((.12,y,roof+.06),(.40,.40,.10),'Stahl',.02); M.lathe((.12,y,roof+.10),'z',[(.09,0),(.09,.10),(.055,.12),(.055,.26),(.0005,.27)],'Lack',14); M.tube((.12,y-.12,roof+.34),(.12,y+.32,roof+.42),.040,'Lack',10); M.lathe((.12,y+.32,roof+.42),'y',[(.040,0),(.060,.10),(.050,.13),(.0005,.10)],'Schwarz',12)
    y=ya-.13; M.box((-.35,y,roof+.07),(1.15,.16,.10),'Dunkelgrau',.02); M.tube((-.80,y,roof+.12),(-.80,y,roof+.24),.035,'Alu',8)
    for k in range(4): M.box((-.78+k*.27,y,roof+.21),(.23,.13,.16),'Dunkelgrau',.015); M.box((-.78+k*.27,y+.068,roof+.21),(.20,.008,.13),'Scheinwerfer')
    horns(M,C.f-1.50,C.top,-.55); M.box((.62,C.f-1.75,C.top+.05),(.55,.65,.12),'Weiss',.04,seg=2)
    for x in(-.15,.15): M.tube((x,yb+.35,C.top-.01),(x,yb+.30,C.top+.62),.006,'Schwarz',5); M.lathe((x,yb+.35,C.top-.01),'z',[(.03,0),(.02,.05),(.0005,.05)],'Schwarz',8)
    roof_lights(M,C,W,r+.16,roof+.13); chassis(M,W,L,ax,rx,f-.5); M.join(); wheels(W,ax,rx)
    for d in doors: part(d,d.hinge)
    finish(name,f'{OUT}/{name}.glb',OUT,('RadVorn','RadHinten'))

def wheels(W,ax,rx):
    a=wheel('RadVorn',False); a.location=(W/2-.165,ax,WR); b=wheel('RadHinten',True); b.location=(W/2-.165,rx,WR)

def truss(name,w,LL,h,m='Weiss'):
    """Leiterteil mit Untergurt, Obergurt, Fachwerk und Sprossen."""
    T=Mesh(name); n=max(1,int(LL/.62)); st=LL/n
    for s in(-1,1):
        x=s*w/2; T.box((x,LL/2,0),(.050,LL,.075),m,.008); T.box((x,LL/2,h),(.036,LL,.042),m,.006)
        for i in range(n): y=st*i; T.tube((x,y+.01,.02),(x,y+st/2,h),.0125,m,5); T.tube((x,y+st/2,h),(x,y+st-.01,.02),.0125,m,5)
    for y in np.arange(.2,LL,.30): T.box((0,y,.015),(w,.030,.024),'Alu')
    T.join()

def ladder(name,L,W,call):
    reset(); standard(); M=Mesh('Aufbau'); f=L/2; ax=f-1.40; rx=-f+2.55; yb=f-1.95; top=2.46; C,doors=cabin(M,L,W,yb,top,ax,False,call); r=-f+.08; ya=yb-.08; deck=1.38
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
    horns(M,C.f-1.52,C.top,-.55); roof_lights(M,C,W,r+.18,deck+.09); chassis(M,W,L,ax,rx,f-.5); M.join(); wheels(W,ax,rx)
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
    S.join(); finish(name,f'{OUT}/{name}.glb',OUT,('RadVorn','RadHinten','Drehkranz','Leiter','Leiterteil1','Leiterteil2','Leiterteil3','Korb','Stuetzen'))
JOBS={'hlf20':lambda:engine('hlf20',8.5,2.5,2.55,2.95,3.10,[(.12,1.42),(1.55,2.72),(2.85,None)],2.78,'46-1',True),
      'lf10':lambda:engine('lf10',7.5,2.5,2.05,2.95,2.98,[(.12,1.62),(1.75,None)],2.72,'43-1',False),
      'tlf':lambda:engine('tlf',8.0,2.5,2.35,1.95,2.95,[(.12,1.35),(4.55,None)],2.70,'24-1',False,False,('4000 LITER',2.35,1.75,1.9),False),
      'rw':lambda:engine('rw',8.2,2.5,2.45,1.95,3.15,[(.12,1.50),(1.63,2.85),(2.98,4.45),(4.58,None)],2.72,'52-1',False,False,monitor=False),
      'gw':lambda:engine('gw',7.4,2.5,2.20,1.95,3.10,[(.12,1.15),(4.05,None)],2.70,'56-1',False,False,('ATEMSCHUTZ',2.55,1.95,2.3),False,False),
      'dlk':lambda:ladder('dlk',10.0,2.5,'33-1')}
for n in sys.argv[2:] or JOBS: JOBS[n]()
