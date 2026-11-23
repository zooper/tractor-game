"""Native loader's separate articulated plow-angle lever."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from cab_and_rink import C,K,materials,export,box,cyl,beam

C.reset(); m=materials()
root=K.Part('plow_control'); lever=K.Part('plow_lever',(0,.023,0),root)
root.add(m['graphite'],box(.075,.027,.095,(0,.014,0),r=.008))
root.add(m['dark'],cyl(.021,.016,(0,.028,0),seg=16,bevel=.004))
lever.add(m['silver'],beam((0,.024,0),(0,.126,-.016),.012,.013,r=.003))
lever.add(m['gold'],box(.030,.032,.033,(0,.131,-.016),r=.009))
export('plow_control',[root,lever])
