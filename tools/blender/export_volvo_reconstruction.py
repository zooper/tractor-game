"""Export the verified Falken reconstruction without the studio or references."""
import bpy
import hashlib
from pathlib import Path
import sys
from mathutils import Vector

root = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(Path(__file__).resolve().parent))
import common as C

expected = 'e5ebb6578d63cf1c0658456bcdff9daeefdcc85c267c34296f36db17bc5b3404'
assert hashlib.sha256(Path(bpy.data.filepath).read_bytes()).hexdigest() == expected
spec = ('01 • Chassis and glazed cab', '02 • Wheels and lift linkage', '03 • 3.10 m bucket')
groups = {}
pivots = {'recon_rear':(0,0,0),'recon_front':(0,0,0), 'recon_arm':(0,-1,2.13),
          'approved_gp_form':(0,-2.6,.65), 'recon_wheel':(0,-.42,2.27),
          'recon_beacon':(.43,.67,3.34),'recon_wiper':(.01,-.76,2.12)}
for word,z in [('Front',-1.5),('Rear',1.5)]:
    for side,x in [('left',-1.12),('right',1.12)]:
        pivots['recon_' + word.lower() + '_' + side]=(x,z,.84)


def role(o, i):
    n=o.name
    if i==2: return 'approved_gp_form'
    if i==0:
        if n.startswith(('Steering wheel rim','Steering wheel spoke')): return 'recon_wheel'
        if n.startswith('Amber beacon lens'): return 'recon_beacon'
        if n.startswith('Windscreen wiper'): return 'recon_wiper'
        if n.startswith(('Front arched','Front axle','Lift-work lamp','Articulation steering cylinder rod')) or n=='Axle': return 'recon_front'
        return 'recon_rear'
    for wheel in ('Front left','Front right','Rear left','Rear right'):
        if n.startswith(wheel+' •'): return 'recon_'+wheel.lower().replace(' ','_')
    if n.startswith('Front •'): return 'recon_front'
    if n.startswith('Rear •'): return 'recon_rear'
    if n.startswith(('Lift hydraulic cylinder','Tilt connecting link','Tilt hydraulic ram','Central rocker','Rocker •')):
        return { 'Lift hydraulic cylinder':'recon_lift', 'Tilt connecting link':'recon_tilt_link',
                 'Tilt hydraulic ram':'recon_tilt_ram', 'Central rocker':'recon_rocker','Rocker •':'recon_rocker'}[next(k for k in ('Lift hydraulic cylinder','Tilt connecting link','Tilt hydraulic ram','Central rocker','Rocker •') if n.startswith(k))]
    return 'recon_arm'

source = [(o,i) for i,n in enumerate(spec) for o in bpy.data.collections[n].objects if o.type in {'MESH','FONT','CURVE'}]
export = C.empty('volvo_l70h_falken')
deps = bpy.context.evaluated_depsgraph_get()
for o,i in source:
    role_name=role(o,i)
    mesh=bpy.data.meshes.new_from_object(o.evaluated_get(deps), depsgraph=deps)
    mesh.transform(o.matrix_world)
    b=bpy.data.objects.new(o.name+' · export',mesh)
    bpy.context.collection.objects.link(b)
    groups.setdefault(role_name,[]).append(b)
for name, objects in groups.items():
    bpy.ops.object.select_all(action='DESELECT')
    for o in objects: o.select_set(True)
    ob=objects[0];bpy.context.view_layer.objects.active=ob
    if len(objects)>1:bpy.ops.object.join()
    pos=Vector(pivots.get(name,(0,0,0)))
    for v in ob.data.vertices:v.co-=pos
    parent=C.empty(name,pos,parent=export)
    ob.name=name+'_materials';ob.parent=parent
print('Source model objects:',len(source),'export groups:',sorted(groups))
C.export_glb(str(root/'unity/EnvironmentModels/volvo_l70h_falken.glb'),objects=[export,*export.children_recursive])
