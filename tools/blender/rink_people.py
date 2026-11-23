"""Movable goals and winter characters for the native Kvarnby rink."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from cab_and_rink import C,K,materials,export,box,beam,tube,cyl

def goal():
    C.reset(); p=K.Part('goal'); red=K.mat('red powder coat',0xb83335); net=K.mat('woven net',0xe2e8e4)
    for x in (-.90,.90):
        for a,b in [((x,.04,0),(x,1.22,0)),((x,.04,0),(x,.04,-.70)),((x,.04,-.70),(x,.93,-.70)),((x,1.22,0),(x,.93,-.70))]: p.add(red,tube([a,b],.028,seg=12))
    p.add(red,tube([(-.9,1.22,0),(.9,1.22,0)],.029,seg=12))
    p.add(red,tube([(-.9,.04,-.70),(.9,.04,-.70)],.024,seg=12))
    for i in range(16):
        x=-.89+i*.118; p.add(net,tube([(x,1.21,0),(x,.93,-.70),(x,.04,-.70)],.007,seg=5,samples=1))
    for i in range(9):
        y=.07+i*.103; p.add(net,tube([(-.9,y,-.70),(.9,y,-.70)],.007,seg=5,samples=1))
    export('rink_goal',[p])

def person():
    C.reset(); p=K.Part('winter_person'); coat=K.mat('blue insulated coat',0x346a82); dark=K.mat('charcoal trousers',0x242833); skin=K.mat('face',0xc99276); cap=K.mat('ochre hat',0xdca94e); steel=materials()['silver']
    p.add(coat,box(.42,.50,.25,(0,1.16,0),r=.105,seg=5)); p.add(skin,cyl(.096,.17,(0,1.49,.016),seg=24,bevel=.035)); p.add(cap,cyl(.105,.10,(0,1.58,.009),seg=24,bevel=.031))
    p.add(cap,box(.30,.037,.24,(0,1.37,.022),r=.012))
    for s in (-1,1):
        p.add(coat,tube([(s*.16,1.32,0),(s*.25,1.12,.015),(s*.24,1.00,.08)],.061,seg=10)); p.add(dark,box(.10,.12,.10,(s*.24,.97,.08),r=.036))
        p.add(dark,tube([(s*.093,.93,0),(s*.15,.51,.062),(s*.17,.16,-.036)],.078,seg=12))
        p.add(dark,box(.135,.114,.25,(s*.17,.10,.026),r=.036)); p.add(steel,box(.024,.036,.25,(s*.17,.023,.019),r=.007))
    export('winter_person',[p])

def soft_shape(x,y,z,rx,ry,rz):
    import bmesh
    bm=bmesh.new()
    bmesh.ops.create_uvsphere(bm,u_segments=14,v_segments=8,radius=1)
    for v in bm.verts:
        u,d,w=v.co
        v.co=K.G(x+u*rx,y+w*ry,z+d*rz)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    return bm

def walker(resident=False):
    C.reset(); name='winter_resident' if resident else 'winter_walker'; p=K.Part(name); coat=K.mat('blue insulated coat',0x346a82); dark=K.mat('charcoal trousers',0x242833); boot=K.mat('rubber boots',0x151920); skin=K.mat('face',0xc99276); cap=K.mat('ochre hat',0xdca94e)
    torso=K.Part('work_torso',(0,.92,0),p) if resident else p
    if resident:
        torso.add(coat,soft_shape(0,1.14,0,.243,.297,.161))
        torso.add(skin,soft_shape(0,1.472,.017,.087,.113,.084))
        torso.add(cap,soft_shape(0,1.564,.008,.099,.083,.094))
    else:
        torso.add(coat,box(.42,.50,.25,(0,1.16,0),r=.105,seg=5)); torso.add(skin,cyl(.096,.17,(0,1.49,.016),seg=24,bevel=.035)); torso.add(cap,cyl(.105,.10,(0,1.58,.009),seg=24,bevel=.031))
        torso.add(cap,box(.30,.037,.24,(0,1.37,.022),r=.012))
    parts=[p,torso] if resident else [p]
    if resident:
        torso.add(coat,soft_shape(0,.965,-.008,.203,.13,.137))
        torso.add(dark,tube([(0,.986,.14),(0,1.19,.163),(0,1.365,.111)],.007,seg=6))
        torso.add(cap,soft_shape(0,1.37,.019,.122,.042,.106))
        torso.add(cap,soft_shape(0,1.535,.012,.100,.033,.095))
        torso.add(skin,soft_shape(0,1.466,.098,.019,.025,.018))
        for x in (-.032,.032): torso.add(dark,box(.013,.012,.006,(x,1.503,.108),r=.002))
    for i,s in enumerate((-1,1)):
        x=s*.102
        leg=K.Part(f'walk_leg_{i}',(x,.94,0),p); knee=K.Part(f'walk_knee_{i}',(x,.50,.015),leg)
        if resident:
            leg.add(dark,soft_shape(x,.728,.012,.088,.258,.095))
            knee.add(dark,soft_shape(x,.355,.006,.073,.214,.077))
            knee.add(boot,soft_shape(x,.083,.041,.077,.092,.142))
        else:
            leg.add(dark,tube([(x,.94,0),(x,.51,.015)],.077,seg=10))
            knee.add(dark,tube([(x,.51,.015),(x,.17,0)],.062,seg=10))
            knee.add(boot,box(.143,.155,.26,(x,.077,.043),r=.04))
        arm=K.Part(f'walk_arm_{i}',(s*.17,1.33,0),torso)
        if resident:
            elbow=K.Part(f'work_forearm_{i}',(s*.17,1.09,0),arm)
            arm.add(coat,soft_shape(s*.17,1.223,0,.087,.153,.082))
            elbow.add(coat,soft_shape(s*.17,.997,0,.066,.135,.064))
            elbow.add(boot,soft_shape(s*.17,.87,0,.048,.053,.044))
            parts.append(elbow)
        else:
            arm.add(coat,tube([(s*.17,1.33,0),(s*.25,1.12,0),(s*.24,1.00,.08)],.061,seg=10))
            arm.add(boot,box(.10,.12,.10,(s*.24,.97,.08),r=.036))
        parts.extend([leg,knee,arm])
    export(name,parts)

def pump():
    C.reset(); p=K.Part('fuel_pump'); m=materials(); shell=K.mat('cream pump enamel',0xd9cfb6); red=K.mat('vermillion stripe',0xa73825)
    p.add(m['graphite'],box(.55,.12,.52,(0,.06,0),r=.033)); p.add(shell,box(.43,1.17,.36,(0,.69,0),r=.068,seg=4)); p.add(red,box(.44,.11,.37,(0,1.18,0),r=.027)); p.add(m['dark'],box(.31,.21,.03,(0,1.025,.18),r=.02)); p.add(m['silver'],box(.23,.075,.018,(0,1.065,.203),r=.012))
    p.add(m['dark'],tube([(.18,.85,.14),(.29,.22,.19),(.38,.27,.20),(.36,.82,.19),(.23,.96,.20)],.014,seg=10)); p.add(m['dark'],box(.067,.15,.07,(.24,.91,.20),r=.019))
    export('service_pump',[p])

def shovel():
    C.reset(); m=materials(); p=K.Part('resident_shovel')
    p.add(m['silver'],cyl(.014,.89,(0,-.43,.02),seg=12))
    p.add(m['graphite'],box(.21,.035,.27,(0,-.89,.09),r=.016))
    p.add(m['dark'],tube([(-.06,-.04,.02),(-.06,.06,.02),(.06,.06,.02),(.06,-.04,.02)],.012,seg=10))
    export('resident_shovel',[p])

if __name__=='__main__': goal(); person(); walker(); pump(); walker(True); shovel()
