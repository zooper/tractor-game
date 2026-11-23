"""Native fleet editions. Run blender -b --factory-startup -P tools/blender/native_fleet.py.
Pass model names after -- to regenerate individual assets. Web GLBs are never written.
"""
import math
from pathlib import Path
import runpy
import sys

import bpy

HERE = Path(__file__).resolve().parent
sys.path.insert(0, str(HERE))
import common as C
import kit as K
from kit import box, beam, cyl, tube

OUT = HERE.parents[1] / 'unity/EnvironmentModels'
EXPORT = C.export_glb


def materials():
    return dict(graphite=K.mat('satin_graphite', 0x262D31, rough=.49),
                silver=K.mat('brushed_aluminium', 0xAEBCC3, rough=.30, metal=.65),
                dark=K.mat('rubber_and_louvres', 0x151B20, rough=.83),
                ivory=K.mat('porcelain_badge', 0xF0EFDE, rough=.39),
                gold=K.mat('warm_reflective_tape', 0xF3B83E, rough=.56),
                glow=K.mat('lamp_work_strip', 0xEFF8FF, rough=.19, emit=0xEFF8FF, emit_strength=.72),
                amber=K.mat('beacon_amber', 0xE38C20, rough=.19, emit=0xF2A132, emit_strength=.28),
                red=K.mat('reflector_red', 0xAB2632, rough=.27, emit=0xA82430, emit_strength=.35))


