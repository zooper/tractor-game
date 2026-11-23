"""Editable native models for the cab and rink batch. Run with Blender -b -P."""
from pathlib import Path
import math, sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from native_fleet import bpy,C,K,OUT,EXPORT,materials,box,cyl,beam,tube,text_shape

SOURCES=OUT.parent/'BlenderSources'
SOURCES.mkdir(exist_ok=True)

def export(name,parts):
    for p in parts: p.build()
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(SOURCES/f'{name}.blend'),compress=True)
    EXPORT(str(OUT/f'{name}.glb'))

def cabs():
    C.reset(); m=materials(); black=m['dark']; metal=m['silver']; shell=m['graphite']; gold=m['gold']
    green=K.mat('green phosphor',0x729688,rough=.27)
    r=K.Part('fm_radio'); lights=K.Part('light_bank'); panel=K.Part('display_bezel'); lens=K.Part('reverse_lens'); antenna=K.Part('antenna'); whip=K.Part('whip',(0,.077,0),antenna); comm=K.Part('two_way')
    r.add(black,box(.161,.060,.062,(-.047,0,-.028),r=.008)); r.add(shell,box(.155,.055,.014,(-.047,0,.004),r=.005))
    r.add(green,box(.077,.021,.004,(-.037,.008,.013),r=.003))
    text_shape(r,black,'FM  •  SNÖPASS',(-.037,.008,.0152),.068,1)
    power=K.Part('power',(-.103,0,.015),r)
    power.add(metal,cyl(.010,.007,(-.103,0,.015),axis='z',seg=24,bevel=.0014))
    power.add(black,cyl(.008,.003,(-.103,0,.019),axis='z',seg=24,bevel=.0008))
    tuner=K.Part('fm_tuner',(.016,-.001,.016),r)
    tuner.add(metal,cyl(.009,.009,(.016,-.001,.017),axis='z',seg=24,bevel=.001))
    tuner.add(black,box(.009,.002,.002,(.018,-.001,.022),r=.0004))
    for i in range(6): r.add(black,box(.010,.006,.003,(-.075+i*.015,-.014,.013),r=.001))
    signal=K.Part('power_lamp',(-.101,.018,.013),r)
    signal.add(green,cyl(.0027,.003,(-.101,.018,.013),axis='z',seg=16,bevel=.0006))
    def stroke(p,pts,color=gold): p.add(color,tube([(x,y,.021) for x,y in pts],.00125,seg=6,samples=1))
    stroke(power,[(-.102,-.003),(-.102,.005),(-.098,.003)])
    power.add(gold,cyl(.0027,.001,(-.104,-.003,.021),axis='z',seg=12))
    lights.add(black,box(.10,.050,.056,(.080,0,-.022),r=.005))
    switches=[]
    for x,name,color in [(.057,'beacon',0x785123),(.104,'work',0x344e63)]:
        p=K.Part(name,(x,0,.014),lights); switches.append(p)
        p.add(K.mat(name+' rubber',color,rough=.65),box(.039,.036,.014,(x,0,.012),r=.005,rot=K.rot_game(rx=-.13)))
        if name=='beacon':
            stroke(p,[(x-.008,-.008),(x+.008,-.008),(x+.006,.003),(x+.003,.007),(x-.004,.007),(x-.007,.003),(x-.008,-.008)])
            for d in [-1,1]: stroke(p,[(x+d*.011,.008),(x+d*.016,.012)])
        else:
            stroke(p,[(x-.008,-.008),(x-.002,-.006),(x-.002,.006),(x-.008,.008),(x-.008,-.008)])
            for y in [-.007,0,.007]: stroke(p,[(x+.003,y),(x+.013,y-.003)])
    panel.add(shell,box(1,.56,.052,(0,0,-.025),r=.026)); panel.add(black,box(.96,.52,.009,(0,0,.004),r=.018))
    lens.add(shell,box(.12,.065,.031,(0,0,0),r=.009)); lens.add(metal,box(.106,.052,.012,(0,0,-.014),r=.008))
    for x in [-.036,-.018,0,.018,.036]: lens.add(m['ivory'],box(.008,.038,.007,(x,0,-.022),r=.002))
    antenna.add(black,cyl(.043,.017,(0,.009,0),seg=24,bevel=.004)); antenna.add(shell,cyl(.027,.05,(0,.04,0),r2=.017,seg=14,bevel=.003))
    for i in range(5): antenna.add(metal,cyl(.017,.004,(0,.047+i*.006,0),seg=16,bevel=.001))
    whip.add(black,cyl(.006,.52,(0,.335,0),r2=.0022,seg=12)); whip.add(black,cyl(.004,.015,(0,.599,0),seg=14,bevel=.002))
    comm.add(black,box(.112,.047,.052,(0,0,-.019),r=.007)); comm.add(shell,box(.107,.043,.008,(0,0,.005),r=.004))
    comm.add(green,box(.038,.016,.003,(-.021,.005,.010),r=.002)); text_shape(comm,black,'PMR',(-.021,.005,.012),.026,1)
    for i in range(5): comm.add(black,box(.024,.0027,.002,(.028,-.011+i*.005,.010),r=.0005))
    mic=K.Part('handheld_mic',(.069,-.041,.017),comm)
    mic.add(black,box(.042,.066,.025,(.069,-.041,.017),r=.010,rot=K.rot_game(rz=-.15)))
    mic.add(metal,box(.007,.020,.013,(.047,-.037,.017),r=.002))
    for j in range(4): mic.add(shell,box(.021,.0024,.004,(.069,-.034+j*.006,.030),r=.0007))
    cord=[(-.024,-.024,.010),(-.024,-.040,.013)]
    cord += [(-.024+i*.00065,-.045+.0065*math.cos(i*math.tau/9),.016+.0065*math.sin(i*math.tau/9)) for i in range(108)]
    cord += [(.061,-.087,.016),(.069,-.073,.017)]
    comm.add(black,tube(cord,.0016,seg=7,samples=1))
    barrel=K.Part('ram_barrel'); rod=K.Part('ram_rod'); spread=K.Part('spreader_status')
    barrel.add(shell,cyl(.080,1,(0,.5,0),seg=22,bevel=.008))
    barrel.add(metal,cyl(.094,.07,(0,.94,0),seg=22,bevel=.006))
    barrel.add(shell,cyl(.104,.064,(0,.065,0),seg=22,bevel=.008))
    rod.add(metal,cyl(.050,1,(0,-.5,0),seg=24,bevel=.004))
    rod.add(shell,cyl(.065,.054,(0,-.029,0),seg=22,bevel=.004))
    spread.add(shell,box(.15,.14,.13,(0,0,.008),r=.025))
    spread.add(K.mat('spreader_lens',0x778861,rough=.25),box(.105,.088,.025,(0,0,-.064),r=.014))
    stand=K.Part('tablet_stand'); stand.add(shell,box(.104,.018,.102,(0,.002,0),r=.008)); stand.add(shell,beam((0,.009,.022),(0,.099,-.009),.052,.032,r=.008))
    lcd=K.Part('salt_lcd_mount')
    lcd.add(shell,box(.069,.015,.061,(0,.004,0),r=.006))
    lcd.add(shell,beam((0,.011,.005),(0,.088,.009),.032,.021,r=.006))
    shelf=K.Part('fm_cradle'); shelf.add(shell,box(.184,.019,.098,(-.045,.033,-.024),r=.008)); shelf.add(shell,box(.152,.030,.043,(-.045,.054,-.05),r=.007))
    spine=K.Part('gauge_switch_spine'); spine.add(shell,box(.036,.10,.05,(0,0,-.027),r=.008))
    roof=K.Part('headliner_tray'); roof.add(shell,box(.33,.029,.11,(0,.029,-.024),r=.012)); roof.add(metal,box(.26,.043,.033,(0,.049,-.046),r=.008))
    export('cab_hardware',[r,power,tuner,signal,lights,*switches,panel,lens,antenna,whip,comm,mic,barrel,rod,spread,stand,lcd,shelf,spine,roof])

