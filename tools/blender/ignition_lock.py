"""Build a compact dashboard ignition barrel and inserted key, in metres."""
import math
from pathlib import Path
import sys

import bpy

sys.path.insert(0, str(Path(__file__).resolve().parent))
import common as C
import kit as K

C.reset()
root = Path(__file__).resolve().parents[2] / 'unity'
base = K.Part('ignition_mount')
rotor = K.Part('ignition_rotor', (0,0,.012), base)
polymer = K.mat('Barrel surround', 0x282a2a, rough=.69)
nickel = K.mat('Satin nickel', 0x8b9190, rough=.43, metal=.65)
face = K.mat('Lock face', 0x3a3d3c, rough=.65)
mark = K.mat('Painted index marks', 0xc8c4aa, rough=.61, emit=0xc8c4aa, emit_strength=.12)
key = K.mat('Key head rubber', 0x353937, rough=.71)
base.add(polymer, K.box(.052,.049,.024,(0,0,-.012),r=.009))
base.add(polymer, K.cyl(.023,.009,(0,0,.000),axis='z',seg=32,bevel=.001))
base.add(nickel, K.cyl(.016,.004,(0,0,.005),axis='z',seg=32,bevel=.001))
base.add(face, K.cyl(.0125,.003,(0,0,.007),axis='z',seg=28,bevel=.0006))
# Short index marks on the fixed bezel. No dashboard sign or oversized writing.
for deg, length in [(-34,.004), (0,.0028), (48,.004)]:
    a=math.radians(deg)
    base.add(mark, K.box(.0016,length,.0012,(-math.sin(a)*.019,math.cos(a)*.019,.0048),rot=K.rot_game(rz=a)))
rotor.add(nickel, K.box(.008,.003,.017,(0,0,.016),r=.001))
rotor.add(key, K.box(.024,.014,.010,(0,0,.028),r=.0036))
rotor.add(nickel, K.box(.006,.0014,.001,(.005,0,.033),r=.0003))
for part in [base,rotor]:
    part.build()
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(root/'BlenderSources/ignition_lock.blend'),compress=True)
C.export_glb(str(root/'EnvironmentModels/ignition_lock.glb'))
