using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        // Eastbound on west Storgatan. In game coordinates local +X is driver's left,
        // so the right-hand lane is on the positive-Z side of this eastbound centreline.
        static readonly Vector2 routeCentreStart = new(-152, 4.6f), routeCentreEnd = new(-118, 2.9f);
        static readonly Vector2 routeDirection = (routeCentreEnd - routeCentreStart).normalized;
        static readonly Vector2 rightLaneOffset = new Vector2(-routeDirection.y, routeDirection.x) * 2.5f;
        internal static readonly Vector2 CoworkerStart = routeCentreStart + rightLaneOffset, CoworkerEnd = routeCentreEnd + rightLaneOffset;
        internal const float CoworkerBladeAngle = -.46f;
        const float CoworkerSpeed = 2.4f;
        Loader coworker;
        readonly BladeFlow coworkerBlade = new();
        float coworkerDistance, coworkerRouteLength, coworkerWork, coworkerTurnStart, coworkerReturnStart;
        readonly System.Collections.Generic.HashSet<int> assignedCoworkerCells=new(), servicedCoworkerCells=new();
        const int CoworkerPlanVersion=3;
        int coworkerPlanShift;
        bool coworkerReported;
        readonly System.Collections.Generic.List<(Vector2 p,float metres)> coworkerRound=new();
        // The short lane contract is retained only for the old isolated geometry regression.
        bool ProbeCoworkerLane=>Boot.Arg("-autotest") is "coworker" or "coworker-bank";
        internal float CoworkerRoundLength=>coworkerRouteLength;
        void PlanCoworkerRound()
        {
            coworkerRound.Clear();assignedCoworkerCells.Clear();coworkerRouteLength=coworkerTurnStart=coworkerReturnStart=0;
            coworkerPlanShift=shift.n;
            bool larger=shift.n%2==0;
            float choice=larger?.32f:-.24f;
            var points=ProbeCoworkerLane?new[]{CoworkerStart,CoworkerEnd}:new[]{
                CoworkerStart,CoworkerEnd,new Vector2(-45,2.5f),new Vector2(-29,.45f),
                new Vector2(8,.45f),new Vector2(26,2.5f),new Vector2(38.4f,2.5f),
                new Vector2(38.85f,45),new Vector2(38.5f,86.5f),new Vector2(15,87.5f),
                new Vector2(-20,89.5f),new Vector2(-60,89.5f),new Vector2(-88,85.5f),
                new Vector2(-99.5f,68.5f),new Vector2(-102.5f,40),new Vector2(-101.6f,15),
                // Swing through the wide Storgatan junction, then cover the opposing lanes.
                new Vector2(-103.3f,6),new Vector2(-103.3f,2.5f+choice),new Vector2(-101.6f,.45f+choice),
                new Vector2(-98.4f,.45f),new Vector2(-96.7f,2.5f),new Vector2(-96.7f,5.8f),new Vector2(-98.3f,15),
                new Vector2(-99.3f,40),new Vector2(-96.5f,67.5f),new Vector2(-87,82.5f),
                new Vector2(-60,86.5f),new Vector2(-20,86.5f),new Vector2(15,84.5f),new Vector2(41.5f,83.5f),
                new Vector2(42.5f,45),new Vector2(41.9f,-2.4f),new Vector2(-29,-2.5f),new Vector2(-100,-.5f),
                new Vector2(-151,2.05f),new Vector2(-156.4f,2.0f),new Vector2(-158.4f,3.4f+choice),
                new Vector2(-157.4f,5.15f+choice),new Vector2(-153,4.65f),new Vector2(-145,3.93f),
                new Vector2(-120,2.60f),new Vector2(larger?-98:-103,1.72f)
            };
            void Add(Vector2 p)
            {
                if(coworkerRound.Count>0) coworkerRouteLength+=Vector2.Distance(coworkerRound[^1].p,p);
                coworkerRound.Add((p,coworkerRouteLength));
            }
            Add(points[0]);
            for(int i=1;i<points.Length-1;i++)
            {
                var pivot=points[i];
                var enter=Vector2.MoveTowards(pivot,points[i-1],Mathf.Min(6,Vector2.Distance(pivot,points[i-1])*.48f));
                var leave=Vector2.MoveTowards(pivot,points[i+1],Mathf.Min(6,Vector2.Distance(pivot,points[i+1])*.48f));
                if(i==16)coworkerTurnStart=coworkerRouteLength;
                if(i==23)coworkerReturnStart=coworkerRouteLength;
                for(int n=0;n<=16;n++)
                {
                    float t=n/16f;
                    Add(Vector2.Lerp(Vector2.Lerp(enter,pivot,t),Vector2.Lerp(pivot,leave,t),t));
                }
            }
            Add(points[^1]);
            if(!ProbeCoworkerLane) AssignCoworkerArea(larger);
        }
        void AssignCoworkerArea(bool larger)
        {
            // Include the full contracted width of west Storgatan, not just the two lane centres.
            // The outer snow-storage strips remain outside the assignment.
            float end=larger?-104:-110;
            for(int i=0;i<=N;i++) if(wx(i)>=-145 && wx(i)<=end)
                for(int j=0;j<=N;j++)
                {
                    int k=idx(i,j);float center=5-(wx(i)+160)*.05f;
                    if(kind[k]<7 && Mathf.Abs(wz(j)-center)<3.42f) assignedCoworkerCells.Add(k);
                }
            // Intersections and the two narrower streets have surveyed lane-centre strips.
            for(float metres=12;metres<coworkerRouteLength-8;metres+=.4f)
            {
                var hinge=CoworkerPoint(metres);
                var tangent=(CoworkerPoint(metres+1.25f)-CoworkerPoint(metres-.25f)).normalized;
                // Schedule clearance by the implement track, not the wheel centreline:
                // the front attachment overhang takes a different arc at intersections.
                const float nominalLift=-.55f;
                var heading=Ry(Mathf.Atan2(tangent.x,tangent.y));
                var cutter=heading*(ARM_PIVOT+Rx(-nominalLift)*(Vector3.forward*ARM_L)+
                    Ry(CoworkerBladeAngle)*new Vector3(0,-.35f,PLOW_Z));
                var p=hinge+new Vector2(cutter.x,cutter.z);
                if(p.x<-105 && p.y>-4 && p.y<11)continue;
                int i=clamp(Mathf.RoundToInt((p.x+HALF)/CS),2,N-2),j=clamp(Mathf.RoundToInt((p.y+HALF)/CS),2,N-2);
                for(int dj=-1;dj<=1;dj++)for(int di=-1;di<=1;di++)
                {
                    int k=idx(i+di,j+dj);
                    if(kind[k]<7 && (new Vector2(wx(i+di),wz(j+dj))-p).sqrMagnitude<.82f*.82f)assignedCoworkerCells.Add(k);
                }
            }
        }
        Vector2 CoworkerPoint(float dist)
        {
            dist=Mathf.Clamp(dist,0,coworkerRouteLength);
            int a=0,b=coworkerRound.Count-1;
            while(b-a>1){int m=(a+b)/2;if(coworkerRound[m].metres<dist)a=m;else b=m;}
            return Vector2.Lerp(coworkerRound[a].p,coworkerRound[b].p,Mathf.InverseLerp(coworkerRound[a].metres,coworkerRound[b].metres,dist));
        }
        void SetCoworkerPathPose(float distance)
        {
            var p=CoworkerPoint(distance);
            var f=CoworkerPoint(distance+1.25f)-CoworkerPoint(distance-.25f);
            var r=CoworkerPoint(distance+.25f)-CoworkerPoint(distance-1.25f);
            var L=coworker;
            L.x=p.x;L.z=p.y;L.tF=L.yaw=Mathf.Atan2(f.x,f.y);L.tR=Mathf.Atan2(r.x,r.y);
            L.phi=L.tF-L.tR;
            PoseCoworker();
        }
        void ResetCoworkerRound()
        {
            if(coworker==null)return;
            if(coworkerPlanShift!=shift.n)PlanCoworkerRound();
            coworkerDistance=coworkerWork=coworker.v=0;
            servicedCoworkerCells.Clear();coworkerReported=false;
            System.Array.Clear(coworkerBlade.snow,0,coworkerBlade.snow.Length);
            SettleDryPatch(dryHelper,coworker,0);
            dryHelper.Grid=null;dryHelper.SavedCarry=null;
            coworkerBlade.direction=0;
            SetCoworkerPathPose(0);
        }
        internal string CoworkerProgress=>CoworkerFinished?"Klar":$"{servicedCoworkerCells.Count}/{assignedCoworkerCells.Count} rutor";
        internal float CoworkerDistance => coworkerDistance;
        internal bool CoworkerFinished => coworker != null && coworkerDistance >= coworkerRouteLength && coworker.v == 0 && servicedCoworkerCells.Count==assignedCoworkerCells.Count;
        bool CoworkerBeaconRequired=>coworker!=null && shift.started && !shift.over && coworkerDistance<coworkerRouteLength;
        internal Transform CoworkerBody => coworker?.g;

        void BuildCoworker()
        {
            PlanCoworkerRound();
            var dir = CoworkerEnd-CoworkerStart;
            coworker = CreateLoader(CoworkerStart.x,CoworkerStart.y,Mathf.Atan2(dir.x,dir.y),-.63f,false);
            coworker.g.name = "Coworker loader";
            coworker.fg.name = "Coworker front frame";
            coworker.tool = "plow";
            coworker.plow.gameObject.SetActive(true);
            coworker.bucket.gameObject.SetActive(false);
        }

        void UpdateCoworker(float dt)
        {
            if(coworker==null)return;
            if(!shift.started||shift.over||coworkerDistance>=coworkerRouteLength)
            {
                SettleDryPatch(dryHelper,coworker,dt);return;
            }
            var L = coworker;
            // The full contract must fit a standard 1× shift. Retain the original
            // slower pass for the isolated lane geometry fixture.
            var headingNow=(CoworkerPoint(coworkerDistance+1)-CoworkerPoint(coworkerDistance-1)).normalized;
            var headingAhead=(CoworkerPoint(coworkerDistance+4)-CoworkerPoint(coworkerDistance+1)).normalized;
            float corner=Mathf.InverseLerp(4,24,Vector2.Angle(headingNow,headingAhead));
            float speed=ProbeCoworkerLane?CoworkerSpeed:Mathf.Lerp(3.28f,2.35f,corner);
            float next=Mathf.MoveTowards(coworkerDistance,coworkerRouteLength,speed*dt);
            var p=CoworkerPoint(next);
            var tangent=CoworkerPoint(next+1.25f)-CoworkerPoint(next-1.25f);
            var yaw=Mathf.Atan2(tangent.x,tangent.y);
            foreach(var point in loaderPts(p.x,p.y,yaw,yaw))
                if (obstacleHit(point.x,point.y,1.2f,"coworker")) { L.v=0; return; }
            var blade=coworkerBlade;
            blade.previousA=L.plow.TransformPoint(new Vector3(-plowHW,-.35f,PLOW_Z));
            blade.previousB=L.plow.TransformPoint(new Vector3(plowHW,-.35f,PLOW_Z));
            float step = next-coworkerDistance;
            coworkerDistance = next;
            L.v=step/dt; L.spin+=step/.7f;
            SetCoworkerPathPose(next);
            WorkPlow(L,dt,default,coworkerBlade);
            if (next < coworkerRouteLength) return;
            L.v=0;
            // Drain the remaining blade load through the same shoulder outlet before parking.
            SettleDryPatch(dryHelper,L,dt);
            coworkerReported=CoworkerFinished;
            Toast(coworkerReported?"Kollegan har plogat klart sitt område.":"Kollegans runda slut – snö kvar i området.");
        }

        internal void RestartCoworkerCheck()=>ResetCoworkerRound();

        internal bool CheckCoworkerRound(System.Action<string> capture=null)
        {
            float[] legWork=new float[3];bool turned=false;
            bool restored=false, beaconOk=true;
            var rig=machineLights["coworker"];
            float rotorTravel=0;var rotor=rig.rotor.localRotation;
            float wallet=Profile.Wallet,workSeconds=0;
            for(int i=0;i<14500 && coworkerDistance<coworkerRouteLength;i++)
            {
                float start=coworkerDistance, volume=coworkerWork;
                time+=.05f;workSeconds+=.05f;UpdateCoworker(.05f);UpdateTownTraffic(.05f);
                if(i%8==0)
                {
                    UpdateMachineLights();
                    if(coworkerDistance<coworkerRouteLength && coworker.v>.05f)
                    {
                        beaconOk &= rig.beacon && rig.ramp.Count>0;
                        rotorTravel+=Quaternion.Angle(rotor,rig.rotor.localRotation);
                    }
                    rotor=rig.rotor.localRotation;
                }
                int leg=start<coworkerTurnStart?0:start<coworkerReturnStart?1:2;
                legWork[leg]+=coworkerWork-volume;
                turned|=leg==1 && coworkerDistance>start && coworker.g.forward.z>.65f;
                if(capture!=null && start<24 && coworkerDistance>=24)
                {
                    var focus=coworker.g.position;
                    var toward=rig.rotor.forward; toward.y=0; toward.Normalize();
                    var eye=focus+toward*7+Vector3.up*3.8f;
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(focus+Vector3.up*1.6f-eye));
                    UpdateMachineLights();UpdateTerrain();capture("working_beacon");
                }
                if(!restored && coworkerDistance>coworkerRouteLength*.48f)
                {
                    var saved=MakeCore();var pos=coworker.g.position;
                    dryHelper.Grid=null;dryHelper.SavedCarry=saved.dryHelperCarry;
                    RestoreCoworker(saved);
                    restored=Vector3.Distance(pos,coworker.g.position)<.001f && Mathf.Abs(coworkerWork-saved.coworkerWork)<.001f;
                }
            }
            UpdateMachineLights();
            beaconOk &= !rig.beacon && rotorTravel>360;
            Debug.Log($"TEST coworker beacon: {rig.ramp.Count} lenses, rotated {rotorTravel:F0} degrees, off after work {!rig.beacon}");
            float finish=coworkerDistance,workAtStop=coworkerWork;
            for(int i=0;i<80;i++)UpdateCoworker(.05f);
            Debug.Log($"TEST coworker round: {finish:F1}/{coworkerRouteLength:F1} m at ({coworker.x:F1},{coworker.z:F1}); outbound {legWork[0]:F1}, turnaround {legWork[1]:F1}, return {legWork[2]:F1} m3; turned {turned}; restored {restored}; stable {CoworkerFinished && workAtStop==coworkerWork}; serviced {servicedCoworkerCells.Count}/{assignedCoworkerCells.Count}; shift {shift.n}, elapsed {workSeconds:F1}s of 360s at 1x");
            int missing=0;foreach(int k in assignedCoworkerCells)if(!servicedCoworkerCells.Contains(k)&&missing++<160) Debug.Log($"TEST missed work at ({wx(k%ROW):F1},{wz(k/ROW):F1}) depth {h[k]-hMin[k]:F2}");
            return workSeconds<360 && beaconOk && coworkerRouteLength>850 && restored && turned && CoworkerFinished && workAtStop==coworkerWork && finish==coworkerDistance &&
                legWork[0]>100 && legWork[2]>100 && Profile.Wallet==wallet;
        }

        void WorkPlowOutlet()
        {
            var L=coworker;
            var a=L.plow.TransformPoint(new Vector3(-plowHW,-.35f,PLOW_Z));
            var b=L.plow.TransformPoint(new Vector3(plowHW,-.35f,PLOW_Z));
            var side=(coworkerBlade.direction>0?b-a:a-b); side.y=0; side.Normalize();
            if(coworkerBlade.direction!=0)
                RollPlowSnow(L,coworkerBlade,a,b,side.x,side.z,Mathf.Sin(L.yaw),Mathf.Cos(L.yaw),10);
        }

        void PoseCoworker()
        {
            var L=coworker;
            var w=wheelHeights(wheelSpots(L.x,L.z,L.tF,L.tR));
            L.y=(w[0]+w[1]+w[2]+w[3])*.25f;
            L.pitch=Mathf.Atan2((w[0]+w[1]-w[2]-w[3])*.5f,2*HALF_WB);
            L.rollF=Mathf.Atan2(w[1]-w[0],2.1f); L.rollR=Mathf.Atan2(w[3]-w[2],2.1f);
            PoseLoader(L);
        }

        void RestoreCoworker(SaveCore c)
        {
            if(coworker==null) return;
            if(coworkerPlanShift!=shift.n)PlanCoworkerRound();
            servicedCoworkerCells.Clear();
            if(c.coworkerPlanVersion==CoworkerPlanVersion && c.coworkerServiced!=null)
            {
                foreach(int id in c.coworkerServiced)if(assignedCoworkerCells.Contains(id))servicedCoworkerCells.Add(id);
                coworkerDistance=Mathf.Clamp(c.coworkerDistance,0,coworkerRouteLength);
                coworkerWork=c.coworkerWork;
            }
            else {coworkerDistance=coworkerWork=0;}
            coworker.v=0;
            if(c.coworkerSnow?.Length==coworkerBlade.snow.Length)
            {
                System.Array.Copy(c.coworkerSnow,coworkerBlade.snow,c.coworkerSnow.Length);
                coworkerBlade.direction=c.coworkerBladeDirection;
            }
            SetCoworkerPathPose(coworkerDistance);
        }
    }
}