def driver(style='seated_driver'):
    import bmesh
    C.reset(); m=materials(); p=K.Part('driver'); skin=K.mat('warm skin',0xb47f63,rough=.69); navy=K.mat('navy work trousers',0x293b50,rough=.86); coat=K.mat('spruce work parka',0x345753,rough=.83); reflect=K.mat('woven hi-vis',0xdec472,rough=.65)
    def oval(mat,pos,scale):
        bm=bmesh.new(); bmesh.ops.create_uvsphere(bm,u_segments=20,v_segments=12,radius=1)
        for v in bm.verts: v.co=K.G(*(pos[i]+[v.co.x,v.co.z,-v.co.y][i]*scale[i] for i in range(3)))
        p.add(mat,bm)
    oval(coat,(0,.255,-.053 if style!='seated_driver' else -.027),(.218,.273,.124)); oval(navy,(0,.058,0),(.174,.122,.144))
    oval(skin,(0,.570,.020),(.088,.112,.085)); oval(coat,(0,.468,-.019),(.108,.048,.093)); oval(m['dark'],(0,.649,.010),(.095,.056,.092))
    p.add(m['dark'],cyl(.096,.023,(0,.610,.010),seg=30,bevel=.006)); oval(skin,(0,.560,.099),(.021,.027,.026))
    for s in [-1,1]:
        oval(skin,(s*.087,.562,.015),(.018,.026,.015)); oval(m['dark'],(s*.037,.582,.095),(.008,.006,.0025))
        grip=(.147,.278,.308) if style=='seated_driver' else (.145,.325,.48) if style=='loader_driver' else (.146,.321,.38)
        p.add(coat,tube([(s*.166,.363,-.025),(s*.239,.197,.17),(s*grip[0],grip[1],grip[2]-.025)],.052,seg=14))
        oval(m['dark'],(s*grip[0],grip[1],grip[2]),(.041,.038,.048))
        p.add(navy,tube([(s*.097,.065,.032),(s*.126,.033,.292),(s*.126,-.223,.355)],.077,seg=16))
        oval(m['dark'],(s*.126,-.25 if style=='blower_driver' else -.293,.382),(.079,.049,.106))
        p.add(reflect,beam((s*.12,.299,.09),(s*.139,.393,.069),.028,.012,r=.002))
    p.add(m['dark'],tube([(0,.13,.088),(0,.34,.095),(0,.465,.07)],.007,seg=8)); export(style,[p])

