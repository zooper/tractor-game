"""Build the native winter environments from the web map footprints (metres).

blender -b --factory-startup -P tools/blender/winter_towns.py
Use -- kvarnby or -- paulus_hook to rebuild only one environment.
"""
import bpy
import json
import math
import random
import sys
from collections import defaultdict
from pathlib import Path
from mathutils import Vector
from mathutils.geometry import tessellate_polygon

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / 'unity/EnvironmentModels'
SNOW = 0xEDF4FA
TRIM = 0xE9E3D7
STONE = 0x716E69
ROOF = 0x363538
IRON = 0x374752
BLUE = 0x244462
RED = 0xA92C30
WOOD = 0x624333
LAMP = 0xFFD79B
PANE = 0x405A6C
WARM = 0xD4A267
WHITE = 0xF5F0E4
STYLE = dict(red=0x9B3B30, yellow=0xDAB66D, white=0xE6DFCB, grey=0xA1ADB4,
             green=0x879982, ochre=0xC49C67, brick=0x985441, church=0xEBE5D9,
             tower=0xEBE5D9, shop=0xE4DED0, fire=0xA9342B, depot=0x687D83)


def linear(c):
    c /= 255
    return c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4


def tint(c, f):
    return sum(min(255, round(((c >> n) & 255) * f)) << n for n in (16, 8, 0))


def coords(p):
    return list(zip(p[::2], p[1::2]))


def frame(a, b):
    dx, dz = b[0] - a[0], b[1] - a[1]
    length = math.hypot(dx, dz)
    return (dx / length, dz / length), length


