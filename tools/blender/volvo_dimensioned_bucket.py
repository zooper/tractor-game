"""Build the standalone bucket study from Tomas's dimensioned PNG.

Blender: +Z up, -Y toward cutting edge. Dimensions are visual, not a coupler spec.
blender -b --python tools/blender/volvo_dimensioned_bucket.py -- --preview /tmp/bucket.png
"""
import math
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))
import common as C
import kit as K

C.reset()
root = C.empty('Volvo GP bucket — dimensioned study')
root['reference'] = 'volvo-bucket-dimensions-46b3de55.png'
root['visual dimensions (m)'] = '3.10 width × 1.50 height × 1.55 depth'
root['fit status'] = 'Standalone study; rear attachment details are illustrative'
folder = Path(__file__).resolve().parents[2] / 'unity' / 'BlenderSources' / 'Concepts'
folder.mkdir(parents=True, exist_ok=True)
steel = K.mat('Rolled steel', 0x515352, .47, .64,
              image=K.grime_image('Original procedural steel wear', 0x515352, .28, seed=19, size=512, mud=False))
cheek = K.mat('Charcoal cheek plate', 0x414240, .61, .48)
edge = K.mat('Machined cutting edge', 0x70706b, .36, .79)
wear = K.mat('Heel wear steel', 0x383937, .58, .55)
bolts = K.mat('Dark fasteners', 0x343530, .43, .76)
yellow = K.mat('Ochre corner paint', 0xcb9d39, .59, .23)


def part(name, bm, mat, smooth=False):
    K.box_uv(bm, 1.65)
    return C.mesh_object(name, bm, mat, parent=root, smooth=smooth)


def mesh(name, verts, faces, material, smooth_faces=()):
    me = bpy.data.meshes.new(name)
    me.from_pydata([K.G(*p) for p in verts], [], faces)
    bm = bmesh.new()
    bm.from_mesh(me)
    bpy.data.meshes.remove(me)
    bm.faces.ensure_lookup_table()
    for i in smooth_faces:
        bm.faces[i].smooth = True
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return part(name, bm, material)


def cubic(p0, p1, p2, p3, steps):
    p0, p1, p2, p3 = map(Vector, (p0, p1, p2, p3))
    return [tuple((1-t)**3*p0 + 3*t*(1-t)**2*p1 + 3*t*t*(1-t)*p2 + t**3*p3)
            for t in (i/steps for i in range(1, steps+1))]


# Long flat loading floor, then a tangent-continuous rolled heel into a raked back.
# Profile pairs are (forward, up), in metres.
inside = [(.74, .055), (.34, .058), (.13, .065)]
inside += cubic(inside[-1], (-.30, .079), (-.61, .29), (-.63, .63), 24)
inside += cubic(inside[-1], (-.654, 1.038), (-.689, 1.28), (-.70, 1.40), 12)
outer = []
for i, (z, y) in enumerate(inside):
    a, b = inside[max(0, i-1)], inside[min(len(inside)-1, i+1)]
    tangent = Vector((b[0]-a[0], b[1]-a[1])).normalized()
    outer.append((z-.023*tangent.y, y+.023*tangent.x))


def half_width(y):
    return 1.514 - .115 * (y/1.4)


loop = inside + outer[::-1]
n = len(loop)
verts = [(s*half_width(y), y, z) for s in (-1, 1) for z, y in loop]
faces = [(i, (i+1)%n, n+(i+1)%n, n+i) for i in range(n)]
faces += [tuple(reversed(range(n))), tuple(range(n, 2*n))]
mesh('01 Rolled bowl — inner and outer steel', verts, faces, steel,
     [i for i in range(n) if i not in (len(inside)-1, n-1)])

