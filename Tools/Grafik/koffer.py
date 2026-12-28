"""Teile für Kofferaufbauten von Einsatzfahrzeugen: Rahmen, Rollläden, Hülle, Heckleuchten, Dachbeladung, Räder."""
from lkw import *

def chassis(M,W,L,ax,rx,front_end):
    for s in(-1,1):
        M.box((s*.40,(front_end-L/2+.2)/2,.80),(.08,front_end+L/2-.2,.24),'Unterboden'); M.box((s*.40,ax,.62),(.09,1.5,.05),'Unterboden'); M.box((s*.40,rx,.62),(.09,1.5,.06),'Unterboden')
    for y in(ax,rx): M.tube((-W/2+.35,y,WR),(W/2-.35,y,WR),.075,'Unterboden',10)
    M.lathe((0,rx,WR),'x',[(.0005,-.24),(.17,-.17),(.21,0),(.17,.17),(.0005,.24)],'Unterboden',14); M.tube((0,rx,WR),(0,ax-.4,.72),.05,'Unterboden',8)
    for s in(-1,1):    # Schmutzfänger hinten
        M.box((s*(W/2-.36),rx-.70,.44),(.58,.02,.42),'Gummi')

def shutter(M,s,W,ya,yb,z0,z1,depth=.05):
    """Rollladen in seiner Nische, mit Führungsschienen, Griffstange und Schloss."""
    x=s*(W/2-depth); n=int(round((z1-z0-.07)/.040)); zs=np.linspace(z0+.07,z1,n+1); v=[]
    for a,b in zip(zs[:-1],zs[1:]):
        d=b-a
        for z,o in((a,.001),(a+.12*d,.006),(a+.88*d,.006),(b,.001)): v+=[(x+s*o,ya,z),(x+s*o,yb,z)]
    k=len(v)//2; M.raw(v,[(2*i,2*i+1,2*i+3,2*i+2)[::1 if s<0 else -1] for i in range(k-1)],'Rollladen')
    M.box((x+s*.004,(ya+yb)/2,z0+.035),(.030,ya-yb,.07),'Dunkelgrau',.006)
    for y in(ya-.018,yb+.018): M.box((x+s*.022,y,(z0+z1)/2),(.045,.036,z1-z0),'Alu',.004)
    for y in(ya-.14,(ya+yb)/2,yb+.14): M.box((x+s*.034,y,z0+.035),(.05,.07,.055),'Schwarz',.010)
    M.tube((x+s*.048,ya-.08,z0+.035),(x+s*.048,yb+.08,z0+.035),.014,'Schwarz',8)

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

def wheels(W,ax,rx):
    a=wheel('RadVorn',False); a.location=(W/2-.165,ax,WR); b=wheel('RadHinten',True); b.location=(W/2-.165,rx,WR)
