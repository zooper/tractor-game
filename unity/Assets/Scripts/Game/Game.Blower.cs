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
            public bool on;
            public Mover Mover => new Mover { x=x,z=z,y=y,yaw=yaw,v=v };
        }
        public Blower blower;
        SnowDischarge compactSnowDischarge;
        [System.Serializable] public class BlowerSave { public float x,z,yaw,chute,buffer; public bool on; }
        BlowerSave SaveBlower()
        {
            var b=blower;
            float inFlight=0;
            foreach(var p in parts) if(p.snowMachine==1) inFlight+=p.vol;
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
            var B = blower = new Blower { x=x,z=z,yaw=yaw,y=snowTyreSupport(x,z),on=IgnitionOn("blower") };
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
            B.v=capSpeed(B.v,-2,gearTop("blower"),dt);
            if (thr==0 && Mathf.Abs(B.v)<.03f) B.v=0;
            B.steer=lerp(B.steer,activeHere?(inp.left-inp.right)*.6f:0,Mathf.Min(1,dt*4));
            if (B.v!=0)
            {
                float ny=B.yaw+B.v*Mathf.Tan(B.steer)/1.6f*dt,nx=B.x+Mathf.Sin(ny)*B.v*dt,nz=B.z+Mathf.Cos(ny)*B.v*dt;
                bool Board(float x,float z,float yaw)
                {
                    if(!NearLoaderBoard(x,z))return false;
                    for(int i=0;i<3;i++)if(BoardMotionBlocked(BlowerPoint(B.x,B.z,B.yaw,i),BlowerPoint(x,z,yaw,i),.77f))return true;
                    return false;
                }
                bool Obstacle(float x,float z,float yaw)
                {
                    for(int i=0;i<3;i++)
                    {
                        var prev=BlowerPoint(B.x,B.z,B.yaw,i);var next=BlowerPoint(x,z,yaw,i);
                        float r=.72f*jamR("blower");
                        if(obstacleHit(next.x,next.y,r,"blower",false)&&!obstacleHit(prev.x,prev.y,r,"blower",false))return true;
                    }
                    return false;
                }
                bool board=Board(nx,nz,ny),hit=Obstacle(nx,nz,ny);
                if(board)
                {
                    float sx=B.x,sz=B.z,sy=B.yaw,score=0;
                    void Try(float x,float z,float yaw)
                    {
                        float travel=(x-B.x)*(x-B.x)+(z-B.z)*(z-B.z);
                        if(travel>score&&!Board(x,z,yaw)&&!Obstacle(x,z,yaw)){sx=x;sz=z;sy=yaw;score=travel;}
                    }
                    Try(nx,B.z,ny);Try(B.x,nz,ny);Try(nx,B.z,B.yaw);Try(B.x,nz,B.yaw);
                    if(score>0){nx=sx;nz=sz;ny=sy;board=hit=false;}
                }
                if(activeHere)jamTick("blower",hit,thr!=0,dt);
                if(board)B.v=0;
                else if(hit){B.v*=-.2f;Sfx.Thump(.05f);}
                else { B.spin+=Mathf.Sign(B.v)*hypot(nx-B.x,nz-B.z)/.4f; B.x=nx;B.z=nz;B.yaw=ny; }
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
            if (!IgnitionOn("blower") || !B.on) return Mathf.Abs(thr);
            B.auger.localRotation*=Rx(18*dt);
            if (!shift.started || shift.over) return Mathf.Abs(thr);

            // The intake clears the whole row. The buffer smooths out grid-sized cuts without braking the wheels.
            float px=B.x+s*1.97f,pz=B.z+c*1.97f;
            int ix=clamp(Mathf.RoundToInt((px+HALF)/CS),3,N-3),iz=clamp(Mathf.RoundToInt((pz+HALF)/CS),3,N-3);
            float beforeIntake=B.buffer;
            int rCells=Mathf.CeilToInt(1.3f/CS);
            for (int j=iz-rCells;j<=iz+rCells;j++) for (int i=ix-rCells;i<=ix+rCells;i++)
            {
                if (i<2 || j<2 || i>N-2 || j>N-2) continue;
                int at=idx(i,j); if (kind[at]>=7 || markS[at]==8) continue;
                float dx=wx(i)-B.x,dz=wz(j)-B.z,forward=dx*s+dz*c,side=dx*c-dz*s;
                if (Mathf.Abs(side)>.77f+CS*.12f || forward<1.43f || forward>2.39f || CrossesRinkBoard(B.x,B.z,wx(i),wz(j))) continue;
                float vol=Mathf.Max(0,h[at]-hMin[at]-.007f)*A;
                if (vol<=0) continue;
                h[at]-=vol/A; disturb(at); MarkBlowerCut(at); B.buffer+=vol; Sfx.push+=vol;
            }
            B.buffer -= EmitSnow(B.chute, new Vector3(0,.79f,.37f), B.x,B.z,B.yaw,B.v,B.chuteAngle,Mathf.Min(B.buffer,16f*dt),B.buffer,B.buffer>beforeIntake,dt,6.5f,2.3f,3.4f,1,ref compactSnowDischarge);
            return Mathf.Abs(thr);
        }
    }
}
