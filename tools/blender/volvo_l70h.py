"""Original L70H-inspired study. Run with Blender --background --python ... -- [--preview DIR].
The standalone rig uses the game's axes, not the existing loader's hard-coded dimensions.
"""
import math
import os
import sys
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(__file__))
import common as C
import kit as K
from kit import G, box, beam, cyl, plate, tube

opt = C.args()
C.reset()
root = Path(__file__).resolve().parents[2]
paint = K.mat('Volvo yellow', 0xffbe26, rough=.39, metal=.06)
weight = K.mat('Cast graphite', 0x373d41, rough=.58, metal=.23)
trim = K.mat('Cab charcoal', 0x222829, rough=.48)
rubber = K.mat('Tire carcass', 0x1d2020, rough=.89)
tread = K.mat('Tread', 0x252827, rough=.83)
steel = K.mat('Worn steel', 0x555e66, metal=.62, rough=.45)
chrome = K.mat('Cylinder rods', 0xbac7cb, metal=.90, rough=.19)
glass = K.mat('Cab glass', 0x8eb6bc, rough=.13, alpha=.23)
seat = K.mat('Seat upholstery', 0x404b53, rough=.88)
white = K.mat('Lamp lens', 0xe5eff3, rough=.16)
red = K.mat('Tail lamp', 0xb02324, rough=.24)
reverse_lens = K.mat('loader_reverse_lens', 0xc5d1d9, rough=.30)
amber = K.mat('Amber marker', 0xe88a12, rough=.28)
decal = K.mat('Identification', 0xe4e8e9, rough=.48)

rear = K.Part('frame_rear')
front = K.Part('frame_front')
hood = K.Part('engine_cover', (0, 1.7, -2.46), rear)
weight_part = K.Part('counterweight', (0, .92, -2.85), rear)
cab = K.Part('cab_shell', (0, 1.63, -.53), rear)
inside = K.Part('cab_interior', (0, 1.63, -.53), cab)
arm = K.Part('arm', (0, 1.82, .62), front)
bucket = K.Part('bucket', (0, .69, 3.34), arm)
parts = [rear, front, hood, weight_part, cab, inside, arm, bucket]


