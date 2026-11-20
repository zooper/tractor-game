"""Generate native snow blower and passenger railcar GLBs in game coordinates."""
from pathlib import Path
import math
import sys

sys.path.insert(0, str(Path(__file__).resolve().parent))
from native_fleet import C, K, OUT, EXPORT, materials, label, lightbar, worklight, box, cyl, beam, tube


def blower():
    C.reset(); m=materials()
    orange=K.mat('burnt orange enamel',0xDB642D,rough=.35,metal=.14)
    graphite=m['graphite']; metal=m['silver']; dark=m['dark']
    glass=K.mat('cab_glass',0x658695,rough=.13,alpha=.32)
    p=K.Part('body'); a=K.Part('auger',(0,.41,1.77),p); ch=K.Part('chute',(0,.69,1.42),p)
    p.add(graphite,box(1.05,.27,2.92,(0,.59,-.035),r=.07))
    p.add(orange,box(1.18,.61,1.10,(0,1,-1.04),r=.14))
    p.add(graphite,box(.89,.34,.043,(0,.99,-1.60),r=.035))
    for i in range(7): p.add(metal,box(.77,.016,.026,(0,.865+i*.038,-1.625),r=.004))
    p.add(orange,box(1.23,.47,1.18,(0,.98,.04),r=.068))
    p.add(orange,box(1.32,.119,1.33,(0,2.30,.04),r=.055))
    p.add(graphite,box(1.25,.057,1.23,(0,2.23,.04),r=.015))
    for s in [-1,1]:
        for t in [-1,1]: p.add(graphite,beam((s*.58,1.18,t*.53),(s*.55,2.25,t*.59),.075,.085,r=.016))
        p.add(glass,box(.018,1.03,1.13,(s*.567,1.70,.035),r=.018))
        p.add(graphite,box(.32,.055,.32,(s*.68,.56,.02),r=.013))
        p.add(metal,box(.032,.062,.15,(s*.623,1.105,.22),r=.010))
        p.add(m['red'],box(.15,.089,.042,(s*.45,.77,-1.605),r=.012))
        p.add(graphite,tube([(s*.57,2.04,.50),(s*.78,2.03,.60),(s*.83,1.94,.62)],.018,seg=8))
        p.add(graphite,box(.12,.22,.092,(s*.83,1.90,.62),r=.025))
        p.add(metal,box(.099,.177,.019,(s*.83,1.90,.56),r=.012))
        worklight(p,m,s*.43,2.17,.64,1,.25)
        p.add(graphite,beam((s*.31,.60,.61),(s*.31,.45,1.61),.092,.105))
        p.add(orange,cyl(.394,.055,(s*.746,.41,1.77),axis='x',seg=24,bevel=.01))
        p.add(metal,box(.067,.087,.54,(s*.79,.076,1.77),r=.015))
    for z in [-.55,.615]: p.add(glass,box(1.11,1.02,.018,(0,1.70,z),r=.022))
    p.add(graphite,box(.38,.42,.15,(0,1.41,-.27),r=.046))
    p.add(graphite,box(.39,.10,.36,(0,1.21,-.13),r=.032))
    p.add(graphite,box(.91,.09,.24,(0,1.24,.47),r=.026))
    p.add(graphite,K.torus((0,1.42,.41),((1,0,0),(0,.83,.56),(0,-.56,.83)),.113,.014,seg=20,rseg=8))
    p.add(metal,cyl(.04,.78,(-.49,1.66,-.65),bevel=.008))
    lightbar(p,m,0,2.40,.05,.70)
    label(p,m,'FJORD  150',(0,1.03,-1.616),.48,.10,-1)
    p.add(orange,K.arc_shell(.38,1.48,math.radians(175),math.radians(360),.033,(0,.41,1.77),seg=24))
    p.add(orange,cyl(.25,.34,(0,.49,1.42),axis='z',seg=20,bevel=.025))
    p.add(metal,box(1.52,.06,.17,(0,.064,1.97),r=.016))
    p.add(graphite,box(1.45,.058,.065,(0,.755,1.94),r=.01))
    for s in [-1,1]: p.add(m['gold'],box(.23,.039,.022,(s*.59,.755,1.983),r=.006))
    a.add(metal,cyl(.095,1.42,(0,.41,1.77),axis='x',seg=20))
    # Mirrored, overlapping auger flights feeding the centre impeller.
    for sign in [-1,1]:
        for ph in [0,math.pi]:
            points=[(sign*(.025+i*.682/30),.41+.242*math.cos(ph+i*math.tau/24),1.77+.242*math.sin(ph+i*math.tau/24)) for i in range(31)]
            a.add(metal,tube(points,.049,seg=7,samples=1))
            for i in range(0,31,5):
                x,y,z=points[i]; a.add(graphite,beam((x,.41,1.77),(x,y,z),.042,.052,r=.007))
    ch.add(graphite,cyl(.168,.14,(0,.72,1.42),seg=20,bevel=.015))
    ch.add(orange,tube([(0,.76,1.42),(0,1.08,1.42),(0,1.32,1.49),(0,1.45,1.61),(0,1.48,1.72)],.116,seg=14))
    ch.add(graphite,box(.251,.169,.112,(0,1.48,1.72),r=.034))
    ch.add(dark,box(.201,.120,.021,(0,1.48,1.783),r=.022))
    parts=[p,a,ch]
    for i,z in enumerate([.78,-.88]):
        for s in [-1,1]:
            pos=(s*.66,.4,z); w=K.Part(f'wheel_{i}_{s}',pos,p)
            rim,tread=K.road_tyre(.4,.30,pos,blocks=24,seg=38)
            w.add(dark,rim); w.add(dark,tread)
            rim,holes,hub=K.steel_rim(.4,.30,pos,out_sign=s,holes=6,nuts=6)
            w.add(metal,rim); w.add(graphite,holes); w.add(metal,hub); parts.append(w)
            p.add(graphite,K.arc_shell(.457,.33,.18,2.99,.032,pos,seg=18))
    for part in parts: part.build()
    EXPORT(str(OUT/'snow_blower.glb'))


