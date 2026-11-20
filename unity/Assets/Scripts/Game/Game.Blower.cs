using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        public class Blower
        {
            public Transform g, auger, chute;
            public readonly List<Transform> wheels = new List<Transform>(), steering = new List<Transform>();
            public float x,z,y,yaw,v,steer,spin,pitch,roll,chuteAngle=-1.35f,buffer;
            public bool on=true;
            public Mover Mover => new Mover { x=x,z=z,y=y,yaw=yaw,v=v };
        }
        public Blower blower;
        [System.Serializable] public class BlowerSave { public float x,z,yaw,chute,buffer; public bool on; }
        BlowerSave SaveBlower()
        {
            var b=blower;
            float inFlight=0;
            foreach(var p in parts) if(p.m==-1) inFlight+=p.vol;
            return new BlowerSave { x=b.x,z=b.z,yaw=b.yaw,chute=b.chuteAngle,buffer=b.buffer+inFlight,on=b.on };
        }
        void RestoreBlower(BlowerSave s)
        {
            var b=blower; b.x=s.x; b.z=s.z; b.y=snowTyreSupport(s.x,s.z); b.yaw=s.yaw;
            b.chuteAngle=s.chute; b.buffer=s.buffer; b.on=s.on;
            b.g.SetPositionAndRotation(new Vector3(b.x,b.y,b.z),Ry(b.yaw));
        }

        void BuildBlower(float x,float z,float yaw)
        {
            var B = blower = new Blower { x=x,z=z,yaw=yaw,y=snowTyreSupport(x,z) };
            B.g = Node("snow blower",world);
            B.auger = Node("auger", B.g,0,.41f,1.77f);
            B.chute = Node("chute", B.g,0,.69f,1.42f);
            foreach (float az in new[] { .78f,-.88f }) foreach (float ax in new[] { -.66f,.66f })
            {
                var wheel = Node("steering", B.g, ax,.4f,az);
                if (az>0) B.steering.Add(wheel);
                B.wheels.Add(Node("wheel",wheel));
            }
            var model=Models.Instance("snow_blower");
            if (model)
            {
                var rig=Models.Attach(model,new Dictionary<string,Transform> { {"body",B.g},{"auger",B.auger},{"chute",B.chute} },B.wheels);
                Debug.Log($"snow_blower.glb: {rig.found.Count} parts; missing {string.Join(", ",rig.missing)}");
                Destroy(model.gameObject);
            }
            B.g.SetPositionAndRotation(new Vector3(x,B.y,z),Ry(yaw));
            AddHeadlight(B.g,0,2.08f,.68f,14);
        }

        Vector2 BlowerPoint(float x,float z,float yaw,int i)
        {
            float reach=i==0?-1.13f:i==1?0:1.68f;
            return new Vector2(x+Mathf.Sin(yaw)*reach,z+Mathf.Cos(yaw)*reach);
        }

        float UpdateBlower(Inp inp,float dt,bool activeHere)
        {
            var B=blower;
            float thr=activeHere?inp.fwd-inp.back:0;
            if (thr!=0) B.v+=thr*(B.v*thr>=0?2.2f:5f)*dt; else B.v*=Mathf.Max(0,1-dt*2.5f);
            B.v=capSpeed(B.v,-2,gearTop("blower")*(1-.6f*clamp(B.buffer/.7f,0,1)),dt);
            if (thr==0 && Mathf.Abs(B.v)<.03f) B.v=0;
            B.steer=lerp(B.steer,activeHere?(inp.left-inp.right)*.6f:0,Mathf.Min(1,dt*4));
            if (B.v!=0)
            {
                float ny=B.yaw+B.v*Mathf.Tan(B.steer)/1.6f*dt,nx=B.x+Mathf.Sin(ny)*B.v*dt,nz=B.z+Mathf.Cos(ny)*B.v*dt;
                bool hit=false;
                for (int i=0;i<3;i++)
                {
                    var prev=BlowerPoint(B.x,B.z,B.yaw,i); var next=BlowerPoint(nx,nz,ny,i);
                    float r=.72f*jamR("blower");
                    hit|=CrossesRinkBoard(prev.x,prev.y,next.x,next.y) || (obstacleHit(next.x,next.y,r,"blower") && !obstacleHit(prev.x,prev.y,r,"blower"));
                }
                if (activeHere) jamTick("blower",hit,thr!=0,dt);
                if (hit) { B.v*=-.2f; Sfx.Thump(.05f); }
                else { B.x=nx; B.z=nz; B.yaw=ny; B.spin+=B.v*dt/.4f; }
            }
            float c=Mathf.Cos(B.yaw),s=Mathf.Sin(B.yaw),k=Mathf.Min(1,dt*8);
            float Height(float x,float z)=>snowTyreSupport(B.x+c*x+s*z,B.z-s*x+c*z);
            float a=Height(-.66f,.78f),b=Height(.66f,.78f),d=Height(-.66f,-.88f),e=Height(.66f,-.88f);
            B.y=lerp(B.y,(a+b+d+e)/4,k);
            B.pitch=lerp(B.pitch,Mathf.Atan2((a+b-d-e)/2,1.66f),k);
            B.roll=lerp(B.roll,Mathf.Atan2((b+e-a-d)/2,1.32f),k);
            if (activeHere) B.chuteAngle=clamp(B.chuteAngle+(inp.curl-inp.dump)*1.8f*dt,-2.7f,2.7f);
            B.g.SetPositionAndRotation(new Vector3(B.x,B.y,B.z),YXZ(-B.pitch,B.yaw,B.roll));
            B.chute.localRotation=Ry(B.chuteAngle);
            foreach (var w in B.wheels) w.localRotation=Rx(B.spin);
            foreach (var w in B.steering) w.localRotation=Ry(B.steer);
            if (!B.on) return Mathf.Abs(thr);
            B.auger.localRotation*=Rx(18*dt);
            if (!shift.started || shift.over) return Mathf.Abs(thr);

            // Cut snow down to the hard floor, bounded by hopper capacity and material feed rate.
            float px=B.x+s*1.97f,pz=B.z+c*1.97f;
            int ix=clamp(Mathf.RoundToInt((px+HALF)/CS),3,N-3),iz=clamp(Mathf.RoundToInt((pz+HALF)/CS),3,N-3);
            float budget=Mathf.Min(2.8f*dt,.75f-B.buffer);
            int rCells=Mathf.CeilToInt(1.3f/CS);
            for (int j=iz-rCells;j<=iz+rCells && budget>0;j++) for (int i=ix-rCells;i<=ix+rCells && budget>0;i++)
            {
                if (i<2 || j<2 || i>N-2 || j>N-2) continue;
                int at=idx(i,j); if (kind[at]>=7 || markS[at]==8) continue;
                float dx=wx(i)-B.x,dz=wz(j)-B.z,forward=dx*s+dz*c,side=dx*c-dz*s;
                if (Mathf.Abs(side)>.77f || forward<1.62f || forward>2.27f || CrossesRinkBoard(B.x,B.z,wx(i),wz(j))) continue;
                float vol=Mathf.Min(budget,Mathf.Max(0,h[at]-hMin[at]-.007f)*A);
                if (vol<=0) continue;
                h[at]-=vol/A; disturb(at); B.buffer+=vol; budget-=vol; Sfx.push+=vol;
            }
            float put=Mathf.Min(B.buffer,1.4f*dt);
            if (put>0 && parts.Count<MAXP)
            {
                B.buffer-=put;
                int n=Mathf.Min(3,MAXP-parts.Count);
                for(int i=0;i<n;i++)
                {
                    float yaw=B.yaw+B.chuteAngle+(rnd()-.5f)*.28f, speed=6.5f+rnd()*2.3f;
                    var mouth=B.chute.TransformPoint(new Vector3((rnd()-.5f)*.14f,.79f,.37f));
                    parts.Add(new Clump { p=mouth, v=new Vector3(Mathf.Sin(yaw)*speed+s*B.v,3.4f+rnd()*1.2f,Mathf.Cos(yaw)*speed+c*B.v), vol=put/n,m=-1,r=rnd()*6,snowSource=new Vector2(B.x,B.z) });
                }
            }
            return Mathf.Abs(thr);
        }
    }
}
