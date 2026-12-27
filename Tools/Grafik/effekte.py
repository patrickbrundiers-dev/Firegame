"""Texturen für Rauch, Flammen und Fenster-Ruß. Aufruf: python effekte.py <Ausgabe>"""
import sys,numpy as np
from PIL import Image
N=256; y,x=np.mgrid[0:N,0:N]/(N-1)*2-1; OUT=sys.argv[1]
def noise(seed,o=5,k0=3):
    r=np.random.default_rng(seed); a=0; amp=1; t=0
    for i in range(o):
        k=k0*2**i; g=r.random((k+2,k+2)); u=np.linspace(0,k,N); j=u.astype(int); f=u-j; f=f*f*(3-2*f); A=g[j][:,j]*(1-f)+g[j][:,j+1]*f; B=g[j+1][:,j]*(1-f)+g[j+1][:,j+1]*f; a=a+amp*(A*(1-f[:,None])+B*f[:,None]); t+=amp; amp*=.55
    return a/t
ss=lambda a,b,v:(lambda t:t*t*(3-2*t))(np.clip((v-a)/(b-a),0,1))
def save(n,rgb,a): Image.fromarray((np.dstack([np.clip(rgb,0,1)]*3+[np.clip(a,0,1)])*255).astype('u1')).save(f'{OUT}/{n}.png')
r=np.hypot(x,y); n=noise(3); q=noise(9,4,4); a=ss(1,.15,r+(n-.5)*.9)*ss(1,.82,r); save('rauch',.62+.55*(q-.5)+.22*(-y)*.8,a*.85)
w=noise(5,4,3); xx=x+(w-.5)*.55*(1-y)/1.4; prof=np.clip(.62*np.sqrt(np.clip((1-(-y))/2,0,1))*1.05,.01,1); body=ss(1,.25,np.abs(xx)/prof)*ss(1,.72,np.abs(y)); m=noise(8,5,4); save('flamme',.75+.5*(m-.4),body*ss(.18,.55,m+.25*body))
