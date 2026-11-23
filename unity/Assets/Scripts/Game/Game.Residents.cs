using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        sealed class Resident
        {
            public Transform rig, shovel, torso;
            public readonly Transform[] arms=new Transform[2], elbows=new Transform[2], legs=new Transform[2], knees=new Transform[2];
            public Vector2 work, retreat, axis;
            public readonly List<Vector2> strip=new();
            public int station, scoops;
            public float takeoff;
            public Vector2 loadedAt;
            public float phase, clears, stride, gait, resting;
            public bool active, yielding;
        }
        readonly List<Resident> residents=new();
        float residentScan;
        void BuildResidents()
        {
            foreach(var entry in Json.A(Json.Get(snowData,"drives")))
            {
                var drive=Json.O(entry);
                var a=new Vector2(Json.F(Json.Get(drive,"x0")),Json.F(Json.Get(drive,"z0")));
                var end=new Vector2(Json.F(Json.Get(drive,"x1")),Json.F(Json.Get(drive,"z1")));
                if(Vector2.Distance(a,end)<6.5f)continue;
                var dir=(end-a).normalized;
                var work=a+dir*4.1f;var retreat=a+dir*5.8f;
                if(cityHit(work.x,work.y,.35f)||cityHit(retreat.x,retreat.y,.3f))continue;
                int k=idx(Mathf.RoundToInt((work.x+HALF)/CS),Mathf.RoundToInt((work.y+HALF)/CS));
                if(kind[k]>=7 || OnPublicRoad(work) || OnPublicRoad(retreat) || residents.Exists(p=>(p.work-work).sqrMagnitude<35*35))continue;
                var rig=Models.Instance("winter_resident");var shovel=Models.Instance("resident_shovel");
                if(!rig || !shovel)break;
                rig.SetParent(world,false);shovel.SetParent(rig,false);rig.gameObject.SetActive(false);
                var person=new Resident{rig=rig,shovel=shovel,torso=FindDeep(rig,"work_torso"),work=work,retreat=retreat,axis=dir};
                for(int i=0;i<2;i++)
                {
                    person.arms[i]=FindDeep(rig,$"walk_arm_{i}");person.elbows[i]=FindDeep(rig,$"work_forearm_{i}");
                    // Solve both sleeve segments in the same torso frame; stretching the upper
                    // sleeve to meet the elbow must not skew the forearm mesh.
                    person.elbows[i].SetParent(person.torso,true);
                    person.legs[i]=FindDeep(rig,$"walk_leg_{i}");person.knees[i]=FindDeep(rig,$"walk_knee_{i}");
                }
                float length=Vector2.Distance(a,end);
                var across=new Vector2(-dir.y,dir.x);
                for(float step=4.1f;step<=length-.9f;step+=.76f)
                {
                    var spot=a+dir*step+across*(person.strip.Count%2==0?0:.24f);
                    var cut=spot-dir*.92f;
                    if(OnPublicRoad(spot)||OnPublicRoad(cut)||cityHit(spot.x,spot.y,.28f)||cityHit(cut.x,cut.y,.15f))continue;
                    person.strip.Add(spot);
                }
                if(person.strip.Count<3){Destroy(rig.gameObject);continue;}
                person.work=person.strip[0];
                residents.Add(person);
                if(residents.Count==3)break;
            }
        }
        bool OnPublicRoad(Vector2 p)
        {
            foreach(var road in sroads)
            {
                if(road.off==2 || road.walk)continue;
                for(int i=0;i+3<road.p.Length;i+=2)
                    if(distSeg(p.x,p.y,road.p[i],road.p[i+1],road.p[i+2],road.p[i+3]) < road.w*.5f+.36f)return true;
            }
            return false;
        }
        bool ResidentHit(float x,float z,float radius)
        {
            foreach(var person in residents)
            {
                if(!person.active)continue;
                var p=person.rig.position;
                if((new Vector2(p.x-x,p.z-z)).sqrMagnitude<(radius+.34f)*(radius+.34f))return true;
            }
            return false;
        }
        bool ResidentVehicleNear(Vector2 p,float range)
        {
            bool Near(float x,float z)=>(new Vector2(x,z)-p).sqrMagnitude<range*range;
            return Near(loader.x,loader.z) || Near(saltTruck.x,saltTruck.z) || Near(blower.x,blower.z) ||
                (coworker!=null && Near(coworker.x,coworker.z)) || (trafficCar && trafficCar.gameObject.activeSelf && Near(trafficCar.position.x,trafficCar.position.z));
        }
        void UpdateResidents(float dt)
        {
            if(residents.Count==0 || dt<=0)return;
            residentScan-=dt;
            bool scan=residentScan<=0;if(scan)residentScan=.16f;
            for(int i=0;i<residents.Count;i++)
            {
                var r=residents[i];
                if(scan)
                {
                    bool scheduled=shift.started && !shift.over && ((time+22*i)%74)<27;
                    r.yielding=ResidentVehicleNear(r.work,6.4f);
                    if(!scheduled)
                    {
                        EmptyShovel(r,false);
                        r.phase=0;r.active=false;
                    }
                    else if(r.yielding && r.takeoff>0)
                    {
                        DepositSnowWithCapacity(r.loadedAt.x,r.loadedAt.y,r.loadedAt.x,r.loadedAt.y,r.takeoff);
                        r.takeoff=0;r.phase=0;
                    }
                    else if(!r.active && !r.yielding)
                    {r.active=true;r.rig.position=new Vector3(r.work.x,heightAt(r.work.x,r.work.y),r.work.y);}
                    if(r.rig.gameObject.activeSelf!=r.active)r.rig.gameObject.SetActive(r.active);
                }
                if(!r.active)continue;
                var current=r.rig.position;
                var dst=r.yielding?r.retreat:r.work;
                var next=Vector2.MoveTowards(new Vector2(current.x,current.z),dst,dt*1.2f);
                float distance=Vector2.Distance(new Vector2(current.x,current.z),next);
                // Back away from the machine in short visible steps, still facing it.
                r.stride+=distance*(Vector2.Dot(next-new Vector2(current.x,current.z),r.axis)>0?-1:1)*5.7f;
                r.gait=Mathf.MoveTowards(r.gait,distance>.0001f?1:0,dt*7);
                var across=new Vector2(-r.axis.y,r.axis.x)*.11f;
                float sole=Mathf.Min(heightAt(next.x+across.x,next.y+across.y),heightAt(next.x-across.x,next.y-across.y));
                r.rig.position=new Vector3(next.x,sole-.012f+Mathf.Abs(Mathf.Sin(r.stride))*.024f*r.gait,next.y);
                r.rig.rotation=Quaternion.LookRotation(new Vector3(-r.axis.x,0,-r.axis.y));
                float prev=r.phase;
                bool working=!r.yielding && Vector2.Distance(next,r.work)<.10f;
                r.resting=Mathf.MoveTowards(r.resting,working?0:1,dt*3.2f);
                if(working)r.phase=(r.phase+dt/3.05f)%1;
                PoseResident(r);
                if(working && prev<.39f && r.phase>=.39f)LoadShovel(r);
                if(working && prev<.68f && r.phase>=.68f)EmptyShovel(r);
                if(working && r.phase<prev)
                {
                    r.scoops++;
                    if(r.scoops>=2 || !HasSnowAt(r.work-r.axis*.92f))
                    {
                        r.scoops=0;
                        for(int step=0;step<r.strip.Count;step++)
                        {
                            r.station=(r.station+1)%r.strip.Count;
                            r.work=r.strip[r.station];
                            if(HasSnowAt(r.work-r.axis*.92f))break;
                        }
                    }
                }
            }
        }
        // Values are in the resident's frame: blade edge, top of shaft, and hip-led torso pose.
        static readonly (float t,Vector3 blade,Vector3 handle,float bend,float twist)[] ShovelStroke={
            (0,new Vector3(-.12f,.18f,.66f),new Vector3(.18f,1.08f,.27f),8,0),
            (.22f,new Vector3(-.18f,.045f,.70f),new Vector3(.17f,.94f,.30f),23,-5),
            (.39f,new Vector3(-.22f,.045f,.98f),new Vector3(.14f,.91f,.49f),31,-8),
            (.57f,new Vector3(-.22f,.42f,.82f),new Vector3(.22f,1.22f,.36f),12,2),
            (.72f,new Vector3(-.73f,.82f,.66f),new Vector3(.18f,1.21f,.31f),1,-23),
            (.84f,new Vector3(-.47f,.43f,.64f),new Vector3(.19f,1.10f,.32f),6,-12),
            (1,new Vector3(-.12f,.18f,.66f),new Vector3(.18f,1.08f,.27f),8,0)
        };
        void PoseResident(Resident r)
        {
            int i=0;
            while(i<ShovelStroke.Length-2 && r.phase>ShovelStroke[i+1].t)i++;
            var from=ShovelStroke[i];var to=ShovelStroke[i+1];
            float t=Mathf.SmoothStep(0,1,Mathf.InverseLerp(from.t,to.t,r.phase));
            float bend=Mathf.Lerp(Mathf.Lerp(from.bend,to.bend,t),4,r.resting);
            float twist=Mathf.Lerp(from.twist,to.twist,t)*(1-r.resting);
            r.torso.localRotation=Quaternion.Euler(bend,twist,-twist*.13f);
            for(int leg=0;leg<2;leg++)
            {
                float swing=Mathf.Sin(r.stride+leg*Mathf.PI)*r.gait;
                r.legs[leg].localRotation=Quaternion.Euler(swing*24-bend*.27f,0,0);
                r.knees[leg].localRotation=Quaternion.Euler(bend*.32f+Mathf.Max(0,-swing)*30,0,0);
            }
            var handle=Vector3.Lerp(Vector3.Lerp(from.handle,to.handle,t),new Vector3(.18f,1.20f,.26f),r.resting);
            var blade=Vector3.Lerp(Vector3.Lerp(from.blade,to.blade,t),new Vector3(-.30f,.55f,.49f),r.resting);
            var shaft=(handle-blade).normalized;
            var shovelRotation=Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.forward,shaft),shaft);
            // Anchor the scoop edge, not the handle, so the blade stays down in the push.
            r.shovel.localRotation=shovelRotation;
            r.shovel.localPosition=blade-shovelRotation*new Vector3(0,-.89f,.20f);
            for(int arm=0;arm<2;arm++)
            {
                var hand=r.shovel.TransformPoint(new Vector3(0,arm==1?.012f:-.32f,.02f));
                ReachShovel(r,arm,hand);
            }
        }
        static void ReachShovel(Resident r,int i,Vector3 hand)
        {
            var upper=r.arms[i];var lower=r.elbows[i];var shoulder=upper.position;
            var heading=hand-shoulder;float distance=heading.magnitude;heading/=Mathf.Max(.001f,distance);
            // Two-bone elbow bend with a small allowance for the thickness of a winter coat.
            float reach=Mathf.Max(distance,.001f);
            float a=.24f,b=.22f;
            float extension=Mathf.Max(0,reach-(a+b-.012f));
            a+=extension*.52f;b+=extension*.48f;
            float d=Mathf.Clamp(reach,.09f,a+b-.002f);
            float along=(a*a+d*d-b*b)/(2*d);
            var outward=r.rig.right*(i==0?-1:1)+Vector3.down*.85f;
            var plane=Vector3.ProjectOnPlane(outward,heading).normalized;
            var bend=shoulder+heading*along+plane*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            upper.rotation=Quaternion.FromToRotation(Vector3.down,bend-shoulder);
            upper.localScale=new Vector3(1,Vector3.Distance(shoulder,bend)/.24f,1);
            lower.position=bend;
            lower.rotation=Quaternion.FromToRotation(Vector3.down,hand-bend);
            float length=Vector3.Distance(bend,hand);
            lower.localScale=new Vector3(1,length/.22f,1);
        }
        internal bool CheckResidents(System.Action<string> capture)
        {
            if(residents.Count<2 || residents.Count>3){Debug.Log($"TEST residents: only {residents.Count} suitable sites");return false;}
            time=2;residentScan=0;var r=residents[0];
            var targetCells=new HashSet<int>();
            foreach(var spot in r.strip)
            {
                var p=spot-r.axis*.92f;
                for(int side=-1;side<=1;side++)
                {
                    var q=p+new Vector2(-r.axis.y,r.axis.x)*(.23f*side);
                    int k=ResidentCell(q);
                    targetCells.Add(k);h[k]=hMin[k]+.30f;
                }
            }
            var start=r.work;
            float travelled=0;
            for(int i=0;i<610;i++)
            {
                time+=.025f;UpdateResidents(.025f);
                travelled=Mathf.Max(travelled,Vector2.Distance(start,new Vector2(r.rig.position.x,r.rig.position.z)));
            }
            int clearedCells=0;
            foreach(int k in targetCells)if(h[k]-hMin[k]<.23f)clearedCells++;
            bool worked=r.active && r.clears>0 && travelled>1.3f && clearedCells>=3;
            if(worked && capture!=null)
            {
                ApplyTime(0);UpdateTerrain();
                Vector3 at=r.rig.position,eye=at+r.rig.forward*3+r.rig.right*2+Vector3.up*1.3f;
                cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(at+Vector3.up*.75f-eye));
                capture("resident_on_driveway");
                float livePhase=r.phase;
                foreach(var pose in new[]{(.38f,"resident_scoop"),(.57f,"resident_lift"),(.72f,"resident_toss")})
                {
                    r.phase=pose.Item1;PoseResident(r);capture(pose.Item2);
                }
                r.phase=livePhase;PoseResident(r);
            }
            float cleared=r.clears;
            time=9; // Leave time in the scheduled work window for the yield/resume fixture.
            loader.x=r.work.x-6;loader.z=r.work.y;
            SetSnowTool("plow");
            for(int i=0;i<145;i++){time+=.025f;UpdateResidents(.025f);}
            bool yielded=r.yielding && r.clears==cleared && Vector2.Distance(new Vector2(r.rig.position.x,r.rig.position.z),r.retreat)<.15f;
            loader.x=150;loader.z=139;
            for(int i=0;i<290;i++){time+=.025f;UpdateResidents(.025f);}
            bool resumed=!r.yielding && r.clears>cleared;
            Debug.Log($"TEST residents: {residents.Count} sites, advanced {travelled:F2} m, reduced {clearedCells} cells, worked {worked}, yielded {yielded}, resumed {resumed}, cleared {r.clears:F3} m3");
            return worked && yielded && resumed;
        }
        int ResidentCell(Vector2 p)=>idx(clamp(Mathf.RoundToInt((p.x+HALF)/CS),3,N-3),clamp(Mathf.RoundToInt((p.y+HALF)/CS),3,N-3));
        bool HasSnowAt(Vector2 p)
        {
            int k=ResidentCell(p);
            return kind[k]<7 && h[k]-hMin[k]>.035f;
        }
        void LoadShovel(Resident r)
        {
            if(r.takeoff>0)return;
            var lip=r.shovel.TransformPoint(new Vector3(0,-.89f,.20f));
            var p=new Vector2(lip.x,lip.z);
            int k=ResidentCell(p);
            if(kind[k]>=7 || OnPublicRoad(new Vector2(wx(k%ROW),wz(k/ROW))))return;
            float cut=Mathf.Min(.10f,Mathf.Max(0,h[k]-hMin[k]-.025f));
            if(cut<=0)return;
            h[k]-=cut;disturb(k);
            r.takeoff=cut*A;r.loadedAt=p;
        }
        void EmptyShovel(Resident r,bool animate=true)
        {
            if(r.takeoff<=0)return;
            var p=r.loadedAt;
            var edge=new Vector2(-r.axis.y,r.axis.x);
            var side=p+edge*1.34f+r.axis*.12f;
            DepositSnowWithCapacity(p.x,p.y,side.x,side.y,r.takeoff);
            r.clears+=r.takeoff;
            if(animate)
            {
                var blade=r.shovel.TransformPoint(new Vector3(0,-.86f,.14f));
                AddSnowPlume(new Clump{p=blade,v=new Vector3(edge.x*1.8f,1.25f,edge.y*1.8f),vol=r.takeoff*.55f,m=-1});
            }
            r.takeoff=0;
        }
    }
}
