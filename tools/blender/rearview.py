"""Painted rear-facing mirror shell with a named optical surface."""
import kit as K

def mirror(parent, side, position, width, height, yaw, shell, glass, arm, style=None):
    import math
    x,y,z=position
    name='mirror_left' if side>0 else 'mirror_right'
    p=K.Part(name+'_housing',position,parent)
    from mathutils import Vector
    n=Vector((math.sin(yaw),0,-math.cos(yaw))); u=Vector((-math.cos(yaw),0,-math.sin(yaw))); v=Vector((0,1,0))
    position=Vector(position)
    p.add(shell,K.oriented_box(position,n,u,v,width+.026,height+.026,.055,r=.018))
    if style is None:
        p.add(shell,K.tube([arm,(x,y+height*.46,z),(x,y+height*.37,z)],.015,seg=10))
    else:
        ax,ay,az=arm
        if style=='truck':
            # Twin West Coast arms and a vertical hinge on the door pillar.
            p.add(shell,K.box(.046,.43,.11,(ax,ay-.19,az),r=.012))
            for f in [.40,-.40]:
                yy=y+height*f
                p.add(shell,K.tube([(ax,yy,az),(ax+side*.22,yy,az+.018),(x,yy,z)],.018,seg=12))
        else:
            # Bolt-on pillar hinge and a cranked tubular arm.
            p.add(shell,K.box(.066,.15,.115,arm,r=.014))
            p.add(shell,K.cyl(.035,.115,arm,seg=16,bevel=.007))
            p.add(shell,K.tube([arm,(ax+side*.17,ay,az+.025),(x,y+height*.47,z),(x,y+height*.36,z)],.019,seg=12))
        p.add(shell,K.cyl(.026,height*.89,(x,y,z+.024),seg=14,bevel=.005))
    p.build()
    face=K.Part(name,tuple(position[i]+n[i]*.029 for i in range(3)),p)
    face.add(glass,K.quad(position,n,u,v,width,height,lift=.029),keep_uv=True)
    face.build()