def resurfacer():
    C.reset(); m=materials(); p=K.Part('resurfacer'); red=K.mat('oxblood enamel',0x973e38,rough=.47,metal=.18); silver=m['silver']; dark=m['dark']; parts=[p]
    p.add(dark,box(1.37,.24,2.48,(0,.39,0),r=.10)); p.add(red,box(1.41,.53,1.44,(0,.74,.46),r=.15,seg=5)); p.add(red,box(1.39,.32,.66,(0,.62,-.57),r=.08))
    p.add(silver,box(1.26,.035,1.10,(0,1,.45),r=.011))
    p.add(dark,box(.43,.10,.37,(.33,1.00,-.56),r=.035)); p.add(dark,box(.42,.34,.091,(.33,1.19,-.735),r=.035))
    p.add(red,box(.34,.43,.22,(.33,1.0,-.10),r=.044)); p.add(dark,K.torus((.33,1.27,-.135),((1,0,0),(0,.8,.6),(0,-.6,.8)),.126,.014,seg=24))
    labelpart=K.Part('conditioner',(0,.29,-.92),p); parts.append(labelpart)
    labelpart.add(silver,box(1.65,.20,.58,(0,.19,-1.16),r=.063)); labelpart.add(dark,box(1.56,.035,.48,(0,.079,-1.19),r=.013));
    for s in [-1,1]:
        for z in [-.66,.70]:
            pos=(s*.64,.25,z); w=K.Part(f'wheel_{s}_{z}',pos,p); parts.append(w)
            rim,tread=K.road_tyre(.25,.17,pos,blocks=16,seg=30); w.add(dark,rim); w.add(dark,tread)
            w.add(silver,cyl(.132,.036,(s*.736,.25,z),axis='x',seg=19,bevel=.015))
        p.add(silver,tube([(s*.545,.91,-.88),(s*.57,1.31,-.85),(s*.56,1.33,-.44)],.02,seg=10))
        p.add(m['glow'],box(.19,.085,.028,(s*.48,.79,1.187),r=.012)); p.add(dark,box(.36,.033,.30,(s*.62,.47,-.63),r=.012))
    for i in range(9): p.add(dark,box(.65,.018,.015,(0,.61+i*.022,1.19),r=.003))
    text_shape(p,m['ivory'],'ISVIK  140',(0,.86,1.182),.43,1); export('ice_resurfacer',parts)

