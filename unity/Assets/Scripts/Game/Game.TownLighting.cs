using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        readonly List<Vector3> streetHeads=new();
        readonly List<Light> streetLights=new();
        readonly List<Renderer> streetLenses=new(),litWindows=new();
        readonly List<int> windowSchedule=new();
        readonly MaterialPropertyBlock townGlow=new();
        Material lensMat,windowMat;
        const float RoadLightPower=5.6f;
        float lightRefresh;

        void BuildTownLighting()
        {
            if(!SNOW) return;
            lensMat=Mats.Std(0xd2c4a3,.92f);
            windowMat=Mats.Std(0x755243,.85f);
            var poles=new List<Vector2>();
            void Lamp(Vector2 pole,Vector2 arm,float height)
            {
                var head=pole+arm*.91f;
                var p=new Vector3(head.x,height-.081f,head.y);
                var lens=Kit.Box(.37f,.06f,.19f,lensMat,p.x,p.y-.032f,p.z,world,false);
                lens.rotation=Quaternion.Euler(0,Mathf.Atan2(-arm.y,arm.x)*Mathf.Rad2Deg,0);
                streetLenses.Add(lens.GetComponent<Renderer>());
                streetHeads.Add(p);
                var lamp=Node("Streetlight pool",world,p.x,p.y-.08f,p.z).gameObject.AddComponent<Light>();
                lamp.type=LightType.Spot;lamp.range=19;lamp.intensity=0;lamp.spotAngle=106;lamp.innerSpotAngle=52;
                lamp.shadows=LightShadows.None;lamp.color=new Color(1,.83f,.63f);
                lamp.transform.rotation=Quaternion.Euler(90,0,0);lamp.enabled=false;streetLights.Add(lamp);
            }
            // Match winter_towns.py: the road fixture stays in one place throughout its fade.
            foreach(var road in sroads)
            {
                if(road.walk || road.off!=0 || road.w<5) continue;
                float offset=7;
                for(int i=0;i+3<road.p.Length;i+=2)
                {
                    var a=new Vector2(road.p[i],road.p[i+1]); var b=new Vector2(road.p[i+2],road.p[i+3]);
                    float length=Vector2.Distance(a,b); if(length<.01f) continue;
                    var dir=(b-a)/length; var across=new Vector2(dir.y,-dir.x);
                    for(;offset<length;offset+=VILLAGE?31:25)
                    {
                        var p=a+dir*offset+across*(road.w*.5f+1.25f);
                        if(Mathf.Abs(p.x)>=164 || Mathf.Abs(p.y)>=164 || poles.Exists(q=>(q-p).sqrMagnitude<=289)) continue;
                        poles.Add(p);Lamp(p,-across,5.5f);
                    }
                    offset-=length;
                }
            }
            if(VILLAGE)
                foreach(float x in new[]{65.2f,90.8f}) foreach(float z in new[]{71.2f,88.8f})
                    Lamp(new Vector2(x,z),new Vector2(x<78?1:-1,0),7.6f);

            int building=0;
            foreach(var bo in Json.A(Json.Get(snowMap,"buildings")))
            {
                var b=Json.O(bo);string style=Json.S(Json.Get(b,"st"));
                int id=building++;
                if(style=="depot" || style=="church" || style=="tower" || id%4==0)continue;
                var raw=Json.Floats(Json.Get(b,"p"));int count=raw.Length/2;
                float lo=Json.F(Json.Get(b,"b"),-.12f),hi=Json.F(Json.Get(b,"h"));
                if(count<3 || hi-lo<2 || (!VILLAGE && hi-lo>55))continue;
                var poly=new Vector2[count];float area=0;
                for(int i=0;i<count;i++)poly[i]=new Vector2(raw[2*i],raw[2*i+1]);
                for(int i=0;i<count;i++){var a=poly[i];var q=poly[(i+1)%count];area+=a.x*q.y-q.x*a.y;}
                if(area<0)System.Array.Reverse(poly);
                int floors=Mathf.Max(1,Mathf.RoundToInt((hi-lo)/3.3f));float step=(hi-lo)/floors;
                for(int j=0;j<count;j++)
                {
                    var a=poly[j];var delta=poly[(j+1)%count]-a;float length=delta.magnitude;
                    if(length<2)continue;
                    var dir=delta/length;var normal=new Vector2(dir.y,-dir.x);
                    int bays=Mathf.Max(1,Mathf.RoundToInt(length/(VILLAGE?3.4f:4.2f)));
                    for(int k=0;k<Mathf.Min(2,floors);k++) for(int i=0;i<bays;i++)
                    {
                        if(VILLAGE && k==0 && j==2 && i==bays/2)continue;
                        int seed=(id*67+j*19+k*11+i*31)%101;
                        if(seed%5>=2)continue;
                        var c=a+dir*((i+.5f)*length/bays)+normal*.123f;
                        if(Mathf.Abs(c.x)>161||Mathf.Abs(c.y)>161)continue;
                        float w=Mathf.Min(length/bays*.74f,style=="shop"?2.7f:1.48f);
                        float h=Mathf.Min(step*.7f,VILLAGE?1.55f:2.15f);
                        var pane=Kit.Box(w*.985f,h*.98f,.003f,windowMat,c.x,lo+(k+.55f)*step,c.y,world,false);
                        pane.rotation=Quaternion.LookRotation(new Vector3(normal.x,0,normal.y));
                        var r=pane.GetComponent<Renderer>();r.enabled=false;litWindows.Add(r);windowSchedule.Add(seed);
                    }
                }
            }
        }
        internal bool CheckTownLightApproach(System.Action<string> capture)
        {
            active="loader";shift.clock=300;RestoreClockView(timeIdx);
            int i=streetHeads.FindIndex(h=>Mathf.Abs(h.x)<40 && Mathf.Abs(h.z)<20);
            if(i<0)return false;
            var head=streetHeads[i];var lamp=streetLights[i];var fixedPosition=lamp.transform.position;
            float lens=0; int windows=0; float previous=0; bool smooth=true;
            for(int distance=86;distance>=14;distance--)
            {
                loader.x=head.x+distance;loader.z=head.z;
                lightRefresh=0;TickTownLighting();
                float value=lamp.intensity;
                smooth &= value>=previous-.001f && value-previous<RoadLightPower*.04f && lamp.transform.position==fixedPosition;
                previous=value;
                streetLenses[i].GetPropertyBlock(townGlow);lens=townGlow.GetColor("_Emission").r;
                windows=litWindows.FindAll(r=>r.enabled).Count;
                if(distance==82 || distance==50 || distance==22)
                {
                    var eye=new Vector3(head.x+distance,3,head.z-4);
                    cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(head-eye+Vector3.down*3));
                    capture?.Invoke($"0500_{distance:D2}m");
                }
            }
            var half=previous;
            shift.clock=375;RestoreClockView(timeIdx);lightRefresh=0;TickTownLighting();
            float dawn=lamp.intensity;
            shift.clock=420;RestoreClockView(timeIdx);lightRefresh=0;TickTownLighting();
            capture?.Invoke("0700_daylight");
            bool off=!lamp.enabled && !litWindows.Exists(r=>r.enabled);
            Debug.Log($"TEST town approach: 05:00 {windows}/{litWindows.Count} panes, distant lens emission {lens:F2}, smooth {smooth}, pools {half:F1} → {dawn:F1} → {lamp.intensity:F1}, daylight off {off}");
            return smooth && lens>1 && windows>0 && windows<litWindows.Count && half>RoadLightPower*.95f && dawn>0 && dawn<half && off;
        }

        float TownDarkness()
        {
            if(lightPreview>=0)return lightPreview==0?0:lightPreview==1?.55f:1;
            float c=Mathf.Repeat(SimulationClock,1440);
            return c<720 ? 1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(330,420,c)) :
                Mathf.SmoothStep(0,1,Mathf.InverseLerp(930,1020,c));
        }
        void TickTownLighting()
        {
            if(!SNOW || streetLights.Count==0 || time<lightRefresh) return;
            lightRefresh=time+.075f;
            float darkness=TownDarkness();var p=Me();
            townGlow.Clear();townGlow.SetColor("_Emission",new Color(2.5f,1.36f,.61f)*darkness);
            for(int i=0;i<streetLights.Count;i++)
            {
                var c=streetHeads[i];
                float distance=Vector2.Distance(new Vector2(c.x,c.z),new Vector2(p.x,p.z));
                float gain=darkness*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(32,80,distance)));
                var lamp=streetLights[i];lamp.intensity=RoadLightPower*gain;lamp.enabled=gain>.0001f;
                streetLenses[i].SetPropertyBlock(townGlow);
            }
            float clock=Mathf.Repeat(SimulationClock,1440);
            for(int i=0;i<litWindows.Count;i++)
            {
                int seed=windowSchedule[i];
                float awake=lightPreview>=0 || clock>=720 ? (seed%7<5?1:0) :
                    Mathf.SmoothStep(0,1,Mathf.InverseLerp(255+seed%7*10,275+seed%7*10,clock));
                float glow=darkness*awake;
                var r=litWindows[i];r.enabled=glow>.005f;
                if(r.enabled){townGlow.Clear();townGlow.SetColor("_Emission",new Color(1.65f,.64f,.19f)*glow);r.SetPropertyBlock(townGlow);}
            }
        }
    }
}
