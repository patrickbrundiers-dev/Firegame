from body import *
def finger(side,curl,thumb):
    s={}
    lat=J[f'finger2-1.{side}____head']-J[f'finger5-1.{side}____head']; lat/=np.linalg.norm(lat)
    d=J[f'finger3-1.{side}____tail']-J[f'finger3-1.{side}____head']; d/=np.linalg.norm(d)
    nrm=np.cross(lat,d); th=J[f'finger1-2.{side}____head']-J[f'finger3-1.{side}____head']
    # palm side: fingers already flex slightly: second phalanx direction bends to palm
    d2=J[f'finger3-3.{side}____tail']-J[f'finger3-3.{side}____head']; d2/=np.linalg.norm(d2)
    sg=np.sign(np.dot(np.cross(d,d2),lat)) or 1
    for f in range(2,6):
        for k,c in enumerate(curl): s[f'finger{f}-{k+1}.{side}']=[(lat*sg,c)]
    td=J[f'finger1-2.{side}____head']-J[f'finger1-2.{side}____tail']
    for k,c in enumerate(thumb): s[f'finger1-{k+1}.{side}']=[(lat*sg,c)]
    return s
def pose(t):
    p={'upperarm01.L':[((0,0,1),-25*t),((1,0,0),4*t)],
       'lowerarm01.L':[((1,0,0),24*t),((0,0,1),-10*t)],
       'upperarm01.R':[((0,0,1),23*t),((1,0,0),14*t)],
       'lowerarm01.R':[((1,0,0),-14*t),((0,1,0),18*t)],
       'neck02':[((0,1,0),5*t)],'head':[((0,1,0),9*t),((1,0,0),1*t)],
       'upperleg01.R':[((0,1,0),-9*t),((0,0,1),4*t)],'foot.R':[((0,0,1),-4*t)],'upperleg01.L':[((1,0,0),-6*t),((0,0,1),-4*t)],'lowerleg01.L':[((1,0,0),9*t)],'foot.L':[((1,0,0),-3*t),((0,0,1),4*t)],
    }
    for s,c,th in (('L',(22,28,18),(0,8,12)),('R',(48,58,35),(10,18,22))):
        for k,v in finger(s,[x*t for x in c],[x*t for x in th]).items(): p[k]=v
    return p
