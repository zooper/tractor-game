using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        // Through traffic uses the westbound right-hand lane of the authored Storgatan.
        // A departing car is retired at the map edge; a new trip enters at the opposite edge.
        const float TrafficLimit=169, TrafficLength=TrafficLimit*2, TrafficLane=2.65f;
        Transform trafficCar;
        float trafficDistance, trafficHold, trafficSpeed, trafficLaneOffset=TrafficLane;
        float trafficTargetOffset=TrafficLane;
        const float TrafficWallDepth=.44f;
        static readonly float[] TrafficCandidates={1.35f,2.15f,2.65f,3.38f};
        int trafficTrips;
        float[] trafficRoad;
        void BuildTownTraffic()
        {
            foreach(var obj in Json.A(Json.Get(snowMap,"streets")))
            {
                var street=Json.O(obj);
                if(Json.S(Json.Get(street,"n"))=="Storgatan") {trafficRoad=Json.Floats(Json.Get(street,"p"));break;}
            }
            if(trafficRoad==null || trafficRoad.Length<4) return;
            trafficCar=Models.Instance("car_sedan");
            if(!trafficCar) return;
            trafficCar.SetParent(world,false);
            var driver=Models.Instance("seated_driver");
            if(driver)
            {
                driver.SetParent(trafficCar,false);
                driver.localPosition=new Vector3(.33f,.67f,-.20f);
                driver.localScale=Vector3.one*.73f;
            }
            trafficCar.gameObject.SetActive(false);
        }
        Vector2 TrafficPoint(float distance,float lane=TrafficLane)
        {
            float x=TrafficLimit-distance;
            for(int i=0;i<trafficRoad.Length-3;i+=2)
                if(x<=trafficRoad[i+2] || i==trafficRoad.Length-4)
                    return new Vector2(x,Mathf.Lerp(trafficRoad[i+1],trafficRoad[i+3],Mathf.InverseLerp(trafficRoad[i],trafficRoad[i+2],x))-lane);
            return default;
        }
        void PoseTownTraffic()
        {
            var p=TrafficPoint(trafficDistance,trafficLaneOffset);
            var d=TrafficPoint(trafficDistance+1.7f,trafficLaneOffset)-TrafficPoint(trafficDistance-1.7f,trafficLaneOffset);
            trafficCar.SetPositionAndRotation(new Vector3(p.x,snowTyreSupport(p.x,p.y),p.y),Quaternion.LookRotation(new Vector3(d.x,0,d.y)));
        }
        void UpdateTownTraffic(float dt)
        {
            if(!trafficCar || !shift.started || shift.over) return;
            if(trafficHold>0) {trafficHold-=dt;return;}
            if(!trafficCar.gameObject.activeSelf)
            {
                var entry=TrafficPoint(4);
                if(obstacleHit(entry.x,entry.y,1.25f,"traffic")) return;
                trafficDistance=trafficSpeed=0;trafficLaneOffset=trafficTargetOffset=TrafficLane;
                PoseTownTraffic();trafficCar.gameObject.SetActive(true);
            }
            float clearance=TrafficSnowPlan(out float snowSpeed);
            bool blocked=false;
            for(float probe=.65f;probe<=4.45f;probe+=.65f)
            {
                float ahead=trafficDistance+probe;
                if(ahead<3 || ahead>TrafficLength-3)continue; // portals lie past the kinematic map margin
                var p=TrafficPoint(ahead,Mathf.MoveTowards(trafficLaneOffset,trafficTargetOffset,probe*.12f));
                if(obstacleHit(p.x,p.y,1.16f,"traffic")) {blocked=true;break;}
            }
            var me=Me();
            bool signalsNear=Signaling && (new Vector2(me.x-trafficCar.position.x,me.z-trafficCar.position.z)).sqrMagnitude<100;
            float target=blocked?0:Mathf.Min(signalsNear?1.25f:5.2f,snowSpeed);
            trafficSpeed=Mathf.MoveTowards(trafficSpeed,target,(target<trafficSpeed?12:2.4f)*dt);
            float step=Mathf.Min(trafficSpeed*dt,clearance);
            if(step<.0001f && clearance<.03f)trafficSpeed=0;
            float laneNext=Mathf.MoveTowards(trafficLaneOffset,trafficTargetOffset,step*.12f);
            if(step>0 && TrafficFootprintSnow(trafficDistance+step,laneNext)>=TrafficWallDepth)
            {step=trafficSpeed=0;laneNext=trafficLaneOffset;}
            trafficLaneOffset=laneNext;
            trafficDistance=Mathf.Min(TrafficLength,trafficDistance+step);
            PoseTownTraffic();
            if(trafficDistance<TrafficLength)return;
            trafficCar.gameObject.SetActive(false);trafficSpeed=0;trafficHold=24;trafficTrips++;
        }
        float TrafficFootprintSnow(float distance,float lane)
        {
            float max=0;
            for(int row=-1;row<=1;row++)
            {
                float at=distance+row*1.66f;
                if(at<0 || at>TrafficLength)continue;
                var p=TrafficPoint(at,lane);
                for(int side=-1;side<=1;side++)
                {
                    float z=p.y+side*.79f;
                    max=Mathf.Max(max,heightAt(p.x,z)-sampleAt(gnd,p.x,z));
                }
            }
            return max;
        }
        // Candidate trajectories share one direction and stay entirely in its 4.5 m half
        // of Storgatan. A shallow lateral rate prevents an instantaneous dodge.
        float TrafficSnowPlan(out float speed)
        {
            float best=float.PositiveInfinity,bestFree=0,bestSnow=0;
            float chosen=trafficLaneOffset;
            for(int c=-1;c<TrafficCandidates.Length;c++)
            {
                float candidate=c<0?trafficTargetOffset:TrafficCandidates[c];
                float free=12,depth=0;int samples=0;
                for(float ahead=.35f;ahead<=12;ahead+=.6f)
                {
                    if(trafficDistance+ahead>TrafficLength-3)break;
                    float lane=Mathf.MoveTowards(trafficLaneOffset,candidate,ahead*.12f);
                    // Sample the front, centre and rear along each swept candidate.
                    for(int row=-1;row<=1;row++)
                    {
                        var p=TrafficPoint(trafficDistance+ahead+row*1.66f,lane);
                        for(int side=-1;side<=1;side++)
                        {
                            float z=p.y+side*.79f;
                            float snow=Mathf.Max(0,heightAt(p.x,z)-sampleAt(gnd,p.x,z));
                            depth+=snow;samples++;
                            // Check the swept envelope rather than just the route centre.
                            if(snow>=TrafficWallDepth && row>=0)free=Mathf.Min(free,Mathf.Max(0,ahead-.95f));
                        }
                    }
                }
                float mean=depth/Mathf.Max(1,samples);
                float score=(12-free)*1.6f+mean*12+Mathf.Abs(candidate-trafficTargetOffset)*.32f;
                if(score>=best)continue;
                best=score;bestFree=free;bestSnow=mean;chosen=candidate;
            }
            trafficTargetOffset=chosen;
            float depthLimit=Mathf.Lerp(5.2f,2.3f,Mathf.InverseLerp(.045f,.34f,bestSnow));
            speed=Mathf.Min(depthLimit,Mathf.Sqrt(2*3f*bestFree));
            return bestFree;
        }
        bool TownTrafficHit(float x,float z,float radius,string self)
        {
            if(!trafficCar || !trafficCar.gameObject.activeSelf || self=="traffic") return false;
            var q=trafficCar.InverseTransformPoint(new Vector3(x,trafficCar.position.y,z));
            float clearance=self=="coworker"?.75f:1;
            return Mathf.Abs(q.x)<.76f+radius*clearance && Mathf.Abs(q.z)<1.9f+radius*clearance;
        }
        internal bool CheckSnowTraffic()
        {
            if(!trafficCar)return false;
            void Patch(int mode)
            {
                for(int i=0;i<=N;i++) if(wx(i)>64 && wx(i)<135)
                    for(int j=0;j<=N;j++)
                    {
                        float x=wx(i),z=wz(j),center=TrafficPoint(TrafficLimit-x,0).y;
                        if(Mathf.Abs(z-center)>6)continue;
                        int k=idx(i,j);float off=center-z;
                        h[k]=gnd[k]+(mode==1 && x<107 && off>2.75f?.83f:mode==2 && x<107 && x>87?.85f:0);
                    }
            }
            void Spawn(){trafficDistance=36;trafficSpeed=0;trafficLaneOffset=trafficTargetOffset=TrafficLane;trafficHold=0;trafficCar.gameObject.SetActive(true);PoseTownTraffic();}
            Patch(1);Spawn();float minLane=trafficLaneOffset;bool legal=true;float turn=0,peak=0;
            for(int i=0;i<315;i++)
            {
                float old=trafficLaneOffset;UpdateTownTraffic(.05f);minLane=Mathf.Min(minLane,trafficLaneOffset);
                legal &= trafficLaneOffset-.79f>0 && trafficLaneOffset+.79f<4.5f;
                turn=Mathf.Max(turn,Mathf.Abs(old-trafficLaneOffset));
                peak=Mathf.Max(peak,TrafficFootprintSnow(trafficDistance,trafficLaneOffset));
            }
            float oneSide=trafficDistance;
            Patch(2);Spawn();for(int i=0;i<240;i++)UpdateTownTraffic(.05f);
            float stopped=trafficDistance;
            for(int i=0;i<60;i++)UpdateTownTraffic(.05f);
            bool waited=trafficSpeed==0 && Mathf.Abs(stopped-trafficDistance)<.01f && TrafficLimit-stopped>108;
            Patch(0);for(int i=0;i<200;i++)UpdateTownTraffic(.05f);
            bool resumed=trafficDistance>stopped+21;
            Debug.Log($"TEST snow traffic: one side {oneSide:F1} m, inward offset {minLane:F2}, legal {legal}, max lateral step {turn:F3}, max footprint snow {peak:F2} m; blocked x {TrafficLimit-stopped:F2}, waited {waited}, cleared/resumed {resumed}");
            return oneSide>69 && minLane<2.15f && legal && turn<.035f && peak<TrafficWallDepth && waited && resumed;
        }
        internal bool CheckTrafficTraversal()
        {
            if(!trafficCar || coworker==null)return false;
            // This is the clear-road yielding and portal regression; snow is staged independently.
            for(int i=0;i<=N;i++)
            {
                float z=TrafficPoint(TrafficLimit-wx(i),0).y;
                int center=Mathf.RoundToInt((z+HALF)/CS);
                for(int j=Mathf.Max(0,center-9);j<=Mathf.Min(N,center+9);j++) if(kind[idx(i,j)]<7)h[idx(i,j)]=gnd[idx(i,j)];
            }
            var old=new Vector2(loader.x,loader.z);
            void Place(Vector2 p){loader.x=p.x;loader.z=p.y;loader.tF=loader.tR=loader.yaw=-Mathf.PI/2;}
            Place(TrafficPoint(28));
            trafficHold=trafficSpeed=trafficDistance=0;trafficCar.gameObject.SetActive(false);
            for(int i=0;i<220;i++)UpdateTownTraffic(.05f);
            float stop=trafficDistance;
            for(int i=0;i<60;i++)UpdateTownTraffic(.05f);
            bool yields=stop>12 && stop<25 && trafficDistance==stop && trafficSpeed==0;
            Place(old);
            float maxHeading=0;int westernCrossings=0;
            for(int i=0;i<1900 && trafficTrips==0;i++)
            {
                float before=trafficDistance;UpdateTownTraffic(.05f);
                if(!trafficCar.gameObject.activeSelf)continue;
                maxHeading=Mathf.Max(maxHeading,Vector3.Angle(Vector3.left,trafficCar.forward));
                if(TrafficLimit-before>-150 && trafficCar.position.x<=-150)westernCrossings++;
            }
            bool exited=trafficTrips==1 && !trafficCar.gameObject.activeSelf;
            for(int i=0;i<510;i++)UpdateTownTraffic(.05f);
            bool next=trafficCar.gameObject.activeSelf && trafficCar.position.x>160 && trafficTrips==1;
            Debug.Log($"TEST traffic traversal: yielded at {stop:F2} m ({yields}), passed west helper once ({westernCrossings}), heading within {maxHeading:F1} deg of west, distance {trafficDistance:F1} m, exited {exited}, new eastern trip {next}");
            return yields && westernCrossings==1 && maxHeading<8 && exited && next;
        }
    }
}
