using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        internal bool CheckPlowSweep(System.Action<string> capture)
        {
            const float left=-96,right=-60,lane=2.8f;
            (int x0,int x1,int z0,int z1) window=(
                Mathf.RoundToInt((left-12+HALF)/CS),Mathf.RoundToInt((right+18+HALF)/CS),
                Mathf.RoundToInt((lane-15+HALF)/CS),Mathf.RoundToInt((lane+18+HALF)/CS));
            bool Road(float x,float z)=> x>left+4 && x<right+3 && Mathf.Abs(z-lane)<1.36f;
            void Prepare(bool onlyLane,float depth=.33f)
            {
                for(int j=window.z0;j<=window.z1;j++)for(int i=window.x0;i<=window.x1;i++)
                {
                    int k=idx(i,j);bool road=Road(wx(i),wz(j));
                    if(onlyLane && !road)continue;
                    kind[k]=0;gnd[k]=hMin[k]=0;h[k]=road?depth:0;dirtyCell(k);
                }
                plume.Clear();
            }
            (float total,float road,float low,float high) Measure()
            {
                float total=0,road=0,low=0,high=0;
                for(int j=window.z0;j<=window.z1;j++)for(int i=window.x0;i<=window.x1;i++)
                {
                    float x=wx(i),z=wz(j),m=h[idx(i,j)]*A;total+=m;
                    if(Road(x,z))road+=m;
                    else if(x>left+7 && x<right-4)
                    {
                        if(z<lane-1.45f)low+=m;
                        if(z>lane+1.45f)high+=m;
                    }
                }
                return(total,road,low,high);
            }
            (float cut,float load,float grains) Pass(float speed,int fps,float angle,float edgeHeight=0,bool curve=false,float along=0,bool picture=false)
            {
                active="loader";SetSnowTool("plow");
                var l=loader;l.pitch=l.rollF=l.rollR=l.phi=0;
                plowAng=angle;l.a=-.63f;
                void Pose(float d)
                {
                    l.x=left+d;l.z=lane+along+(curve?1.1f*Mathf.Sin(d*.14f):0);
                    l.tF=l.tR=l.yaw=Mathf.Atan2(1,curve?.154f*Mathf.Cos(d*.14f):0);
                    l.y=0;PoseLoader();
                    var p=l.plow.TransformPoint(new Vector3(0,-.35f,PLOW_Z));
                    l.y=edgeHeight-p.y;PoseLoader();
                }
                Pose(0);RememberPlayerEdge();float before=moved,load=0,maxGrains=0;
                int samples=0;
                int frames=Mathf.CeilToInt((right-left)*fps/speed);
                for(int i=0;i<frames;i++)
                {
                    int sub=SnowToolSteps(speed,1f/fps);
                    for(int n=1;n<=sub;n++)
                    {
                        float dist=Mathf.Min(right-left,(i+n/(float)sub)*speed/fps);
                        Pose(dist);l.v=speed;
                        WorkPlow(l,1f/(fps*sub),new Inp{up=edgeHeight>.045f?1:0},playerBlade);
                        load+=speed-l.v;samples++;
                    }
                    maxGrains=Mathf.Max(maxGrains,plume.Count);
                    if(picture && i==frames/2 && capture!=null)
                    {
                        ApplyTime(0);UpdateTerrain();
                        Vector3 look=new Vector3(l.x+2,1,l.z),eye=look+new Vector3(-5,5,4);
                        cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye));
                        DrawClumps(0);capture("plow_mid_pass");
                    }
                    // Expire the visual budget for this scripted pass exactly as normal drawing does.
                    for(int n=plume.Count-1;n>=0;n--)
                    {var p=plume[n];p.life-=1f/fps;if(p.life<=0)plume.RemoveAt(n);else plume[n]=p;}
                }
                DropBladeSnow();
                return(moved-before,load/Mathf.Max(1,samples),maxGrains);
            }
            Prepare(false);var initial=Measure();var slow=Pass(2,30,-.46f);var slower=Measure();
            Prepare(false);var fast=Pass(6,60,-.46f,picture:true);var straight=Measure();
            Prepare(false);var highHz=Pass(6,120,-.46f);var highRate=Measure();
            Prepare(false);var opposite=Pass(6,60,.46f);var reversed=Measure();
            Prepare(false);var curved=Pass(4,50,-.46f,curve:true);var bend=Measure();
            Prepare(false);var raised=Pass(4,60,-.46f,.62f);var untouched=Measure();
            Prepare(false);var partial=Pass(4,60,-.46f,.15f);var residual=Measure();
            Prepare(false);Pass(4,60,-.46f);var first=Measure();
            Prepare(true);var refill=Measure();Pass(4,60,-.46f);var repeat=Measure();
            var recut=Pass(2,60,.46f,along:repeat.high>repeat.low?3.35f:-3.35f);var last=Measure();
            Prepare(false,.09f);var shallow=Pass(4,60,-.46f);
            Prepare(false,.75f);var deep=Pass(4,60,-.46f);
            bool resistance=deep.load>shallow.load*2 && shallow.load>0;
            Debug.Log($"TEST plow resistance: 9/75 cm, average speed loss per fixed step {shallow.load:F4}/{deep.load:F4} m/s");
            bool mass=true;foreach(float sum in new[]{slower.total,straight.total,highRate.total,reversed.total,bend.total,untouched.total,residual.total,first.total})mass &= Mathf.Abs(sum-initial.total)<.045f;
            mass &= Mathf.Abs(repeat.total-refill.total)<.045f && Mathf.Abs(last.total-repeat.total)<.045f;
            float Side((float total,float road,float low,float high) m)=>Mathf.Max(m.low,m.high);
            bool routed=straight.high>straight.low+4 && reversed.low>reversed.high+4 && bend.high>bend.low+3;
            bool depth=raised.cut<.0001f && Mathf.Abs(untouched.road-initial.road)<.001f && residual.road>initial.road*.36f && residual.road<initial.road*.60f;
            bool cadence=Mathf.Abs(fast.cut-highHz.cut)<.20f && Mathf.Abs(Side(straight)-Side(highRate))<.75f;
            bool follow=Side(repeat)>Side(first)*1.65f && recut.cut>3 && mass;
            Debug.Log($"TEST sweep: 30 Hz slow cut {slow.cut:F2}, 60/120 Hz fast {fast.cut:F2}/{highHz.cut:F2}, plume maxima {slow.grains}/{fast.grains}; straight L/R {straight.low:F2}/{straight.high:F2}, opposite {reversed.low:F2}/{reversed.high:F2}, curve {bend.low:F2}/{bend.high:F2}");
            Debug.Log($"TEST sweep: raised cut {raised.cut:F4}, 15 cm edge left road {residual.road/initial.road:P0}, bank {Side(first):F2} → {Side(repeat):F2}, recut {recut.cut:F2}, mass {mass}, cadence {cadence}, depth {depth}, routed {routed}, follow {follow}");
            return resistance && mass && routed && depth && cadence && follow && fast.grains>slow.grains && curved.cut>8 && opposite.cut>15;
        }
    }
}