def text_shape(part, mat, text, pos, width, face):
    # The label is a mesh, so it stays sharp up close and doesn't need a material per decal.
    import bmesh
    cu = bpy.data.curves.new('temporary label', 'FONT')
    cu.body, cu.align_x, cu.align_y, cu.resolution_u = text, 'CENTER', 'CENTER', 3
    ob = bpy.data.objects.new('temporary label', cu)
    bpy.context.collection.objects.link(ob)
    bpy.context.view_layer.update()
    mesh = bpy.data.meshes.new_from_object(ob.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bm = bmesh.new(); bm.from_mesh(mesh)
    scale = width / max(ob.dimensions.x, .01)
    x, y, z = pos
    for v in bm.verts:
        u, h = v.co.x * scale, v.co.y * scale
        v.co = K.G(x if abs(face)==2 else x+face*u, y+h, z-(face/2)*u if abs(face)==2 else z)
    if face < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    part.add(mat, bm)
    bpy.data.meshes.remove(mesh)
    bpy.data.objects.remove(ob, do_unlink=True)
    bpy.data.curves.remove(cu)


def label(p, m, title, pos, width, height, face):
    x,y,z = pos
    p.add(m['graphite'], box(.027 if abs(face)==2 else width, height, width if abs(face)==2 else .027, pos, r=.012))
    off = .016
    text_shape(p,m['ivory'],title,(x+off*face/2 if abs(face)==2 else x,y,z+off*face if abs(face)==1 else z),width*.81,face)


def lightbar(p,m,x,y,z,w=.85):
    p.add(m['graphite'],box(w,.084,.20,(x,y,z),r=.029))
    p.add(m['silver'],box(w*.88,.053,.17,(x,y+.043,z),r=.018))
    for q in [-1,1]:
        p.add(m['amber'],box(w*.27,.071,.18,(x+q*w*.30,y+.053,z),r=.023))


def worklight(p,m,x,y,z,face,w=.32):
    p.add(m['graphite'],box(w,.115,.105,(x,y,z),r=.020))
    for i in [-1,0,1]:
        p.add(m['glow'],box(w*.22,.057,.018,(x+i*w*.29,y,z+face*.059),r=.008))


def module(name,parent,setup):
    root=bpy.data.objects[parent]
    x,a,b=root.matrix_world.translation
    p=K.Part(name,(x,b,-a))
    p.empty.parent=root; p.empty.location=(0,0,0)
    setup(p)
    p.build()


def edition(name):
    bpy.context.view_layer.update()
    m=materials()
    styles={
        'loader': ('frame_rear','NORRFJÄLL  570',.944,1.87,-1.69,3.28,-.51,0xEAB52C),
        'excavator': ('house','BERGVIK  140',1.227,1.61,-1.32,2.99,.39,0xE7AC39),
        'harvester': ('frame_rear','MYR  H8',1.15,2.46,-1.99,2.80,-2.31,0x579142),
        'forwarder': ('frame_front','MYR  F8',1.122,2.27,3.63,3.36,1.90,0x437C52),
        'dumptruck': ('body','VÄG  330',1.17,1.78,1.81,2.98,1.92,0xB64A36),
        'salttruck': ('body','VINTER  360',1.232,1.92,2.53,3.02,2.56,0xE06829),
    }
    if name in styles:
        parent,title,x,y,z,roof,rz,accent=styles[name]
        a=K.mat('edition_accent',accent,rough=.43,metal=.16)
        def trim(p):
            if name=='excavator': lightbar(p,m,.68,3.56,.35,.73)
            elif name!='harvester': lightbar(p,m,0,3.264 if name=='loader' else roof+.04,rz)
            for s in [-1,1]:
                label(p,m,title,(x*s,y,z),.65,.14,2*s)
                p.add(a,box(.026,.045,.73,(s*(x+.008),y-.12,z),r=.012))
                for q in range(3):
                    p.add(m['gold'],box(.023,.069,.043,(s*(x+.017),y-.12,z-.32+q*.067),r=.004))
            if name=='loader':
                for s in [-1,1]: worklight(p,m,s*.77,3.135,-1.51,-1,.28)
                label(p,m,'570',(0,1.43,-2.712),.29,.10,-1)
            if name=='excavator':
                for s in [-1,1]:
                    p.add(m['graphite'],box(.045,.15,.41,(s*1.2,1.76,-1.48),r=.018))
                    p.add(m['gold'],box(.015,.058,.21,(s*1.226,1.76,-1.48),r=.005))
            if name=='harvester':
                for s in [-1,1]: worklight(p,m,s*.76,2.64,-4.63,-1,.36)
            if name=='salttruck':
                for s in [-1,1]:
                    p.add(m['gold'],box(.033,.065,2.32,(s*1.29,2.32,-1.39),r=.01))
        module('native_trim',parent,trim)
        if name=='loader':
            def blade(p):
                for s in [-1,1]:
                    p.add(m['gold'],box(.034,.22,.09,(s*1.69,2.06,4.06),r=.01))
                label(p,m,'NORD  •  340',(0,2.23,4.18),.73,.126,1)
            module('native_blade','plow',blade)
        if name in ('harvester','forwarder'):
            def crane_trim(p):
                x,y,z=p.world.x,p.world.z,-p.world.y
                for s in [-1,1]:
                    p.add(m['silver'],cyl(.093,.038,(s*.211+x,y,z+.23),axis='x',seg=12,bevel=.006))
                    for i in range(3): p.add(m['gold'],box(.018,.055,.074,(s*.224+x,y+.03,z+1.2+i*.12),r=.004))
            module('native_crane_detail','crane_boom',crane_trim)
        if name=='harvester':
            module('native_cab','frame_front',lambda p:lightbar(p,m,0,3.80,.31,.68))
    else:
        def trim(p):
            # Low-key roof rails on the wagon, and a deck-lip on the sedan.
            if name=='car_suv':
                for s in [-1,1]:
                    p.add(m['silver'],tube([(s*.52,1.66,-.97),(s*.52,1.73,-.78),(s*.52,1.73,.54),(s*.52,1.66,.73)],.025,seg=8))
            else:
                p.add(m['graphite'],box(1.23,.045,.14,(0,1.10,-1.92),r=.02))
        module('native_road_trim',name,trim)
    paint_editions = {
        'loader': {'paint_yellow':0xE4AA1F,'paint_yellow_dark':0xAA7B21,'paint_orange':0xD8582A},
        'excavator': {'paint_yellow':0xDB9A45,'paint_yellow_dark':0xA57133},
        'harvester': {'paint':0x457C36,'paint_dark':0x314C32},
        'forwarder': {'paint':0x3E7352,'paint_dark':0x2B4D3D},
        'salttruck': {'paint_orange':0xD86834,'paint_orange_dark':0x9E4029},
        'dumptruck': {'paint_red':0xAA4633,'paint_red_dark':0x7C382F},
    }
    for mat in bpy.data.materials:
        n=mat.name.lower()
        if not mat.use_nodes: continue
        bsdf=mat.node_tree.nodes.get('Principled BSDF')
        if not bsdf: continue
        if n.startswith('paint') or n=='body_paint':
            bsdf.inputs['Roughness'].default_value=.32 if n!='body_paint' else .26
            bsdf.inputs['Metallic'].default_value=.14
            color=paint_editions.get(name,{}).get(n)
            if color:
                image=next((node for node in mat.node_tree.nodes if node.type=='TEX_IMAGE'),None)
                if image: image.image=K.grime_image('native_'+n,color,.57,seed=72+len(n),size=1024)
        if 'glass' in n:
            bsdf.inputs['Roughness'].default_value=.12
    if name in ('loader','salttruck'):
        source=OUT.parent/'BlenderSources'; source.mkdir(exist_ok=True)
        bpy.context.preferences.filepaths.save_version=0
        bpy.ops.wm.save_as_mainfile(filepath=str(source/f'{name}.blend'),compress=True)
    EXPORT(str(OUT/f'{name}.glb'))


def wheels(p,m,axles,r=.55,x=1.1,w=.42):
    out=[]
    for i,z in enumerate(axles):
        for s in [-1,1]:
            pos=(s*x,r,z); t=K.Part(f'wheel_{i}_{s}',pos,p)
            rubber,blocks=K.road_tyre(r,w,pos,blocks=22 if i else 0,seg=38)
            t.add(m['dark'],rubber)
            if i: t.add(m['dark'],blocks)
            rim,holes,hub=K.steel_rim(r,w,pos,out_sign=s,holes=8,nuts=8)
            t.add(m['silver'],rim); t.add(m['graphite'],holes); t.add(m['silver'],hub)
            out.append(t)
    return out


def truck(name,length,axles,rigged=False):
    C.reset(); m=materials()
    r=.55 if rigged else .62
    blue={'lorry':0x2D6790,'tipper_small':0xB06140,'tipper_big':0x405C66}[name]
    paint=K.mat('cab_paint',rough=.33,metal=.13,image=K.grime_image('cab_paint_detail',blue,.44,seed=24,size=512))
    glass=K.mat('glass',0x283D4D,rough=.10,alpha=.43)
    zinc=K.mat('pressed_bed_steel',rough=.54,metal=.36,image=K.grime_image('bed_steel_weathering',0x747F83,.66,seed=41,size=512))
    chassis=K.Part('body'); back=-3.75 if rigged else 1.25-length; floor=1.59 if rigged else 1.51; fore=back+length
    mid=(back+fore)/2
    bed=K.Part('bed',(0,1.45,back),chassis) if rigged else chassis
    gate=K.Part('gate',(0,2.49,back),bed) if rigged else chassis
    roller=K.Part('roller',(0,.75,-4.1),chassis) if rigged else None
    def add(mat,w,h,d,x,y,z,rad=.022): chassis.add(mat,box(w,h,d,(x,y,z),r=rad))
    for s in [-1,1]:
        add(m['graphite'],.22,.38,3.30-back,s*.46,.90,(3.30+back)/2)
        chassis.add(m['silver'],cyl(.24,.94,(s*.96,1.07,.51),axis='z',seg=18,bevel=.025))
        for yy in [.65,.86,1.06]: add(m['silver'],.36,.059,.49,s*1.10,yy,1.71)
        for z in axles[1:]: add(m['graphite'],.47,.092,.96,s*1.1,r*2+.08,z,.04)
        add(m['red'],.29,.10,.07,s*.94,1.12,back-.13)
    # Cab-over cab: round pressed lower body and a glazed cage around a visible interior.
    add(paint,2.41,.93,1.91,0,1.64,2.43,.14)
    add(paint,2.42,.20,1.90,0,2.96,2.44,.08)
    add(m['graphite'],2.45,.29,.33,0,.88,3.37,.07)
    add(m['graphite'],1.34,.47,.11,0,1.43,3.42,.05)
    for i in range(6): add(m['silver'],1.25,.022,.026,0,1.25+i*.073,3.488,.006)
    add(m['ivory'],.54,.13,.033,0,1.02,3.558)
    add(m['graphite'],1.99,.13,1.40,0,2.15,2.48,.035)
    for s in [-1,1]:
        add(paint,.13,.82,.15,s*1.115,2.47,3.31,.025)
        add(paint,.15,.82,.20,s*1.115,2.47,1.58,.026)
        add(paint,.055,.15,1.78,s*1.152,2.11,2.46,.01)
        add(glass,.024,.64,1.68,s*1.126,2.49,2.45,.008)
        add(m['graphite'],.49,.55,.23,s*.49,2.42,2.04,.06)
        add(m['graphite'],.47,.12,.50,s*.49,2.17,2.17,.04)
        add(m['ivory'],.33,.068,.055,s*.90,1.32,3.442)
        worklight(chassis,m,s*.92,1.54,3.42,1,.42)
        chassis.add(m['graphite'],tube([(s*1.16,2.71,3.19),(s*1.36,2.71,3.29),(s*1.45,2.56,3.27)],.025,seg=8))
        add(m['graphite'],.15,.35,.13,s*1.43,2.54,3.27,.035)
        add(m['silver'],.115,.27,.025,s*1.43,2.54,3.193,.015)
        add(m['graphite'],.041,.086,.19,s*1.207,1.96,2.64)
        label(chassis,m,'GRANBACKA' if rigged else ('VÄG  220' if length<4 else 'VÄG  480'),(s*1.215,1.75,2.43),.77,.17,2*s)
    add(glass,2.21,.69,.025,0,2.50,3.338,.012)
    add(glass,2.18,.68,.026,0,2.49,1.59,.012)
    for s in [-1,1]: chassis.add(m['graphite'],beam((s*.64,2.20,3.363),(s*.24,2.38,3.365),.03,.024))
    lightbar(chassis,m,0,3.115,2.55,1.04)
    bed.add(zinc,box(2.41,.12,length,(0,floor-.06,mid),r=.03))
    bed.add(zinc,box(2.42,1.14,.10,(0,floor+.54,fore),r=.03))
    for s in [-1,1]:
        bed.add(zinc,box(.10,.89,length,(s*1.20,floor+.45,mid),r=.026))
        bed.add(m['silver'],box(.145,.078,length+.05,(s*1.202,floor+.90,mid),r=.021))
        bed.add(m['graphite'],box(.09,.085,length,(s*1.245,floor+.08,mid),r=.02))
        for j in range(5):
            z=back+.13+(length-.24)*j/4
            bed.add(zinc,beam((s*1.263,floor+.12,z),(s*1.263,floor+.85,z+.075),.065,.09,r=.019))
            bed.add(m['gold'],box(.027,.054,.15,(s*1.29,floor+.19,z+.064),r=.006))
    gate.add(zinc,box(2.40,.89,.091,(0,floor+.45,back),r=.035))
    for y in [floor+.14,floor+.65]: gate.add(m['silver'],box(2.32,.069,.06,(0,y,back-.063),r=.014))
    for s in [-1,1]: gate.add(m['graphite'],cyl(.06,.19,(s*1.16,floor+.89,back-.06),axis='x',seg=12))
    if roller:
        add(m['graphite'],2.61,.42,.58,0,.99,-4.12,.055)
        add(zinc,2.65,.16,.66,0,1.21,-4.11,.035)
        for s in [-1,1]:
            add(m['gold'],.34,.12,.037,s*1.04,1.06,-4.445)
            add(m['graphite'],.15,.12,.34,s*1.20,1.15,-4.53)
        roller.add(m['graphite'],cyl(.14,2.48,(0,.75,-4.1),axis='x',seg=18))
        for j in range(8):
            a=j*math.tau/8
            roller.add(m['silver'],box(2.42,.028,.035,(0,.75+.14*math.cos(a),-4.1+.14*math.sin(a))))
    parts=[chassis]+([bed,gate,roller] if rigged else [])+wheels(chassis,m,axles,r)
    for p in parts: p.build()
    EXPORT(str(OUT/f'{name}.glb'))


def trailer():
    C.reset(); m=materials(); p=K.Part('trailer'); z=-2.5
    p.add(m['silver'],box(1.36,.10,2.13,(0,.56,z),r=.024))
    for j in range(10): p.add(m['graphite'],box(1.26,.026,.16,(0,.615,z-.93+j*.20),r=.003))
    for s in [-1,1]:
        p.add(m['silver'],box(.053,.42,2.10,(s*.677,.81,z),r=.022))
        p.add(m['graphite'],box(.39,.075,.76,(s*.81,.64,z),r=.033))
        p.add(m['red'],box(.20,.083,.028,(s*.59,.67,-3.59),r=.008))
        p.add(m['silver'],beam((s*.48,.48,-1.68),(0,.48,-.64),.078,.076))
    for end in [-3.55,-1.45]: p.add(m['silver'],box(1.36,.42,.064,(0,.81,end),r=.023))
    p.add(m['ivory'],box(.38,.105,.03,(0,.70,-3.59),r=.01))
    p.add(m['graphite'],box(.17,.13,.26,(0,.48,-.60),r=.026))
    for part in [p]+wheels(p,m,[z],.28,.8,.18): part.build()
    EXPORT(str(OUT/'utility_trailer.glb'))


SOURCES={'loader':'loader','excavator':'excavator','salttruck':'salttruck','dumptruck':'dumptruck',
         'harvester':'forestry','forwarder':'forestry','car_sedan':'cars','car_suv':'cars'}
NEW={'lorry': lambda:truck('lorry',4.7,[2.4,-1.6,-2.9],True),
     'tipper_small':lambda:truck('tipper_small',3.0,[2.3,-1.05]),
     'tipper_big':lambda:truck('tipper_big',5.4,[2.3,-1.2,-2.5,-3.8]),'utility_trailer':trailer}


def main():
    OUT.mkdir(parents=True,exist_ok=True)
    args=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    for name in args or [*SOURCES,*NEW]:
        if name in NEW:
            NEW[name](); continue
        script=SOURCES[name]
        entry=sys.argv[:]
        try:
            sys.argv=['blender','--','--native','--only',name.removeprefix('car_'),'--out',str(OUT/f'{name}.glb')]
            C.export_glb=lambda path,objects=None: edition(name)
            runpy.run_path(str(HERE/f'{script}.py'),run_name='__main__')
        finally:
            sys.argv=entry
            C.export_glb=EXPORT


if __name__=='__main__': main()