def railcar(end):
    C.reset(); m=materials(); p=K.Part('railcar')
    blue=K.mat('petrol blue enamel',0x28647B,rough=.34,metal=.18)
    pearl=K.mat('snow-white coachwork',0xDFE7DF,rough=.39,metal=.11)
    pane=K.mat('opaque tinted glazing',0x283E51,rough=.20,metal=.24)
    amber=K.mat('warm cabin panes',0xC1A477,rough=.42,emit=0x74512B,emit_strength=.20)
    graphite=m['graphite']; silver=m['silver']
    p.add(graphite,box(2.43,.27,8.9,(0,.80,0),r=.087))
    p.add(blue,box(2.63,2.17,9.06,(0,1.99,0),r=.205,seg=4))
    p.add(pearl,box(2.655,1.04,8.94,(0,2.34,0),r=.14))
    p.add(silver,box(2.53,.28,8.91,(0,3.10,0),r=.12))
    p.add(graphite,box(1.24,.20,3.13,(0,3.26,.56),r=.075))
    for i in range(12): p.add(silver,box(1.05,.029,.044,(0,3.37,-.70+i*.21),r=.007))
    for s in [-1,1]:
        for z in [-3.27,-2.24,-.57,.49,1.53,2.58,3.56]:
            p.add(graphite,box(.036,.69,.84,(s*1.326,2.43,z),r=.045))
            p.add(amber if int(z*10)%4==0 else pane,box(.020,.58,.74,(s*1.349,2.47,z),r=.034))
        for z in [-1.42,4.03]:
            p.add(graphite,box(.038,1.86,.65,(s*1.322,1.99,z),r=.065))
            p.add(pearl,box(.022,1.78,.56,(s*1.347,1.99,z),r=.052))
            p.add(pane,box(.020,.64,.40,(s*1.365,2.48,z),r=.035))
            p.add(m['gold'],box(.023,.091,.108,(s*1.367,1.87,z+.15),r=.011))
        p.add(m['gold'],box(.019,.043,8.56,(s*1.315,1.76,0),r=.004))
        label(p,m,'BACKLOT  •  REGIONAL',(s*1.322,1.51,.91),1.67,.174,2*s)
    for z in [-2.86,2.86]:
        p.add(graphite,box(1.92,.33,1.32,(0,.62,z),r=.053))
        for q in [-.47,.47]:
            p.add(graphite,cyl(.336,2.05,(0,.337,z+q),axis='x',seg=22,bevel=.026))
            for s in [-1,1]: p.add(silver,cyl(.19,.026,(s*1.04,.337,z+q),axis='x',seg=14,bevel=.006))
    for s in [-1,1]:
        z=s*4.51
        if end and s==1:
            p.add(graphite,box(2.21,.89,.141,(0,2.53,z),r=.15,rot=K.rot_game(rx=-.11)))
            p.add(pane,box(1.99,.72,.036,(0,2.56,z+.086),r=.12,rot=K.rot_game(rx=-.11)))
            label(p,m,'REGIONAL',(0,3.015,z+.02),.92,.17,1)
            p.add(graphite,box(2.4,.32,.28,(0,.71,z),r=.074))
            for q in [-1,1]:
                worklight(p,m,q*.84,1.27,z+.033,1,.35)
                p.add(m['red'],box(.18,.054,.037,(q*.83,1.45,z+.083),r=.010))
        else: p.add(graphite,box(1.03,1.90,.19,(0,1.98,z),r=.092))
        p.add(graphite,box(.32,.16,.20,(0,.74,z+s*.15),r=.020))
    p.build()
    EXPORT(str(OUT/f'railcar_{"cab" if end else "centre"}.glb'))