# Angled forward edges, full width at the lip and narrower toward the crown.
profile = [(.731, .034)] + outer + [(-.63, 1.465), (-.26, 1.415), (.748, .075)]
# The first outer point already sits at the lip; start at the next point to avoid a fold.
profile = [profile[0]] + profile[2:]
for side, tag in [(-1, 'R'), (1, 'L')]:
    n = len(profile)
    v = [(side*(half_width(y)+offset), y, z) for offset in (-.003, .026) for z, y in profile]
    f = [(i, (i+1)%n, n+(i+1)%n, n+i) for i in range(n)]
    f += [tuple(reversed(range(n))), tuple(range(n, 2*n))]
    mesh(f'02 {tag} tapered gable', v, f, cheek)
    part(f'03 {tag} raked edge stiffener', K.beam((side*1.526, .081, .724),
         (side*1.414, 1.421, -.252), .029, .025, r=.004), edge)
    for i, (z, y, angle) in enumerate([(-.08, .174, -.19), (-.235, .221, -.32), (-.385, .278, -.49)], 1):
        part(f'04 {tag} heel wear plate {i}', K.box(.034, .224, .13,
             (side*(half_width(y)+.024), y, z), r=.018, rot=K.rot_game(rx=angle)), wear)
    part(f'06 {tag} yellow crown corner', K.box(.132, .052, .151,
         (side*1.362, 1.462, -.271), r=.008), yellow)
    # Crown openings are actual spaces between bars, not a transparency texture.
    for i in range(7):
        x = side*(.66 + i*.108)
        part(f'06 {tag} spill guard bar {i+1:02}', K.beam((x, 1.429, -.253),
             (x*.95, 1.397, -.604), .021, .024, r=.003), edge)
    # Brackets suggest the hidden rear hardware. Their locations are not a fitting datum.
    part(f'07 {tag} rear cheek bracket', K.plate([(-.729,.51),(-.698,.46),(-.638,.51),
         (-.690,.99),(-.715,1.08),(-.729,1.015)], .075, side*.53, r=.004), cheek)
    for i,y in enumerate((.58,.94),1):
        part(f'07 {tag} lug collar {i}', K.cyl(.030, .094, (side*.53,y,-.700),
             axis='x', seg=28, bevel=.003), wear)

part('05 Full-width replaceable cutting edge', K.box(3.10, .044, .162, (0, .022, .739), r=.006), edge)
part('05 Cutting edge seat', K.box(3.04, .022, .121, (0, .051, .690), r=.004), cheek)
for i in range(19):
    part(f'05 Cutting edge bolt {i+1:02}', K.cyl(.020, .014, ((i-9)*.159,.053,.745),
         seg=6, bevel=.0015), bolts)
part('06 Spill guard front crossmember', K.box(2.803, .055, .068, (0, 1.422, -.247), r=.007), cheek)
part('06 Spill guard rear crossmember', K.box(2.76, .063, .067, (0, 1.414, -.624), r=.007), cheek)
part('06 Raised center crown', K.box(1.19, .076, .378, (0, 1.462, -.441), r=.011), cheek)
# The back rail also defines the furthest rear point of the 1.55 m envelope.
part('07 Back reinforcement rail', K.box(2.08, .108, .070, (0, .87, -.695), r=.007), wear)

bpy.context.view_layer.update()
objects = [root, *root.children_recursive]
pts = [o.matrix_world @ v.co for o in objects if o.type == 'MESH' for v in o.data.vertices]
extent = tuple(max(q[i] for q in pts)-min(q[i] for q in pts) for i in range(3))
print('Measured model envelope, width / depth / height:', tuple(round(x, 5) for x in extent))
assert all(abs(x-y)<.001 for x,y in zip(extent,(3.10,1.55,1.50))), extent
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(folder/'volvo_gp_dimensioned.blend'), compress=True)
C.export_glb(str(folder/'volvo_gp_dimensioned.glb'), objects=objects)
if 'preview' in C.args():
    C.preview(C.args()['preview'], cam_at=(4.15,-5.55,3.13), look_at=(0,0,.64), lens=53,
              size=(1100,820), samples=32)