def shed():
    C.reset(); m=materials(); p=K.Part('rink_shed'); timber=K.mat('falun red siding',0x803327,rough=.86); dark=m['dark']; trim=K.mat('warm cream trim',0xd4c9ad,rough=.73); foot=K.mat('concrete threshold',0x6d6b63,rough=.89)
    p.add(foot,box(3.40,.11,4.40,(0,-.045,0),r=.024))
    for side in [-1,1]:
        p.add(timber,box(.13,2.49,4.33,(side*1.62,1.245,0),r=.018))
        for i in range(36): p.add(timber,box(.035,2.47,.049,(side*1.691,1.24,-2.1+i*.12),r=.004))
        p.add(timber,box(.5,2.48,.13,(side*1.40,1.24,2.09),r=.009))
        p.add(trim,box(.085,2.54,.12,(side*1.145,1.27,2.172),r=.01))
        p.add(dark,box(2.03,.10,4.68,(side*.881,2.866,0),r=.018,rot=K.rot_game(rz=-side*.37)))
        p.add(trim,beam((0,3.25,2.35),(side*1.82,2.55,2.35),.10,.105,r=.008))
    p.add(timber,box(3.19,2.49,.13,(0,1.24,-2.11),r=.014)); p.add(trim,box(2.38,.115,.12,(0,2.53,2.172),r=.009))
    for z in [-2.13,2.13]: p.add(timber,K.slab_xy([(-1.66,2.48),(1.66,2.48),(0,3.16)],.105,z,r=.009))
    for i in range(24): p.add(dark,beam((0,3.235,-2.27+i*.196),(0,3.235,-2.24+i*.196),.13,.034,r=.007))
    text_shape(p,trim,'ISVÅRD',(0,2.77,2.19),.54,1); export('rink_shed',[p])

def tablet():
    C.reset(); m=materials(); p=K.Part('tablet_shell'); screen=K.Part('screen',(0,.006,.012),p); rubber=m['dark']; metal=m['silver']
    p.add(rubber,box(.255,.168,.025,(0,0,-.003),r=.013,seg=5)); p.add(metal,box(.237,.151,.008,(0,0,.006),r=.011)); p.add(rubber,box(.229,.142,.007,(0,.002,.009),r=.008))
    glass=K.mat('tablet glass',0x223f48,rough=.21); screen.add(glass,box(.207,.118,.003,(0,.006,.012),r=.004))
    for x in [-1,1]:
        for y in [-1,1]: p.add(rubber,box(.030,.034,.025,(x*.111,y*.067,0),r=.010))
    text_shape(p,m['ivory'],'BACKLOT',(0,-.064,.013),.038,1)
    p.add(m['gold'],box(.018,.004,.008,(.075,.085,-.002),r=.001)); export('handheld_tablet',[p,screen])

if __name__=='__main__':
    for make in [cabs,driver,lambda:driver('loader_driver'),lambda:driver('blower_driver'),resurfacer,shed,tablet]: make()