def loader_blower():
    C.reset(); m=materials()
    orange=K.mat('orange enamel',0xD75C29,rough=.38,metal=.14)
    steel, dark=m['silver'],m['graphite']
    p=K.Part('housing'); a=K.Part('auger',(0,.02,1.05),p); ch=K.Part('chute',(0,.47,.32),p)
    p.add(orange,K.arc_shell(.58,2.90,math.radians(175),math.radians(360),.055,(0,.02,1.05),seg=36))
    p.add(dark,box(1.40,.69,.23,(0,.05,.07),r=.065))
    p.add(orange,cyl(.48,.45,(0,.12,.40),axis='z',seg=30,bevel=.04))
    p.add(orange,box(2.89,.23,.25,(0,.55,.82),r=.055))
    p.add(steel,box(2.98,.08,.16,(0,-.56,1.40),r=.017))
    for s in [-1,1]:
        p.add(orange,cyl(.61,.07,(s*1.46,.02,1.05),axis='x',seg=32,bevel=.018))
        p.add(steel,box(.085,.115,.88,(s*1.50,-.53,1.03),r=.022))
        p.add(dark,beam((s*.57,.04,.16),(s*.57,.08,.77),.13,.14))
        p.add(dark,cyl(.017,.94,(s*1.40,1.03,.94),seg=10))
        p.add(m['amber'],cyl(.043,.14,(s*1.40,1.55,.94),seg=12))
        for i in range(6):
            p.add(m['gold'],box(.074,.059,.022,(s*(.78+i*.086),.56,.953),r=.005,rot=K.rot_game(rz=s*.31)))
    label(p,m,'FJORD  290',(0,.56,.963),.70,.115,1)
    a.add(dark,cyl(.126,2.81,(0,.02,1.05),axis='x',seg=22))
    for s in [-1,1]:
        for phase in [0,math.pi]:
            points=[(s*(.05+i*1.33/48),.02+.409*math.cos(phase+i*math.tau/30),1.05+.409*math.sin(phase+i*math.tau/30)) for i in range(49)]
            a.add(steel,tube(points,.063,seg=8,samples=1))
            for i in range(0,49,6):
                x,y,z=points[i]; a.add(dark,beam((x,.02,1.05),(x,y,z),.075,.065,r=.009))
    ch.add(dark,cyl(.259,.16,(0,.51,.32),seg=24,bevel=.021))
    ch.add(orange,tube([(0,.56,.32),(0,1.14,.32),(0,1.62,.42),(0,1.88,.60),(0,1.98,.83)],.203,seg=18))
    ch.add(dark,box(.44,.28,.19,(0,1.98,.84),r=.059))
    ch.add(m['dark'],box(.37,.217,.028,(0,1.98,.944),r=.041))
    for part in [p,a,ch]: part.build()
    EXPORT(str(OUT/'loader_blower.glb'))


if __name__=='__main__':
    OUT.mkdir(parents=True,exist_ok=True)
    if '--' in sys.argv and 'loader_blower' in sys.argv[sys.argv.index('--')+1:]:
        loader_blower()
    else:
        blower(); loader_blower(); railcar(True); railcar(False)
