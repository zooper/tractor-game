using System.Collections.Generic;
using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        static readonly Vector2 RinkCenter=new(78,80);
        const int IceW=24, IceD=16;
        readonly float[] ice=new float[IceW*IceD];
        readonly List<int> rinkSamples=new();
        readonly Transform[] goals=new Transform[2], skaters=new Transform[3];
        Transform walkingPerson, resurfacerDriver;
        readonly Transform[] walkLeg=new Transform[2], walkKnee=new Transform[2], walkArm=new Transform[2];
        Transform[] rinkWheels;
        float stride, gait;
        bool iceWater;
        Vector3 pedestrian;
        float walkYaw, iceScan, skatePhase, resurfacerSpeed, wheelAngle;
        bool walking, resurfacing;
        float rinkSnow=1;
        public float RinkSnow=>rinkSnow;
        public float IceQuality { get {float sum=0; foreach(float q in ice) sum+=q; return sum/ice.Length;} }
        internal bool RinkService=>walking || resurfacing;
        bool OnIce(float x,float z)=>Mathf.Abs(x-78)<12 && Mathf.Abs(z-80)<8;
        int IceIndex(float x,float z)=>Mathf.Clamp((int)(x-66),0,IceW-1)+IceW*Mathf.Clamp((int)(z-72),0,IceD-1);
        void BuildRink()
        {
            if(!VILLAGE) return;
            for(int i=0;i<ice.Length;i++) ice[i]=.84f;
            for(int k=0;k<NV;k++) if(markS[k]==7 && kind[k]<7) rinkSamples.Add(k);
            for(int i=0;i<goals.Length;i++)
            {
                var t=goals[i]=Models.Instance("rink_goal"); t.SetParent(world,false);
                var x=i==0?68.2f:87.8f;
                t.SetPositionAndRotation(new Vector3(x,sampleAt(gnd,x,80),80),Quaternion.Euler(0,i==0?90:-90,0));
            }
            walkingPerson=Models.Instance("winter_walker"); walkingPerson.SetParent(world,false); walkingPerson.gameObject.SetActive(false);
            for(int i=0;i<2;i++){walkLeg[i]=FindDeep(walkingPerson,$"walk_leg_{i}");walkKnee[i]=FindDeep(walkingPerson,$"walk_knee_{i}");walkArm[i]=FindDeep(walkingPerson,$"walk_arm_{i}");}
            rinkWheels=System.Array.FindAll(RinkResurfacer.GetComponentsInChildren<Transform>(),t=>t.name.StartsWith("wheel_"));
            for(int i=0;i<skaters.Length;i++)
            {
                skaters[i]=Models.Instance("winter_person"); skaters[i].SetParent(world,false); skaters[i].localScale=Vector3.one*(.89f+i*.04f); skaters[i].gameObject.SetActive(false);
            }
            resurfacerDriver=Models.Instance("seated_driver"); resurfacerDriver.SetParent(RinkResurfacer,false);
            resurfacerDriver.localPosition=new Vector3(.33f,1.07f,-.53f); resurfacerDriver.localScale=Vector3.one*.79f; resurfacerDriver.gameObject.SetActive(false);
            MountCabIgnition(IceIgnitionKey,RinkResurfacer,new Vector3(.15f,1.38f,.28f));
        }
        readonly byte[] iceGlossStep=new byte[IceW*IceD];
        float RinkGloss(int k)
        {
            float quality=ice[IceIndex(wx(k%ROW),wz(k/ROW))];
            return Mathf.SmoothStep(0,1,Mathf.InverseLerp(.84f,.99f,quality))*
                (1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.008f,.065f,h[k]-gnd[k])));
        }
        void RefreshIceGloss()
        {
            for(int i=0;i<ice.Length;i++)
            {
                byte value=(byte)Mathf.RoundToInt(Mathf.Clamp01(ice[i])*48);
                if(value==iceGlossStep[i])continue;
                iceGlossStep[i]=value;
                DirtyIceTile(i);
            }
        }
        void DirtyIceTile(int i)
        {
            int x=Mathf.FloorToInt((66+i%IceW+HALF)/CS),z=Mathf.FloorToInt((72+i/IceW+HALF)/CS);
            MarkTerrainRect(x,x+2,z,z+2);
        }
        void UpdateIce(float dt)
        {
            if(!VILLAGE || dt<=0) return;
            iceScan-=dt;
            if(iceScan<=0 && rinkSamples.Count>0)
            {
                iceScan=.75f;RefreshIceGloss();
                int covered=0;
                foreach(int k in rinkSamples) if(h[k]-gnd[k]>.065f) covered++;
                rinkSnow=(float)covered/rinkSamples.Count;
            }
            bool skate=rinkSnow<.12f && IceQuality>.53f && !resurfacing && !(active=="loader" && OnIce(loader.x,loader.z));
            skatePhase+=dt*.51f;
            for(int i=0;i<skaters.Length;i++)
            {
                var t=skaters[i]; t.gameObject.SetActive(skate);
                if(!skate) continue;
                float a=skatePhase+i*2.0944f;
                float x=78+Mathf.Cos(a)*8.4f, z=80+Mathf.Sin(a)*4.9f;
                t.SetPositionAndRotation(new Vector3(x,heightAt(x,z),z),Quaternion.LookRotation(new Vector3(-Mathf.Sin(a)*8.4f,0,Mathf.Cos(a)*4.9f)));
                var k=IceIndex(x,z); ice[k]=Mathf.Max(.12f,ice[k]-dt*.035f);
            }
            for(int i=0;i<ice.Length;i++) ice[i]=Mathf.Max(.12f,ice[i]-dt*.00045f);
        }
        void RinkEnterExit()
        {
            if(!VILLAGE) return;
            if(resurfacing)
            {
                if(Mathf.Abs(resurfacerSpeed)>.2f) return;
                resurfacing=false; walking=true;
                pedestrian=RinkResurfacer.TransformPoint(new Vector3(1.02f,0,0));
            }
            else if(walking)
            {
                if(Vector3.Distance(pedestrian,RinkResurfacer.position)<2.7f) {walking=false; resurfacing=true; resurfacerSpeed=0; iceWater=false;camMode="cab";lookPitch=lookYaw=0; Toast("Ismaskin: N tändning · B spolar · E kliv av",4);}
                else if(TryBoardNearestLoader()) walking=false;
                else {Toast("Gå närmare maskinen");return;}
            }
            else if(active=="loader" && Mathf.Abs(loader.v)<.2f && Vector2.Distance(RinkCenter,new Vector2(loader.x,loader.z))<33)
            { walking=true; pedestrian=loader.g.TransformPoint(new Vector3(1.55f,0,-.6f)); walkYaw=loader.tR; }
            else { Toast("Stanna vid isbanan för att kliva ur"); return; }
            walkingPerson.gameObject.SetActive(walking);
            resurfacerDriver.gameObject.SetActive(resurfacing);
        }
        bool GoalCollision(float x,float z,float r)
        {
            if(!VILLAGE) return false;
            foreach(var t in goals) if(t && Vector2.Distance(new Vector2(x,z),new Vector2(t.position.x,t.position.z))<r+.68f) return true;
            return false;
        }
        bool ShedWall(Vector3 pt,float r)
        {
            var q=RinkShed.InverseTransformPoint(pt);
            if(q.z < -ShedDoorLine-r || q.z > 2.18f+r || Mathf.Abs(q.x)>1.72f+r) return false;
            if(q.z < ShedInsideBack+r || Mathf.Abs(q.x)>ShedInsideHalfWidth-r) return true;
            return q.z>2.04f-r && Mathf.Abs(q.x)>1.10f-r;
        }
        void TickRinkService(Inp inp,float dt)
        {
            float steer=inp.left-inp.right, throttle=inp.fwd-inp.back;
            if(walking)
            {
                var before=pedestrian;
                walkYaw+=steer*dt*2.4f;
                var next=pedestrian+Quaternion.Euler(0,walkYaw*Mathf.Rad2Deg,0)*Vector3.forward*(throttle*dt*2.55f);
                if(!cityHit(next.x,next.z,.22f) && !ShedWall(next,.22f) && !BoardMotionBlocked(new Vector2(before.x,before.z),new Vector2(next.x,next.z),.22f))
                {
                    bool ok=true;
                    foreach(var goal in goals)
                    {
                        var p=goal.position;
                        if(Vector2.Distance(new Vector2(next.x,next.z),new Vector2(p.x,p.z))>.92f) continue;
                        p+=next-pedestrian;
                        if(cityHit(p.x,p.z,.74f) || ShedWall(p,.72f)) { ok=false; break; }
                        p.y=heightAt(p.x,p.z); goal.position=p;
                    }
                    if(ok) pedestrian=next;
                }
                float moved=new Vector2(pedestrian.x-before.x,pedestrian.z-before.z).magnitude;
                stride+=Mathf.Sign(throttle)*moved*(2*Mathf.PI/1.24f);
                gait=Mathf.MoveTowards(gait,moved>.0001f?Mathf.Abs(throttle):0,dt*10);
                pedestrian.y=heightAt(pedestrian.x,pedestrian.z);
                walkingPerson.SetPositionAndRotation(pedestrian+Vector3.up*(Mathf.Abs(Mathf.Sin(stride))*.032f*gait),Quaternion.Euler(0,walkYaw*Mathf.Rad2Deg,0));
                for(int i=0;i<2;i++)
                {
                    float s=Mathf.Sin(stride+i*Mathf.PI)*gait;
                    walkLeg[i].localRotation=Quaternion.Euler(s*25,0,0);
                    walkKnee[i].localRotation=Quaternion.Euler(Mathf.Max(0,-s)*28,0,0);
                    walkArm[i].localRotation=Quaternion.Euler(-s*25,0,0);
                }
                return;
            }
            var R=RinkResurfacer;
            if(!IgnitionOn(IceIgnitionKey)){resurfacerSpeed=0;return;}
            resurfacerSpeed=Mathf.MoveTowards(resurfacerSpeed,throttle*(throttle<0?1.3f:2.3f),dt*4);
            var q=R.rotation*Quaternion.Euler(0,steer*resurfacerSpeed*dt*29,0);
            var pos=R.position+(q*Vector3.forward)*(resurfacerSpeed*dt);
            bool Blocked(Vector3 target,Quaternion rotation,bool boardOnly)
            {
                for(int i=0;i<4;i++)
                {
                    var corner=new Vector3((i&1)==0?-.63f:.63f,0,(i&2)==0?-1f:1.02f);
                    var probe=target+rotation*corner;
                    var old=R.TransformPoint(corner);
                    if(BoardMotionBlocked(new Vector2(old.x,old.z),new Vector2(probe.x,probe.z),.19f))return true;
                    if(!boardOnly&&(cityHit(probe.x,probe.z,.19f,false)||GoalCollision(probe.x,probe.z,.20f)||ShedWall(probe,.17f)))return true;
                }
                return false;
            }
            if(Blocked(pos,q,false))
            {
                if(!Blocked(pos,q,true)){resurfacerSpeed=0;return;}
                var xOnly=new Vector3(pos.x,pos.y,R.position.z);
                var zOnly=new Vector3(R.position.x,pos.y,pos.z);
                if(Mathf.Abs(pos.z-R.position.z)>Mathf.Abs(pos.x-R.position.x))(xOnly,zOnly)=(zOnly,xOnly);
                if((xOnly-R.position).sqrMagnitude>1e-8f&&!Blocked(xOnly,q,false))pos=xOnly;
                else if((zOnly-R.position).sqrMagnitude>1e-8f&&!Blocked(zOnly,q,false))pos=zOnly;
                else {resurfacerSpeed=0;return;}
            }
            pos.y=snowTyreSupport(pos.x,pos.z)+.035f;
            R.SetPositionAndRotation(pos,q);
            wheelAngle+=resurfacerSpeed*dt*229;
            foreach(var t in rinkWheels) t.localRotation=Quaternion.Euler(wheelAngle,0,0);
            if(iceWater && resurfacerSpeed>.12f)
                for(int x=-1;x<=1;x++)
                {
                    var p=R.TransformPoint(new Vector3(x*.55f,0,-.92f));
                    if(OnIce(p.x,p.z) && heightAt(p.x,p.z)-sampleAt(gnd,p.x,p.z)<.065f)
                    {
                        int k=IceIndex(p.x,p.z);
                        if(ice[k]<.99f) { ice[k]=1;iceGlossStep[k]=48;DirtyIceTile(k); }
                    }
                }
        }
        void ToggleIceWater()
        {
            iceWater=!iceWater;
            Toast(iceWater?"Spolning på":"Spolning av");
        }
        void SaveRink(SaveCore c)
        {
            if(!VILLAGE) return;
            c.ice=(float[])ice.Clone(); c.rinkGoals=new[]{goals[0].position,goals[1].position};
            c.resurfacerPosition=RinkResurfacer.position; c.resurfacerYaw=RinkResurfacer.eulerAngles.y;
            c.rinkOccupancy=resurfacing?2:walking?1:0;c.resurfacerWater=iceWater;
            c.resurfacerRunning=runningEngines.Contains(IceIgnitionKey);
            c.pedestrianPosition=pedestrian;c.pedestrianYaw=walkYaw;
        }
        void RestoreRink(SaveCore c)
        {
            if(!VILLAGE || c.ice?.Length!=ice.Length) return;
            System.Array.Copy(c.ice,ice,ice.Length);
            if(c.rinkGoals?.Length==2) for(int i=0;i<2;i++) goals[i].position=c.rinkGoals[i];
            RinkResurfacer.SetPositionAndRotation(c.resurfacerPosition,Quaternion.Euler(0,c.resurfacerYaw,0));
            walking=c.rinkOccupancy==1;resurfacing=c.rinkOccupancy==2;
            iceWater=c.resurfacerWater && resurfacing;resurfacerSpeed=0;
            if(c.resurfacerRunning)runningEngines.Add(IceIgnitionKey);
            if(resurfacing)camMode="cab";
            pedestrian=c.pedestrianPosition;walkYaw=c.pedestrianYaw;
            walkingPerson.SetPositionAndRotation(pedestrian,Quaternion.Euler(0,walkYaw*Mathf.Rad2Deg,0));
            walkingPerson.gameObject.SetActive(walking);resurfacerDriver.gameObject.SetActive(resurfacing);
            dirtyAll();
        }
    }
}
