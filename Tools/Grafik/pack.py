import gzip,json,struct,numpy as np
import os
A=os.environ.get('ARA3D_ASSETS','ara3d-data/package/assets/')
def load(f):
    b=gzip.open(A+f).read(); n=struct.unpack('<I',b[4:8])[0]; h=json.loads(b[8:8+n]); base=8+n
    T=dict(Float32Array='<f4',Uint32Array='<u4',Uint16Array='<u2',Int16Array='<i2',Uint8Array='u1')
    out={}
    for a in h['arrays']:
        out[a['name']]=np.frombuffer(b,T[a['type']],a['length'],base+a['offset'])
    return h['meta'],out,h['arrays'],(len(b),base)