def skin(points, faces, bevel=0):
    bm = bmesh.new()
    verts = [bm.verts.new(G(*p)) for p in points]
    for f in faces:
        bm.faces.new([verts[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=3, affect='EDGES')
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return bm


def loft(sections, bevel=.025):
    points = []
    for z, w, low, top, shoulder in sections:
        points += [(-w, low, z), (w, low, z), (w, top-.13, z),
                   (shoulder, top, z), (-shoulder, top, z), (-w, top-.13, z)]
    faces = [tuple(range(5, -1, -1)), tuple(range(len(points)-6, len(points)))]
    for i in range(0,len(points)-6,6):
        for q in range(6):
            n=(q+1)%6
            faces.append((i+q,i+n,i+n+6,i+q+6))
    return skin(points,faces,bevel)


def lettering(parent, name, pos, normal, size):
    curve = bpy.data.curves.new(name, 'FONT')
    curve.body=name;curve.align_x='CENTER';curve.align_y='CENTER';curve.size=size;curve.space_character=1.17
    curve.extrude=.0006
    ob=bpy.data.objects.new(name,curve);bpy.context.collection.objects.link(ob)
    n=G(*normal);v=Vector((0,0,1));u=v.cross(n)
    ob.rotation_euler=Matrix((u,v,n)).transposed().to_euler()
    ob.parent=parent.empty;ob.location=G(*pos)-parent.world
    curve.materials.append(decal)
    # Text stays editable in the .blend; Blender's exporter converts it to triangles.


rear.add(weight,box(1.48,.48,2.67,(0,.77,-1.49),r=.10))
front.add(weight,box(1.35,.48,1.96,(0,.78,1.28),r=.09))
front.add(steel,cyl(.14,.86,(0,.96,0),seg=24))
for x in (-.58,.58):
    front.add(weight,plate([(.28,.95),(.94,.97),(.90,1.76),(.71,1.94),(.52,1.94)],.21,x,r=.035))
    front.add(steel,cyl(.13,.26,(x,1.82,.62),axis='x'))
    rear.add(steel,beam((x,.94,-.69),(x*.84,.97,.43),.105,.105))
    rear.add(chrome,cyl(.040,.43,(x*.9,.965,.27),axis='z'))

# The rounded, tapered bonnet and grey counterweight define the rear silhouette.
hood.add(paint,loft([(-1.16,.80,1.12,2.22,.66),(-1.36,.87,1.12,2.22,.72),
                     (-2.48,.84,1.13,2.04,.69),(-2.87,.77,1.18,1.82,.66),(-2.97,.65,1.26,1.76,.57)]))
weight_part.add(paint,loft([(-2.33,1.12,.57,1.29,.98),(-2.76,1.16,.54,1.28,1.02),
                            (-3.05,1.03,.58,1.26,.96),(-3.17,.90,.68,1.21,.83)],.044))
weight_part.add(trim,box(.34,.17,.13,(0,.76,-3.18),r=.035))
weight_part.add(steel,cyl(.038,.20,(0,.77,-3.24),seg=16))
hood.add(trim,box(1.22,.44,.07,(0,1.51,-2.948),r=.035))
for y in [1.33+.041*i for i in range(10)]:
    hood.add(weight,box(1.13,.013,.026,(0,y,-2.990),r=.004))
hood.add(chrome,beam((-.5,1.33,-3.012),(.5,1.68,-3.012),.035,.02,r=.005))
lettering(hood,'VOLVO',(0,1.52,-3.027),(0,0,-1),.095)
for s in (-1,1):
    hood.add(trim,box(.052,.39,.35,(s*.791,1.59,-2.68),r=.055))
    lettering(hood,'L70H',(s*.823,1.50,-2.68),(s,0,0),.086)
    hood.add(trim,box(.071,.215,.70,(s*.685,2.15,-1.69),r=.035,rot=K.rot_game(rx=-.19)))
    lettering(hood,'VOLVO',(s*.726,2.16,-1.69),(s,0,0),.095)
    weight_part.add(trim,box(.26,.17,.07,(s*.77,1.07,-3.17),r=.02))
    weight_part.add(red,box(.148,.09,.014,(s*.80,1.08,-3.213),r=.010))
    weight_part.add(reverse_lens,box(.053,.075,.014,(s*.69,1.08,-3.214),r=.009))
    rear.add(trim,box(.58,.095,.68,(s*.93,1.51,-1.18),r=.035))
    for k in range(3):
        y=.45+k*.33
        rear.add(paint,box(.31,.06,.25,(s*(1.05-.05*k),y,-.48),r=.018))
        for j in range(4):
            rear.add(steel,box(.24,.014,.018,(s*(1.05-.05*k),y+.035,-.564+j*.053),r=.003))
    rear.add(paint,tube([(s*1.09,.49,-.62),(s*1.09,1.39,-.62),(s*.83,1.99,-.57)],.024))
hood.add(weight,plate([(-1.58,2.12),(-1.91,2.11),(-1.78,2.68),(-1.55,2.64)],.19,.43,r=.032))

# Cab: tall trapezoidal glass on narrow pillars; separate mirrors, wiper and interior controls.
base=[(-.75,.16),(-.57,.34),(.57,.34),(.75,.16),(.75,-1.15),(.61,-1.38),(-.61,-1.38),(-.75,-1.15)]
top=[(-.66,.00),(-.52,.17),(.52,.17),(.66,.00),(.66,-1.09),(.53,-1.29),(-.53,-1.29),(-.66,-1.09)]
lo=[(x,1.92,z) for x,z in base];hi=[(x,3.18,z) for x,z in top]
cab.add(paint,box(1.46,.29,1.53,(0,1.77,-.52),r=.060))
cab.add(trim,box(1.48,.070,1.56,(0,3.211,-.56),r=.027))
cab.add(paint,box(1.59,.079,1.64,(0,3.262,-.56),r=.029))
for i in range(8):
    j=(i+1)%8
    cab.add(trim,beam(lo[i],hi[i],.060,.066,r=.010))
    cab.add(trim,beam(lo[i],lo[j],.064,.060,r=.009))
    cab.add(glass,skin([lo[i],lo[j],hi[j],hi[i]],[(0,1,2,3)]))
for s in (-1,1):
    cab.add(paint,beam((s*.761,1.93,-1.15),(s*.675,3.20,-1.09),.080,.088,r=.012))
    cab.add(paint,plate([(-1.18,1.78),(.18,1.78),(.17,1.96),(-.68,1.96),(-.94,2.14),(-1.16,2.14)],.052,s*.743,r=.012))
    cab.add(trim,beam((s*.754,1.91,-.88),(s*.668,3.18,-.89),.029,.035,r=.006))
    cab.add(chrome,box(.024,.039,.15,(s*.752,2.02,-.14),r=.008))
    cab.add(trim,tube([(s*.62,2.94,.12),(s*.96,2.89,.17),(s*1.045,2.77,.17)],.019))
    mirror=K.Part('mirror_left' if s==1 else 'mirror_right',(s*1.04,2.68,.17),cab);parts.append(mirror)
    mirror.add(trim,box(.20,.32,.075,(s*1.04,2.68,.17),r=.039))
    mirror.add(chrome,box(.163,.274,.014,(s*1.04,2.68,.128),r=.031))
    cab.add(trim,box(.23,.132,.12,(s*.53,3.16,.24),r=.027))
    cab.add(white,box(.177,.083,.018,(s*.53,3.16,.306),r=.012))
    cab.add(trim,box(.19,.115,.08,(s*.53,3.18,-1.39),r=.02))
    cab.add(white,box(.15,.072,.018,(s*.53,3.18,-1.436),r=.012))
    front.add(paint,plate([(.64,1.53),(1.13,1.52),(1.11,2.19),(.87,2.30),(.72,2.08)],.18,s*.69,r=.028))
    front.add(trim,box(.27,.155,.12,(s*.73,2.21,1.04),r=.024))
    front.add(white,box(.192,.092,.021,(s*.72,2.21,1.109),r=.010))
    front.add(amber,box(.060,.081,.022,(s*.84,2.21,1.110),r=.009))
beacon=K.Part('mount_beacon',(.48,3.32,-1.05),cab);parts.append(beacon)
beacon.add(trim,cyl(.078,.042,(.48,3.344,-1.05),seg=20))
beacon.add(amber,cyl(.066,.10,(.48,3.406,-1.05),seg=24,r2=.057,bevel=.01))
cab.add(trim,tube([(-.43,3.26,-1.11),(-.44,3.42,-1.23),(-.48,3.83,-1.43)],.009))
wiper=K.Part('winter_wiper',(.13,2.02,.328),cab);parts.append(wiper)
wiper.add(trim,beam((.13,2.02,.328),(-.055,2.49,.271),.026,.019,r=.003))
wiper.add(trim,beam((-.06,2.34,.29),(-.069,2.77,.227),.021,.019,r=.003))
inside.add(weight,box(.44,.30,.45,(0,1.91,-.73),r=.045))
inside.add(seat,box(.52,.14,.51,(0,2.08,-.62),r=.057))
inside.add(seat,box(.50,.63,.15,(0,2.44,-.88),r=.061,rot=K.rot_game(rx=-.13)))
inside.add(seat,box(.29,.18,.14,(0,2.84,-.94),r=.045))
# Original geometry inspired by Volvo CE's L60H/L70H/L90H comfort photo:
# low wraparound fascia, raked column, cloth seat and floating hydraulic armrest.
inside.add(weight,box(1.31,.050,1.41,(0,1.816,-.49),r=.025))
inside.add(trim,box(.30,.28,.63,(-.48,1.97,-.52),r=.063))
inside.add(seat,box(.25,.078,.39,(-.45,2.31,-.65),r=.032))
inside.add(weight,beam((-.43,2.04,-.73),(-.44,2.29,-.80),.094,.10,r=.020))
inside.add(trim,box(.49,.20,.105,(0,2.452,.056),r=.035,rot=K.rot_game(rx=.27)))
inside.add(weight,beam((-.56,2.20,.095),(-.21,2.385,.032),.16,.10,r=.034))
inside.add(weight,beam((.21,2.385,.032),(.58,2.20,.095),.16,.10,r=.034))
inside.add(trim,beam((0,1.84,.14),(0,2.47,-.16),.155,.165,r=.033))
for x in (-.49,.49):
    inside.add(trim,cyl(.044,.014,(x,2.257,.034),axis='z',seg=20))
    for k in range(3):
        inside.add(steel,box(.065,.004,.005,(x,2.239+k*.016,.024),r=.001))
for x in (-.11,.16):
    inside.add(trim,box(.092,.15,.022,(x,1.937,-.06),r=.013,rot=K.rot_game(rx=-.4)))
steer=K.Part('steering_wheel',(0,2.45,-.17),inside);parts.append(steer)
steer.add(trim,K.torus(Vector((0,2.45,-.17)),(Vector((1,0,0)),Vector((0,.82,.57)),Vector((0,-.57,.82))),.169,.016))
for x in (-.12,.12):
    steer.add(weight,beam((0,2.45,-.17),(x,2.49,-.143),.043,.023,r=.006))
steer.add(trim,box(.109,.073,.034,(0,2.45,-.188),r=.018))
joy=K.Part('joystick',(-.45,2.16,-.32),inside);parts.append(joy)
joy.add(trim,tube([(-.45,2.16,-.32),(-.45,2.29,-.32),(-.43,2.37,-.28)],.025))
joy.add(weight,box(.076,.10,.077,(-.43,2.36,-.28),r=.028))

# Articulated axles and separate directional tread assemblies.
for name,frame,z in [('f',front,1.57),('r',rear,-1.63)]:
    frame.add(weight,cyl(.15,1.92,(0,.71,z),axis='x',seg=24))
    for s in (-1,1):
        x=s*.94
        wheel=K.Part(f'wheel_{name}_{"l" if s==1 else "r"}',(x,.714,z),frame);parts.append(wheel)
        carcass=C.lathe([(.35,-.21),(.53,-.25),(.65,-.22),(.678,-.13),(.678,.13),(.65,.22),(.53,.25),(.35,.21),(.35,-.21)],48)
        bmesh.ops.translate(carcass,verts=carcass.verts,vec=G(x,.714,z));wheel.add(rubber,carcass)
        for i in range(24):
            for row in (-1,0,1):
                t=i*math.tau/24+row*.068
                radius=.668 if row==0 else .654
                wheel.add(tread,box(.159,.084,.136,(x+row*.165,.714+radius*math.cos(t),z+radius*math.sin(t)),r=.023,seg=2,
                    rot=K.rot_game(rx=t)@K.rot_game(ry=(row or (-1)**i)*.30,rz=-row*.22)))
        wheel.add(paint,cyl(.381,.395,(x,.714,z),axis='x',seg=48,bevel=.019))
        wheel.add(paint,cyl(.233,.042,(x+s*.204,.714,z),axis='x',seg=36,bevel=.017))
        wheel.add(paint,cyl(.115,.069,(x+s*.232,.714,z),axis='x',seg=28,bevel=.016))
        for j in range(10):
            t=j*math.tau/10
            wheel.add(paint,cyl(.018,.025,(x+s*.227,.714+.173*math.cos(t),z+.173*math.sin(t)),axis='x',seg=6))
        frame.add(weight,K.arc_shell(.80,.57,.19,2.95,.045,(x,.714,z),seg=22))

# Bent lift arms. Articulated tilt parts are separate, not welded into these meshes.
for x in (-.55,.55):
    arm.add(weight,plate([(.51,1.89),(.82,2.08),(1.25,1.92),(2.56,.98),(3.32,.79),(3.38,.58),(3.18,.49),(2.32,.62),(.57,1.61)],.20,x,r=.036))
    arm.add(trim,tube([(x,2.10,.68),(x,2.16,1.01),(x,1.96,1.29),(x,1.51,1.94)],.028))
    front.add(weight,beam((x,.95,1.41),(x,1.30,1.79),.135,.135,r=.02))
    arm.add(chrome,beam((x,1.30,1.79),(x,1.54,2.05),.066,.066,r=.022))
arm.add(weight,box(1.17,.19,.25,(0,1.22,1.94),r=.035))

# L70H general-purpose bucket: shaped rollover, pressed cheeks, rear torque tube
# and replaceable flush edge. Keep the game pickup width, hinge, and lip envelope.
bowl = K.mat('Bucket satin steel', 0x454645, rough=.47, metal=.32)
cheek_mat = K.mat('GP cheek steel', 0x575958, rough=.53, metal=.31)
edge_mat = K.mat('GP cutting steel', 0x797c78, rough=.42, metal=.55)
reinforced = K.mat('GP reinforcement steel', 0x3e4242, rough=.58, metal=.29)

def curve2(a,b,c,d,steps):
    for i in range(steps+1):
        t=i/steps;u=1-t
        yield tuple(u**3*a[k]+3*u*u*t*b[k]+3*u*t*t*c[k]+t**3*d[k] for k in range(2))

# (forward, up): short rolled top, tall back, sweeping heel, shallow floor.
inner=list(curve2((3.408,1.469),(3.479,1.333),(3.504,1.065),(3.511,.793),13))
inner+=list(curve2(inner[-1],(3.522,.426),(3.674,.169),(4.024,.112),28))[1:]
inner+=list(curve2(inner[-1],(4.232,.078),(4.453,.069),(4.710,.059),10))[1:]
outer=[]
for i,(z,y) in enumerate(inner):
    a,b=inner[max(0,i-1)],inner[min(len(inner)-1,i+1)]
    dz,dy=b[0]-a[0],b[1]-a[1];length=math.hypot(dz,dy)
    thickness=.018+.012*(i/len(inner))**3
    outer.append((z+thickness*dy/length,y-thickness*dz/length))
profile=inner+outer[::-1]

def shoulder(x,y):
    return y-.098*max(0,min(1,(abs(x)-.96)/.36))*max(0,min(1,(y-.83)/.639))

sections=[-1.32,-.96,0,.96,1.32]; m=len(profile)
verts=[(x,shoulder(x,y),z) for x in sections for z,y in profile]
faces=[tuple(range(m-1,-1,-1)),tuple(range(4*m,5*m))]
for x in range(4):
    for i in range(m):
        j=(i+1)%m
        faces.append((x*m+i,x*m+j,(x+1)*m+j,(x+1)*m+i))
bucket.add(bowl,skin(verts,faces))

for s in (-1,1):
    x=s*1.334
    # Raked cutting cheek with a distinct swept heel and backed upper corner.
    # Slight nesting within the rolled sheet avoids open cracks at the seam.
    heel=[(z-.003,shoulder(x,y)-.006) for z,y in outer]
    mouth=list(curve2((3.55,1.384),(3.84,1.105),(4.43,.442),(4.698,.066),19))
    outline=[(heel[0][0]-.009,heel[0][1]+.009)]+mouth+[(4.720,.036)]+heel[-2:0:-1]
    bucket.add(cheek_mat,plate(outline,.040,x,r=0))
    bucket.add(reinforced,plate([(3.56,1.354),(3.62,1.303),(4.708,.077),(4.695,.048),(3.58,1.278)],.024,s*1.345,r=.004))
    # Forward edge and heel wear straps are physically separate from the 20–30 mm shell.
    for k in range(3):
        z=3.87+.19*k
        bucket.add(reinforced,plate([(z,.168),(z+.10,.146),(z+.13,.087),(z+.018,.098)],.016,s*1.354,r=.003))
    bucket.add(reinforced,box(.007,.051,.19,(s*1.357,.96,3.70),r=.004))
    lettering(bucket,'VOLVO',(s*1.362,.96,3.70),(s,0,0),.033)
bucket.add(edge_mat,plate([(4.566,.061),(4.693,.062),(4.757,.040),(4.757,.028),(4.566,.024)],2.706,0,r=.004))
for i in range(21):
    bucket.add(reinforced,cyl(.009,.006,(-1.235+i*.1235,.067,4.630),seg=10))
bucket.add(reinforced,box(2.14,.092,.094,(0,1.386,3.428),r=.019))
bucket.add(reinforced,box(1.91,.127,.114,(0,.701,3.538),r=.022))
for x in (-.58,.58):
    # A pair of clevis plates at each lower pin, with a boss inside the arm end.
    for side in (-1,1):
        bucket.add(reinforced,plate([(3.24,.640),(3.24,.728),(3.35,.821),(3.55,.823),(3.58,.585),(3.32,.572)],.047,x+side*.124,r=.008))
    bucket.add(edge_mat,cyl(.061,.307,(x,.69,3.34),axis='x',seg=24,bevel=.008))
for x in (-.126,.126):
    bucket.add(reinforced,plate([(2.832,1.430),(2.856,1.519),(2.945,1.540),(3.40,1.437),(3.48,1.226),
                                 (3.27,1.192),(2.944,1.356),(2.833,1.387)],.055,x,r=.012))
upper=K.Part('gp_upper_pin',(0,.69+.688/.90,3.34-.399/.89),bucket)
parts.append(upper)
upper.add(edge_mat,cyl(.044,.326,(0,.69+.688/.90,3.34-.399/.89),axis='x',seg=24,bevel=.006))
# The runtime uses the same lengths for the two rigid members (+Z from pin to pin).
# Hydraulic sleeve/rod are separate meshes, adjusted along their local Z only.
def member(name,length,width,height,paint_body):
    part=K.Part(name)
    part.add(paint_body,beam((0,0,.039),(0,0,length-.039),width,height,r=.016))
    for z in (0,length):
        part.add(reinforced,cyl(.070,width+.050,(0,0,z),axis='x',seg=24,bevel=.008))
        part.add(edge_mat,cyl(.038,width+.060,(0,0,z),axis='x',seg=20,bevel=.003))
    parts.append(part)
    return part

rocker=member('gp_rocker',.936,.162,.106,reinforced)
rocker.add(reinforced,cyl(.079,.94,(0,0,0),axis='x',seg=24,bevel=.012))
link=member('gp_tilt_link',1.644,.138,.101,reinforced)
sleeve=K.Part('gp_ram_body')
rod=K.Part('gp_ram_rod')
sleeve.add(reinforced,cyl(.065,1,(0,0,.5),axis='z',seg=20,bevel=.013))
rod.add(chrome,cyl(.038,1,(0,0,.5),axis='z',seg=20,bevel=.006))
parts.extend([sleeve,rod])
# Neutral construction display. Unity moves the same named parts to the fitted pins.
for member_part,offset,tilt in [(rocker,(0,1.05,1.67),-47),(link,(0,1.79,2.10),13),
                               (sleeve,(0,1.61,.82),-1),(rod,(0,1.65,1.39),-1)]:
    member_part.empty.location=G(*offset)
    member_part.empty.rotation_euler=K.rot_game(rx=math.radians(tilt)).to_euler()
sleeve.empty.scale.y=.61
rod.empty.scale.y=.44

meshes=[ob for part in parts for ob in part.build()]
# Give a useful opening view in Blender, without adding camera or floor to the asset.
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type=='VIEW_3D':
            view=area.spaces.active
            view.region_3d.view_distance=10
            view.region_3d.view_location=G(0,1.35,.45)
            view.region_3d.view_rotation=(Vector((6,-8,4))).to_track_quat('Z','Y')
            view.shading.color_type='MATERIAL'
            view.overlay.show_extras=False
bpy.context.scene['asset_notes']='L70H-inspired exterior study. Separate articulation frames, arm, bucket, wheels, cab controls and mirror pivots. Not a production dimension drawing.'
for m in bpy.data.materials:
    if m.use_nodes:
        m.diffuse_color=m.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value
blend=Path(opt.get('blend',root/'unity/BlenderSources/volvo_l70h.blend'))
glb=Path(opt.get('out',root/'unity/EnvironmentModels/volvo_l70h.glb'))
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(blend),compress=True)
C.export_glb(str(glb))
print(f'L70H study: {len(meshes)} mesh objects, {sum(len(p.vertices)-2 for o in meshes for p in o.data.polygons)} triangles')
if 'preview' in opt:
    out=Path(opt['preview']);out.mkdir(parents=True,exist_ok=True)
    for name,az,el in [('front',49,12),('rear',215,18)]:
        C.preview(str(out/f'volvo_l70h_{name}.png'),target=G(0,1.35,.65),dist=13,az=az,el=el,size=(1050,700),samples=24,lens=46)
    C.preview(str(out/'volvo_l70h_bucket.png'),target=G(0,.70,3.92),dist=6.6,az=39,el=19,size=(1050,700),samples=32,lens=51)