class Town:
    def __init__(self):
        self.batches = defaultdict(lambda: ([], [], []))
        self.group = 'Town'
        self.rng = random.Random(719)

    def face(self, p, color, up=False):
        x, z = (sum(q[i] for q in p) / len(p) for i in (0, 2))
        key = (self.group, 0, 0) if self.group != 'Town' else (self.group, math.floor(x / 64), math.floor(z / 64))
        v, faces, colors = self.batches[key]
        n = len(v)
        vs = [Vector((x, -z, y)) for x, y, z in p]
        if up and (vs[1] - vs[0]).cross(vs[2] - vs[0]).z < 0:
            vs.reverse()
        v.extend(vs)
        if len(vs) > 4:
            # Blender tessellation preserves notches in GIS footprints.
            ids = {tuple(q): n + i for i, q in enumerate(vs)}
            for tri in tessellate_polygon([vs]):
                faces.append(tuple(n + q if isinstance(q, int) else ids[tuple(q)] for q in tri))
                colors.append(color)
        else:
            faces.append(tuple(range(n, n + len(vs))))
            colors.append(color)

    def box(self, x, y, z, w, h, d, col, axis=(1, 0)):
        ex, ez = axis
        p = [(x + a * ex - b * ez, z + a * ez + b * ex) for a, b in
             [(-w/2, -d/2), (w/2, -d/2), (w/2, d/2), (-w/2, d/2)]]
        self.shell(p, y - h/2, y + h/2, col, col)
        self.face([(a, y - h/2, b) for a, b in p], col)

    def shell(self, p, lo, hi, c, cap=None):
        if sum(a[0]*b[1]-b[0]*a[1] for a,b in zip(p,p[1:]+p[:1])) < 0:
            p = p[::-1]
        for (x,z),(u,v) in zip(p,p[1:]+p[:1]):
            self.face([(u,lo,v),(x,lo,z),(x,hi,z),(u,hi,v)], c)
        if cap is not None:
            self.face([(x,hi,z) for x,z in p], cap, up=True)

    def beam(self, a, b, w, col):
        va, vb = Vector(a), Vector(b)
        axis = (vb-va).normalized()
        e = axis.cross(Vector((0,1,0)) if abs(axis.y)<.98 else Vector((1,0,0))).normalized()*w/2
        f = axis.cross(e).normalized()*w/2
        ring = [e+f,-e+f,-e-f,e-f]
        for i in range(4):
            j = (i+1)%4
            self.face([va+ring[i], va+ring[j], vb+ring[j], vb+ring[i]],col)
        self.face([va+r for r in reversed(ring)],col)
        self.face([vb+r for r in ring],col)

    def sign(self, label, x, y, z, width, height, axis=(1,0), col=BLUE):
        # Local -Z faces the viewer; lettering is real geometry, not an external font download.
        ex, ez = axis
        self.box(x,y,z,width,height,.12,col,axis)
        cu = bpy.data.curves.new('Sign lettering','FONT')
        cu.body, cu.align_x, cu.align_y, cu.resolution_u = label, 'CENTER','CENTER', 2
        ob = bpy.data.objects.new('Sign lettering',cu)
        bpy.context.collection.objects.link(ob)
        bpy.context.view_layer.update()
        deps = bpy.context.evaluated_depsgraph_get()
        mesh = bpy.data.meshes.new_from_object(ob.evaluated_get(deps))
        if mesh.vertices:
            scale = min(height*.72/max(ob.dimensions.y,.01),width*.92/max(ob.dimensions.x,.01))
            for poly in mesh.polygons:
                self.face([(x-mesh.vertices[i].co.x*scale*ex+.066*ez,
                            y+mesh.vertices[i].co.y*scale,
                            z-mesh.vertices[i].co.x*scale*ez-.066*ex) for i in reversed(poly.vertices)],WHITE)
        bpy.data.meshes.remove(mesh)
        bpy.data.objects.remove(ob,do_unlink=True)
        bpy.data.curves.remove(cu)

    def building(self,b,village):
        p = coords(b['p'])
        lo, hi = b.get('b', -.12), b['h']
        st = b.get('st','')
        col = STYLE.get(st, self.rng.choice([0x967469,0xB4ADA1,0x8D827B,0xA18F7A,0x9B6554]))
        tower = not village and hi - lo > 55
        if tower: col = self.rng.choice([0x677F8D,0x647D8E,0x788995])
        if st == 'depot':
            self.depot(p,hi,col)
            return
        self.shell(p,lo,hi,col,None if b.get('roof')=='gable' else SNOW)
        if village and b.get('roof')=='gable': self.gable(p,hi,b.get('pitch',31),col,st)
        elif hi-lo > 2:
            for a,t in zip(p,p[1:]+p[:1]):
                if a==t: continue
                ax,l=frame(a,t)
                self.box((a[0]+t[0])/2,hi+.11,(a[1]+t[1])/2,l,.26,.22,tint(col,.86),ax)
                self.box((a[0]+t[0])/2,hi+.27,(a[1]+t[1])/2,l,.10,.30,SNOW,ax)
        if hi-lo < 2: return
        ccw = sum(a[0]*t[1]-t[0]*a[1] for a,t in zip(p,p[1:]+p[:1])) > 0
        if not ccw: p.reverse()
        for j,(a,t) in enumerate(zip(p,p[1:]+p[:1])):
            if a==t: continue
            (ex,ez),length=frame(a,t)
            def detail(u,y,w,h,dep,c,out=0):
                if tower:
                    self.face([(a[0]+ex*(u+du)+ez*(out+dep/2),y+dy,a[1]+ez*(u+du)-ex*(out+dep/2))
                               for du,dy in [(w/2,-h/2),(-w/2,-h/2),(-w/2,h/2),(w/2,h/2)]],c)
                else: self.box(a[0]+ex*u+ez*out,y,a[1]+ez*u-ex*out,w,h,dep,c,(ex,ez))
            bays=max(1,round(length/(3.4 if village else 4.8 if tower else 4.2)))
            floors=max(1,round((hi-lo)/3.3))
            step=(hi-lo)/floors
            detail(length/2,lo+.25,length,.63,.13,STONE if village else tint(col,.75),.02)
            if village and st not in ('shop','church','tower','brick','ochre'):
                detail(.08,(lo+hi)/2,.15,hi-lo,.13,TRIM,.03)
                for i in range(1, int(length/.38)):
                    detail(i*.38,(lo+hi)/2,.024,hi-lo,.035,tint(col,.82),.006)
            for k in range(floors):
                y=lo+(k+.55)*step
                if tower or not village:
                    detail(length/2,lo+k*step+.20,length,.12 if tower else .19,.10,tint(col,.78 if tower else 1.21),.023)
                for i in range(bays):
                    u=(i+.5)*length/bays
                    door = village and k==0 and j==2 and i==bays//2 and st!='tower'
                    w=min(length/bays*.74,2.7 if tower or st=='shop' else 1.48)
                    if w<.3: continue
                    if door:
                        dh=min(hi-lo-.3,2.2 if st!='fire' else 2.7)
                        detail(u,lo+dh/2,w+.18,dh,.12,TRIM,.045)
                        detail(u,lo+dh/2,w,dh-.15,.10,RED if st=='fire' else BLUE,.086)
                        detail(u,lo+dh*.68,w*.67,.45,.05,PANE,.15)
                        detail(u,lo+.18,w+.34,.30,.68,STONE,.31)
                        continue
                    if st=='tower': continue
                    h=min(step*.7,2.15 if st=='church' else 1.55 if village else 2.15)
                    detail(u,y,w+.14,h+.14,.105,tint(col,.77) if tower else TRIM,.042)
                    pane = WARM if self.rng.random() < (.21 if village else .08) else self.rng.choice([PANE,0x4A6576,0x324756])
                    detail(u,y,w,h,.034,pane,.103)
                    if village:
                        detail(u,y,.057,h,.04,TRIM,.133)
                        detail(u,y+h*.19,w,.046,.04,TRIM,.133)
                    if not tower: detail(u,y-h*.5-.065,w+.27,.075,.22,SNOW,.10)
        if st == 'tower':
            x=sum(a for a,b in p)/len(p); z=sum(b for a,b in p)/len(p)
            top=hi+5.4
            for a,b in zip(p,p[1:]+p[:1]):
                self.face([(a[0],hi,a[1]),(b[0],hi,b[1]),(x,top,z)],ROOF,up=True)
                (ex,ez),_=frame(a,b); u=(a[0]+b[0])/2+ez*.09; v=(a[1]+b[1])/2-ex*.09
                self.disc(u,hi-2.1,v,1.0,(ex,ez),ROOF)
                self.disc(u+ez*.017,hi-2.1,v-ex*.017,.87,(ex,ez),TRIM)
                self.box(u+ez*.032,hi-1.83,v-ex*.032,.075,.65,.028,IRON,(ex,ez))
                self.beam((u+ez*.045,hi-2.1,v-ex*.045),(u+ez*.045+ex*.47,hi-2.35,v-ex*.045+ez*.47),.06,IRON)
            self.beam((x,top,z),(x,top+1.3,z),.075,0xBE964C)
            self.beam((x-.38,top+.89,z),(x+.38,top+.89,z),.075,0xBE964C)

    def disc(self,x,y,z,r,axis,c):
        ex,ez=axis
        self.face([(x+ex*r*math.cos(a*math.tau/20),y+r*math.sin(a*math.tau/20),z+ez*r*math.cos(a*math.tau/20)) for a in range(20)],c)

    def gable(self,p,hi,pitch,col,st):
        if len(p)!=4: return
        if math.dist(p[0],p[1]) < math.dist(p[1],p[2]): p=p[1:]+p[:1]
        ax,length=frame(p[0],p[1]); _,depth=frame(p[1],p[2]); x=sum(a for a,b in p)/4; z=sum(b for a,b in p)/4
        ex,ez=ax
        def pt(u,y,v): return (x+ex*u-ez*v,y,z+ez*u+ex*v)
        rise=depth/2*math.tan(math.radians(pitch)); l=length/2; d=depth/2
        for s in [-1,1]:
            a,b,c=pt(s*l,hi,-d),pt(s*l,hi,d),pt(s*l,hi+rise,0)
            self.face([b,a,c] if s<0 else [a,b,c],col)
            self.beam(a,c,.14,TRIM); self.beam(b,c,.14,TRIM)
            self.beam(pt(-l-.35,hi-.05,s*(d+.32)),pt(l+.35,hi-.05,s*(d+.32)),.15,ROOF)
            for off,mat,over in [(0,ROOF,.37),(.115,SNOW,.30)]:
                self.face([pt(-l-over,hi+off,s*(d+over)),pt(l+over,hi+off,s*(d+over)),pt(l+over,hi+rise+off,0),pt(-l-over,hi+rise+off,0)],mat,up=True)
            self.beam(pt(-l-.29,hi+.11,s*(d+.30)),pt(l+.29,hi+.11,s*(d+.30)),.16,SNOW)
        if st not in ('depot','church'):
            a,_,b=pt(l*.40,0,d*.30)
            self.box(a,hi+rise*.76,b,.72,1.7,.77,0x844E40,ax)
            self.box(a,hi+rise*.76+.89,b,.86,.12,.89,SNOW,ax)
        elif st=='depot':
            for j in [-1,0,1]:
                a,_,b=pt(j*l*.54,0,0)
                self.box(a,hi+rise+.25,b,1.1,.65,1.8,IRON,ax)
                self.box(a,hi+rise+.61,b,1.33,.12,2.1,SNOW,ax)

    def depot(self,p,hi,col):
        east=max(x for x,z in p); west=min(x for x,z in p)
        z0=min(z for x,z in p); z1=max(z for x,z in p); z=(z0+z1)/2
        length=z1-z0; depth=east-west
        self.box(east,hi/2,z,.30,hi,length,col)
        for zz in [z0,z1]: self.box((east+west)/2,hi/2,zz,depth,hi,.30,col)
        self.box(west,(hi+4.8)/2,z,.30,hi-4.8,length,col)
        pitch=length/4; pier=pitch-6.8
        for i in range(5):
            w=pier if 0<i<4 else pier/2
            zz=z0+i*pitch+(w/2 if i==0 else -w/2 if i==4 else 0)
            self.box(west,2.4,zz,.30,4.8,w,col)
        for i in range(4):
            zz=z0+(i+.5)*pitch
            for q in [-1,1]: self.box(west-.06,2.4,zz+q*3.47,.28,4.8,.13,IRON)
            self.box((west+east)/2,5.45,zz,5.75,.075,.29,LAMP)
        for yy in [5.08,6.34]: self.box(west-.19,yy,z,.10,.12,length,IRON)
        self.sign('KOMMUNFÖRRÅDET',west-.24,5.77,z,8.7,.83,(0,-1))
        self.group='DepotRoof'
        self.gable(p,hi,14,col,'depot')
        self.group='Town'
        self.group='DepotDoorPanel'
        self.box(0,0,0,.12,.455,6.8,TRIM)
        self.box(-.068,-.166,0,.028,.035,6.66,IRON)
        self.box(-.074,.13,0,.033,.047,6.66,0xFAF5E9)
        self.group='Town'

    def cone(self,x,y,z,r,h,c,c2=None,n=9,irregular=False):
        ring=[]
        for i in range(n):
            a=i*math.tau/n; rr=r*(self.rng.uniform(.95,1.05) if irregular else 1)
            ring.append((x+math.cos(a)*rr,y+(self.rng.uniform(-.08,.08) if irregular else 0),z+math.sin(a)*rr))
        self.face(ring,c)
        for i in range(n): self.face([ring[i],(x+.08*r,y+h,z),(ring[(i+1)%n])],c if not c2 or i%3 else c2)

    def tree(self,x,z,s,spruce,y=.13,holiday=False):
        if spruce:
            self.box(x,y+1.8*s,z,.23*s,3.6*s,.24*s,WOOD)
            for i,(yy,r,h) in enumerate([(1.3,1.61,3.5),(2.4,1.40,3.1),(3.45,1.13,2.7),(4.55,.82,2.4),(5.55,.56,1.75)]):
                self.cone(x,y+yy*s,z,r*s,h*s,0x315446,0x436459,irregular=True)
                self.cone(x-.025*s,y+(yy+.32)*s,z,r*.96*s,h*.99*s,SNOW,0xBCCDD6,irregular=True)
                if holiday:
                    for j in range(9):
                        a=(j+i*.3)*math.tau/9
                        self.box(x+math.cos(a)*r*s,y+(yy+.18)*s,z+math.sin(a)*r*s,.105,.12,.107,[LAMP,RED,0x6499BA][j%3])
            if holiday: self.cone(x,y+7.05*s,z,.28*s,.72*s,0xF2BD52,n=5)
        else:
            top=(x+.23*s,y+s*6.9,z+.16*s)
            self.beam((x,y,z),top,.18*s,TRIM)
            for i in range(9):
                a=i*2.399; r=self.rng.uniform(.7,1.8)*s; yy=y+s*(2.4+i*.43)
                root=(x+.1*s,yy,z+.08*s); tip=(x+math.cos(a)*r,yy+1.5*s,z+math.sin(a)*r)
                self.beam(root,tip,.065*s,0xA0A299)
                self.beam(tip,(tip[0]+.38*s*math.cos(a+.65),tip[1]+.6*s,tip[2]+.38*s*math.sin(a+.65)),.030*s,ROOF)
                self.box(x+.08*s,yy,z+.065*s,.198*s,.052*s,.195*s,ROOF)

    def run(self,a,b,y,w,h,c):
        ax,l=frame(a,b)
        self.box((a[0]+b[0])/2,y,(a[1]+b[1])/2,l,h,w,c,ax)

    def lamp(self,x,z,axis=(1,0),h=5.5):
        ex,ez=axis
        self.beam((x,.14,z),(x,h-.6,z),.105,IRON)
        self.beam((x,h-.6,z),(x+ex*.84,h,z+ez*.84),.09,IRON)
        self.box(x+ex*.9,h,z+ez*.9,.51,.15,.24,IRON,axis)
        self.box(x+ex*.91,h-.081,z+ez*.91,.36,.04,.18,LAMP,axis)
        self.box(x,.32,z,.24,.44,.24,STONE)

    def rink(self,r):
        x,z=r['x'],r['z']; a,b=x-r['w']/2,x+r['w']/2; c,d=z-r['d']/2,z+r['d']/2
        for u,v in [((a,c),(b,c)),((a,d),(b,d)),((a,c),(a,d)),((b,c),(b,r['gate0'])),((b,r['gate1']),(b,d))]:
            self.run(u,v,.72,.13,1.15,WHITE)
            self.run(u,v,1.22,.18,.14,RED)
            self.run(u,v,.23,.17,.15,0xC19A52)
            ax,l=frame(u,v)
            for i in range(1,math.ceil(l/2.5)):
                self.box(u[0]+ax[0]*i*2.5,.72,u[1]+ax[1]*i*2.5,.075,1.08,.20,0xBAC4C9,ax)
        self.sign('ISBANAN',b+.11,1.60,(d+r['gate1'])/2,2.9,.70,(0,1))
        for u in [a-.8,b+.8]:
            for v in [c-.8,d+.8]: self.lamp(u,v,(1 if u<a else -1,0),7.6)
        for s in [-1,1]:
            gx=x+s*(r['w']/2-2.2)
            for offset in [-.9,.9]:
                self.beam((gx,.16,z+offset),(gx,1.36,z+offset),.062,RED)
                self.beam((gx,.18,z+offset),(gx+.72*s,.18,z+offset),.046,RED)
                self.beam((gx+.72*s,.18,z+offset),(gx+.72*s,1.05,z+offset),.044,RED)
                self.beam((gx,1.36,z+offset),(gx+.72*s,1.05,z+offset),.045,RED)
                for i in range(1,5):
                    t=i/5
                    self.beam((gx+t*s*.72,.18,z+offset),(gx+t*s*.72,1.36-t*.31,z+offset),.011,WHITE)
            self.beam((gx,1.36,z-.9),(gx,1.36,z+.9),.062,RED)
            for j in range(16):
                v=z-.9+.12*j
                self.beam((gx,1.36,v),(gx+.72*s,1.05,v),.011,WHITE)
                self.beam((gx+.72*s,1.05,v),(gx+.72*s,.18,v),.011,WHITE)
            for j in range(8):
                y=.18+j*.12
                self.beam((gx+.72*s,y,z-.9),(gx+.72*s,y,z+.9),.011,WHITE)

    def props(self,data):
        for p in data['props']:
            x,z,key=p['x'],p['z'],p['t']; a=p.get('yaw',0); ax=(math.cos(a),math.sin(a))
            if key=='xmas': self.tree(x,z,1.38,True,holiday=True)
            elif key=='snowman':
                for y,r,h in [(.40,.46,.69),(.92,.34,.48),(1.29,.25,.33)]: self.cone(x,y,z,r,h,SNOW,0xC8D9E3,10)
                self.box(x,1.61,z,.41,.10,.41,IRON); self.box(x,1.72,z,.29,.21,.29,IRON)
                self.box(x,1.39,z+.21,.07,.07,.23,0xD98132)
            elif key=='mailbox':
                self.box(x,.54,z,.09,.86,.09,WOOD,ax); self.box(x,1.08,z,.37,.36,.28,self.rng.choice([BLUE,0x465948,RED]),ax)
                self.box(x,1.27,z,.39,.075,.33,SNOW,ax)
            elif key=='grave':
                self.box(x,.34,z,.65,.36,.33,STONE,ax); self.box(x,.71,z,.50,.60,.18,STONE,ax); self.box(x,1.04,z,.52,.085,.22,SNOW,ax)
            elif key=='canopy':
                self.box(x,4.47,z,p['w'],.49,p['d'],WHITE); self.box(x,4.57,z,p['w']+.08,.17,p['d']+.08,RED)
                self.box(x,4.78,z,p['w']+.12,.13,p['d']+.12,SNOW)
                self.sign('KVARNBY MACK',x,4.48,z-p['d']/2-.11,5,.38,(1,0),RED)
            elif key=='post': self.box(x,2.28,z,.44,4.32,.44,IRON)
            elif key=='pump':
                self.box(x,.46,z,1.29,.27,1.1,STONE); self.box(x,1.21,z,.79,1.33,.45,RED)
                self.box(x,1.61,z-.23,.65,.44,.04,WHITE); self.box(x,1.59,z-.26,.40,.20,.04,PANE)
                self.beam((x+.41,1.40,z),(x+.63,.59,z),.059,IRON)
                self.beam((x+.63,.59,z),(x+.69,1.23,z-.17),.059,IRON)
            elif key=='pylon':
                self.box(x,2.4,z,.27,4.6,.27,IRON)
                self.sign('MACK',x,4.7,z,1.64,.79,col=RED)
            elif key=='busstop':
                for dx in [-1.65,1.65]:
                    for dz in [-.65,.65]: self.box(x+dx,1.32,z+dz,.1,2.46,.12,IRON)
                    self.box(x+dx,1.48,z,.052,1.90,1.20,0x90AAB4)
                self.box(x,1.48,z+.65,3.35,1.92,.058,0x90AAB4)
                self.box(x,2.62,z,3.62,.14,1.55,BLUE); self.box(x,2.72,z,3.68,.11,1.62,SNOW)
                self.box(x,.69,z+.37,2.8,.12,.38,WOOD)
                self.sign('KVARNBY TORG',x,2.42,z-.70,2,.31,(1,0))

    def shops(self,data):
        for shop in data['shops']:
            x,z=shop['x'],shop['z']; best=(9**2,None)
            for b in data['map']['buildings']:
                p=coords(b['p'])
                if sum(a[0]*t[1]-t[0]*a[1] for a,t in zip(p,p[1:]+p[:1]))<0: p.reverse()
                for a,t in zip(p,p[1:]+p[:1]):
                    if a==t: continue
                    (ex,ez),l=frame(a,t)
                    if l<3: continue
                    u=min(l-1.2,max(1.2,(x-a[0])*ex+(z-a[1])*ez))
                    xx,zz=a[0]+ex*u,a[1]+ez*u
                    dist=(x-xx)**2+(z-zz)**2
                    if dist<best[0]: best=(dist,(xx,zz,ex,ez,l,b['h']))
            if best[1] is None: continue
            x,z,ex,ez,l,h=best[1]; axis=(ex,ez); w=min(l-.4,7,max(2.6,len(shop['n'])*.36))
            col=dict(grocer=0xA42F30,cafe=0x633F35,pharmacy=0x276555,bank=BLUE,fast_food=0x873A33).get(shop['k'],BLUE)
            self.box(x+ez*.14,1.45,z-ex*.14,w,2.10,.19,IRON,axis)
            for i in range(3):
                u=w*(i-1)/3
                self.box(x+ez*.257+ex*u,1.51,z-ex*.257+ez*u,w/3-.10,1.78,.065,WARM if i!=1 else PANE,axis)
            self.sign(shop['n'],x+ez*.24,min(h-.37,2.87),z-ex*.24,w,.59,axis,col)
            self.box(x+ez*.57,2.53,z-ex*.57,w+.30,.12,1.03,col,axis)
            self.box(x+ez*.57,2.62,z-ex*.57,w+.30,.073,.99,SNOW,axis)

    def mill(self,p):
        x,z=p['x']+1,p['z']
        self.beam((x-1.8,1.3,z),(x+1.1,1.3,z),.31,IRON)
        self.box(x,4.71,z-2.48,1.53,.30,4.8,WOOD)
        self.group='MillWheel'
        # Mesh centred on the axle, so Unity can turn the wheel as one piece.
        for u in [-.78,.78]:
            for i in range(24):
                a,b=i*math.tau/24,(i+1)*math.tau/24
                self.beam((u,3.08*math.sin(a),3.08*math.cos(a)),(u,3.08*math.sin(b),3.08*math.cos(b)),.18,WOOD)
            for i in range(8):
                a=i*math.tau/8
                self.beam((u,0,0),(u,3.08*math.sin(a),3.08*math.cos(a)),.14,WOOD)
        for i in range(16):
            a=i*math.tau/16; y,z=2.92*math.sin(a),2.92*math.cos(a)
            for q in [-.17,0,.17]: self.beam((-.85,y+q*math.sin(a),z+q*math.cos(a)),(.85,y+q*math.sin(a),z+q*math.cos(a)),.16,0x795236)
        self.group='Town'

    def waterfront(self,data):
        for road in data['map']['roads']:
            if road.get('n') != 'Hudson River Waterfront Walkway': continue
            path=coords(road['p'])
            carry=3.0
            for a,b in zip(path,path[1:]):
                if a==b: continue
                (ex,ez),l=frame(a,b)
                # Keep the river-facing rail on the long runs, not across the walkway's connecting turns.
                if abs(ez)<.72: continue
                edge=2.15*(1 if ez>0 else -1)
                u=(a[0]+edge*ez,a[1]-edge*ex); v=(b[0]+edge*ez,b[1]-edge*ex)
                for yy,w in [(.56,.045),(1.25,.087)]: self.run(u,v,yy,w,w,IRON)
                for i in range(math.ceil(l/2.2)):
                    at=i*2.2
                    self.box(u[0]+ex*at,.81,u[1]+ez*at,.091,1.0,.091,IRON)
                while carry<l-1:
                    x,z=a[0]+ex*carry,a[1]+ez*carry
                    if -170<z<0:
                        x-=abs(ez)*1.25
                        self.box(x,.65,z,1.92,.10,.48,WOOD,(ex,ez))
                        self.box(x-abs(ez)*.20,1.00,z,1.92,.34,.082,WOOD,(ex,ez))
                        for sign in [-1,1]: self.box(x+ex*.71*sign,.43,z+ez*.71*sign,.10,.48,.30,IRON,(ex,ez))
                        self.lamp(x-ex*3.5,z-ez*3.5,(1,0),4.5)
                    carry+=24
                carry-=l

    def rails(self,rail):
        for key in ['t1','t2']:
            for a,b in zip(coords(rail[key]),coords(rail[key])[1:]):
                if a==b: continue
                (ex,ez),l=frame(a,b)
                self.run(a,b,.20,2.4,.20,0x686363)
                for s in [-.72,.72]:
                    self.run((a[0]-ez*s,a[1]+ex*s),(b[0]-ez*s,b[1]+ex*s),.338,.073,.086,IRON)
                    self.run((a[0]-ez*s,a[1]+ex*s),(b[0]-ez*s,b[1]+ex*s),.389,.067,.024,0xA2A7A5)
                for i in range(math.ceil(l/.76)):
                    u=i*.76
                    self.box(a[0]+u*ex,.285,a[1]+u*ez,.21,.12,2.03,WOOD,(ex,ez))

    def finish(self,path):
        materials={}
        for (group,x,z),(verts,faces,colors) in sorted(self.batches.items()):
            name=group if group!='Town' else f'Town_{x}_{z}'
            mesh=bpy.data.meshes.new(name)
            mesh.from_pydata(verts,[],faces)
            mesh.update()
            ob=bpy.data.objects.new(name,mesh); bpy.context.collection.objects.link(ob)
            # One opaque vertex-colour material per tile, not dozens of material draw calls.
            if group not in materials:
                m=bpy.data.materials.new('Winter site'); m.use_nodes=True
                nodes=m.node_tree.nodes
                attr=nodes.new('ShaderNodeVertexColor'); attr.layer_name='Color'
                bsdf=nodes.get('Principled BSDF'); bsdf.inputs['Roughness'].default_value=.84
                m.node_tree.links.new(attr.outputs['Color'],bsdf.inputs['Base Color'])
                materials[group]=m
            mesh.materials.append(materials[group])
            layer=mesh.color_attributes.new(name='Color',type='BYTE_COLOR',domain='CORNER')
            for poly,c in zip(mesh.polygons,colors):
                rgba=tuple(linear((c>>n)&255) for n in (16,8,0))+(1,)
                for i in poly.loop_indices: layer.data[i].color=rgba
            mesh.color_attributes.active_color=layer
        bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',export_vertex_color='ACTIVE',export_texcoords=False)
        print(f'{path.name}: {len(self.batches)} batches; {sum(len(f) for _,f,_ in self.batches.values()):,} faces')


