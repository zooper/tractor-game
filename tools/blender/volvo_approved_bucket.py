"""Append only the approved GP model, preserving the original mesh data and modifiers.
Usage: blender -b -P tools/blender/volvo_approved_bucket.py -- --source FILE [--compare DIR]
"""
import math
from pathlib import Path
import sys
import bpy
from mathutils import Vector
sys.path.insert(0,str(Path(__file__).resolve().parent))
import common as C
import kit as K

opt=C.args()
root=Path(__file__).resolve().parents[2]/'unity'
source=opt['source']
C.reset()
with bpy.data.libraries.load(source) as (src,dst):
    dst.objects=[n for n in src.objects if n[:2] in {'01','02','03','04','05','06'} and ' · ' in n]
assert len(dst.objects)==20 and all(o and o.type=='MESH' for o in dst.objects)
form=C.empty('approved_gp_form')
for obj in dst.objects:
    bpy.context.collection.objects.link(obj);obj.parent=form

# Mount geometry is authored independently in fitted bucket-joint metres.
mount=K.Part('approved_gp_mount')
pin=K.Part('approved_upper_pin',(0,.541,-.253),mount)
mat=K.mat('GP cast brackets',0x44484a,rough=.57,metal=.32)
steel=K.mat('GP pin steel',0x818786,rough=.41,metal=.61)
chrome=K.mat('GP ground rod',0x9da5a6,rough=.29,metal=.82)
for x in (-.48,.48):
    for side in (-1,1):
        mount.add(mat,K.plate([(-.205,-.105),(-.222,.017),(-.155,.085),(-.060,.075),(-.073,-.13)],.039,x+side*.096,r=.009))
    mount.add(steel,K.cyl(.057,.242,(x,-.024,-.150),axis='x',seg=24,bevel=.006))
for x in (-.090,.090):
    mount.add(mat,K.plate([(-.312,.515),(-.286,.574),(-.222,.584),(.006,.447),(.009,.355),(-.170,.424)],.041,x,r=.007))
pin.add(steel,K.cyl(.043,.236,(0,.541,-.253),axis='x',seg=24,bevel=.005))
mount.add(mat,K.box(1.12,.095,.052,(0,-.045,-.122),r=.013))

def member(name,length,width):
    part=K.Part(name)
    part.add(mat,K.beam((0,0,.042),(0,0,length-.042),width,.102,r=.019))
    for z in (0,length):
        part.add(mat,K.cyl(.064,width+.038,(0,0,z),axis='x',seg=24,bevel=.006))
        part.add(steel,K.cyl(.032,width+.057,(0,0,z),axis='x',seg=20,bevel=.004))
    return part
rocker=member('approved_rocker',.836,.205)
rocker.add(mat,K.cyl(.067,.99,(0,0,0),axis='x',seg=24,bevel=.010))
link=member('approved_tilt_link',.940,.155)
sleeve=K.Part('approved_ram_body'); rod=K.Part('approved_ram_rod')
sleeve.add(mat,K.cyl(.068,1,(0,0,.5),axis='z',seg=24,bevel=.012))
rod.add(chrome,K.cyl(.035,1,(0,0,.5),axis='z',seg=20,bevel=.006))
for part in (mount,pin,rocker,link,sleeve,rod):part.build()
# Keep the editable form and mounts in their own collections. Detached link meshes
# remain independently editable and become animated parts when imported in Unity.
for title,objs in [('Approved form (no edits)',[form,*dst.objects]),('Native mounts and pinned linkage',[p.empty for p in (mount,pin,rocker,link,sleeve,rod)])]:
    coll=bpy.data.collections.new(title);bpy.context.scene.collection.children.link(coll)
    for o in objs:
        for previous in list(o.users_collection):previous.objects.unlink(o)
        coll.objects.link(o)
        for child in list(o.children):
            if child.type=='MESH' and child not in dst.objects:
                for previous in list(child.users_collection):previous.objects.unlink(child)
                coll.objects.link(child)
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'BlenderSources/volvo_gp_approved.blend'),compress=True)
C.export_glb(str(root/'EnvironmentModels/volvo_gp_approved.glb'))
if 'compare' in opt:
    from hashlib import sha256
    import struct
    def shape(o):
        deps=bpy.context.evaluated_depsgraph_get();mesh=o.evaluated_get(deps).data
        return sha256(b''.join(struct.pack('fff',*v.co) for v in mesh.vertices)).hexdigest()
    path=Path(opt['compare']);path.mkdir(parents=True,exist_ok=True)
    expected={o.name:shape(o) for o in sorted(dst.objects,key=lambda o:o.name)}
    # Re-import the delivered GLB and register its evaluated surfaces back to the approved source.
    # Render both using the supplied oblique camera + studio, never stored in the production asset.
    bpy.ops.wm.open_mainfile(filepath=source)
    originals=[o for o in bpy.context.scene.objects if o.name in expected]
    assert len(originals)==20 and all(shape(o)==expected[o.name] for o in originals)
    sc=bpy.context.scene;sc.camera=next(o for o in sc.objects if o.type=='CAMERA' and o.name.startswith('Framifrån'))
    sc.render.resolution_percentage=55;sc.cycles.samples=24
    sc.render.filepath=str(path/'approved_source.png');bpy.ops.render.render(write_still=True)
    for ob in originals:ob.hide_render=True
    bpy.ops.import_scene.gltf(filepath=str(root/'EnvironmentModels/volvo_gp_approved.glb'))
    imported=next(o for o in bpy.context.scene.objects if o.name=='approved_gp_form')
    assert len(imported.children)==20
    # Hide only newly imported mounting pieces and neutral linkage study meshes.
    for ob in bpy.context.scene.objects:
        if ob.name.startswith('approved_') and ob!=imported:
            ob.hide_render=True
            for child in ob.children_recursive:child.hide_render=True
    sc.render.filepath=str(path/'integrated_glb_same_camera.png');bpy.ops.render.render(write_still=True)
    print('Approved objects: 20 evaluated geometry hashes identical before glTF export; GLB form has 20 mesh objects.')
