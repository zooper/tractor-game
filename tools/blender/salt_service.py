"""Native municipal salt tools: editable V-plow and covered salt bay."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from cab_and_rink import C,K,materials,export,box,beam
from math import radians

C.reset(); m=materials(); p=K.Part('salt_blade'); orange=K.mat('burnt orange enamel',0xc75a29)
p.add(m['graphite'],box(.80,.36,.32,(0,.08,-.41),r=.043))
for s in (-1,1):
    p.add(m['graphite'],beam((s*.29,.02,-.40),(s*1.16,-.08,.03),.13,.17,r=.021))
p.add(orange,K.arc_shell(.64,3.20,radians(-32),radians(38),.11,(0,.11,-.70),seg=28))
p.add(m['silver'],box(3.24,.13,.16,(0,-.25,-.07),r=.016))
for x in (-1.52,1.52): p.add(m['gold'],box(.075,.47,.10,(x,.07,.016),r=.023))
export('salt_blade',[p])
C.reset(); m=materials(); p=K.Part('salt_bay'); board=K.mat('treated timber',0x887459)
p.add(m['graphite'],box(3.45,.13,2.85,(0,.025,0),r=.05))
for s in (-1,1):
    for j in range(4): p.add(board,box(.13,.18,2.77,(s*1.57,.19+j*.18,0),r=.018))
for j in range(4): p.add(board,box(3.10,.18,.14,(0,.19+j*.18,-1.32),r=.018))
for x in (-1.57,1.57):
    for z in (-1.33,1.29): p.add(m['graphite'],box(.164,.96,.165,(x,.51,z),r=.025))
export('salt_bay',[p])