def build(name):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    data=json.loads((ROOT/f'unity/Assets/StreamingAssets/data/{name}.json').read_text())
    village=name=='kvarnby'; town=Town()
    for b in data['map']['buildings']+data['map']['parts']:
        town.building(b,village)
        if 'mill' in b: town.mill(b['mill'])
    for t in data.get('trees',[]): town.tree(t['x'],t['z'],t['s'],t['t']=='spruce')
    if village:
        town.props(data); town.rink(data['rink']); town.rails(data['map']['rail'])
        sx,sz=data['map']['rail']['station']
        town.box(sx,.42,sz+2.1,23,.32,2.3,STONE)
        for u in [-4,4]: town.box(sx+u,1.8,sz+2.5,.16,2.5,.16,IRON)
        town.box(sx,3.13,sz+2.46,9.3,.23,2.0,IRON)
        town.box(sx,3.29,sz+2.46,9.45,.14,2.15,SNOW)
        town.sign('KVARNBY',sx,2.81,sz+1.42,2.1,.42)
        rng=random.Random(4681)
        for _ in range(260):
            x,z=rng.uniform(-294,294),rng.uniform(-294,294)
            if max(abs(x),abs(z))<178 or abs(z-112)<11 or abs(x-40)<12 or (x>130 and z<-85): continue
            if math.sin(x*.031)*math.cos(z*.024)<-.45: continue
            town.tree(x,z,rng.uniform(.85,1.55),rng.random()>.09,y=.37)
        c=data['crossing']; x,z=c['x'],c['z']
        for a in [-1,1]:
            xx,zz=x+4.4*a,z+5.8*a
            town.box(xx,1.24,zz,.15,2.23,.15,IRON)
            town.box(xx,1.95,zz,.74,.39,.18,IRON)
            for dx in [-.18,.18]: town.box(xx+dx,1.95,zz-.11*a,.21,.20,.1,RED)
            for dx in [-1,1]: town.beam((xx-.44,2.61+dx*.28,zz),(xx+.44,2.61-dx*.28,zz),.15,WHITE)
    else: town.waterfront(data)
    town.shops(data)
    kept=[]
    for road in data['map']['roads']:
        if road.get('drive') or road.get('nocount') or road.get('walk') or road['w']<5: continue
        p=coords(road['p']); along=7
        for a,b in zip(p,p[1:]):
            if a==b: continue
            (ex,ez),l=frame(a,b)
            while along<l:
                r=road['w']/2+1.25; x=a[0]+ex*along+ez*r; z=a[1]+ez*along-ex*r
                if abs(x)<164 and abs(z)<164 and all((x-u)**2+(z-v)**2>17**2 for u,v in kept):
                    kept.append((x,z)); town.lamp(x,z,(-ez,ex))
                along+=31 if village else 25
            along-=l
    OUT.mkdir(parents=True,exist_ok=True)
    town.finish(OUT/f'{name}_town.glb')


if __name__=='__main__':
    names=sys.argv[sys.argv.index('--')+1:] if '--' in sys.argv else []
    for name in names or ['kvarnby','paulus_hook']: build(name)
