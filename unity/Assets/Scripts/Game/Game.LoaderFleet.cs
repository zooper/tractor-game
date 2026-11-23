using System.Collections.Generic;
using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        internal sealed class LoaderRig
        {
            public Transform blower,auger,chute;
            public float chuteAngle=-1.4f,blowerBuffer,salt,angle=.3f;
            public bool blowerFloat,snowDumpArmed;
            public SnowDischarge discharge;
            public readonly BladeFlow blade=new();
            public readonly DryPatch dry=new();
            public Dictionary<string,Tool> tools;
            public string toolKey="bucket";
            public Item held;
        }
        const string ParkedLoaderKey="loader_parked";
        Loader parkedLoader;
        Vector2 loaderHome;
        void MountLoaderLever()
        {
            if(!SNOW||!loader.cabInterior)return;
            var lever=Models.Instance("plow_control");if(!lever)return;
            lever.SetParent(loader.cabInterior,false);lever.localPosition=new Vector3(-.45f,2.27f,-.62f);
            loader.plowLever=FindDeep(lever,"plow_lever");
        }
        void BuildParkedLoader(SaveCore save)
        {
            var primary=loader;
            loaderHome=new Vector2(primary.x,primary.z);
            Vector2 occupied=save==null?loaderHome:new Vector2(save.lx,save.lz);
            Vector2 p=loaderHome;
            bool found=false;
            foreach(float distance in new[]{8f,12f,17f,22f,30f,40f,50f})
            {
                for(int k=0;k<16;k++)
                {
                    float angle=primary.yaw+Mathf.PI*.5f+k*Mathf.PI*.125f;
                    var q=loaderHome+new Vector2(Mathf.Sin(angle),Mathf.Cos(angle))*distance;
                    if(Vector2.Distance(q,occupied)<6||Vector2.Distance(q,loaderHome)<6)continue;
                    bool blocked=false;
                    foreach(var pt in loaderPts(q.x,q.y,primary.yaw,primary.yaw))
                        blocked|=obstacleHit(pt.x,pt.y,1.65f,"parking")||SNOW&&ShedSnowBlocked(pt.x,pt.y);
                    for(int i=-1;i<=1;i++)blocked|=obstacleHit(q.x+i*.9f,q.y,1.4f,"parking");
                    if(blocked||Mathf.Abs(supportAt(q.x,q.y)-supportAt(loaderHome.x,loaderHome.y))>1.2f)continue;
                    p=q;found=true;break;
                }
                if(found)break;
            }
            if(!found)
            {
                var fallback=loaderHome+new Vector2(18,-9);
                p=Vector2.Distance(fallback,occupied)>6?fallback:loaderHome+new Vector2(-18,9);
            }
            loaderGauges.Clear();loaderDisplay=null;
            parkedLoader=CreateLoader(p.x,p.y,primary.yaw,SNOW?-.63f:.05f,true,save?.parkedLoaderModel is string model?model!= "loader":!primary.volvo);
            if(save?.parkedLoaderModel==FalkenLoaderId)FitFalkenLoader(parkedLoader);
            if(SNOW){BuildLoaderBlower();SetSnowTool("bucket");MountLoaderLever();}
            if(PIT)SetupPitTools(7);
            loader=primary;loaderGauges.Clear();loaderDisplay=null;BindLoaderGauges();
            if(SNOW)PosePlowSelection();
            gearOf[ParkedLoaderKey]=2;
        }
        static void SwapLoaderEntry<T>(Dictionary<string,T> entries,string slot)
        {
            bool a=entries.TryGetValue("loader",out T first),b=entries.TryGetValue(slot,out T second);
            if(b)entries["loader"]=second;else entries.Remove("loader");
            if(a)entries[slot]=first;else entries.Remove(slot);
        }
        void ExchangeLoaders(string slot=ParkedLoaderKey)
        {
            ref Loader other=ref (slot==FalkenParkingKey?ref falkenSlot:ref parkedLoader);
            if(other==null)return;
            loader.v=0;loader.vy=0;
            ResetLoaderCabPresentation();
            (loader,other)=(other,loader);
            SwapLoaderEntry(gearOf,slot);SwapLoaderEntry(fuel,slot);SwapLoaderEntry(climate,slot);
            if(climate.TryGetValue("loader",out var c))c.key="loader";
            if(climate.TryGetValue(slot,out c))c.key=slot;
            SwapLoaderEntry(machineLights,slot);SwapLoaderEntry(signals,slot);SwapLoaderEntry(cabKeys,slot);
            SwapLoaderEntry(seatedDrivers,slot);SwapLoaderEntry(rearViews,slot);
            bool running=runningEngines.Remove("loader"),parked=runningEngines.Remove(slot);
            if(running)runningEngines.Add(slot);if(parked)runningEngines.Add("loader");
            loaderGauges.Clear();loaderDisplay=null;BindLoaderGauges();
            loaderGlass.Clear();loaderGlassClear=false;BindLoaderGlass();BindLoaderWiper();
            dryTrackLoad=dryThrottle=0;dryLift=false;
            camYaw=null;PoseLoader();if(SNOW)PosePlowSelection();
            UpdateMachineLights();
        }
        void ResetLoaderCabPresentation()
        {
            UpdateLoaderGlass(false);
            if(loaderWiper)loaderWiper.localRotation=wiperRest;
            if(loaderDisplayTexture){loaderDisplayTexture.Release();Destroy(loaderDisplayTexture);loaderDisplayTexture=null;}
            loaderDisplayAt=0;
        }
        void BindLoaderWiper()
        { loaderWiper=FindDeep(loader.g,"winter_wiper");wiperRest=loaderWiper?loaderWiper.localRotation:Quaternion.identity; }
        bool TryBoardNearestLoader()
        {
            var p=new Vector2(pedestrian.x,pedestrian.z);
            float near=Vector2.Distance(p,new Vector2(loader.x,loader.z));
            float other=parkedLoader==null?float.PositiveInfinity:Vector2.Distance(p,new Vector2(parkedLoader.x,parkedLoader.z));
            float third=falkenSlot==null?float.PositiveInfinity:Vector2.Distance(p,new Vector2(falkenSlot.x,falkenSlot.z));
            if(Mathf.Min(near,other,third)>=3.4f)return false;
            if(third<near&&third<other)ExchangeLoaders(FalkenParkingKey);
            else if(other<near)ExchangeLoaders();
            active="loader";return true;
        }
        bool ParkedLoaderHit(float x,float z,float radius,string self)
        {
            bool Hit(Loader l,string key)
            {
                if(l==null||self==key||Mathf.Abs(l.x-x)>radius+4||Mathf.Abs(l.z-z)>radius+4)return false;
                foreach(var p in loaderPts(l.x,l.z,l.tF,l.tR))
                    if((p-new Vector2(x,z)).sqrMagnitude<(radius+1.2f)*(radius+1.2f))return true;
                return false;
            }
            return Hit(parkedLoader,ParkedLoaderKey)||Hit(falkenSlot,FalkenParkingKey);
        }
        internal Loader OtherLoader=>parkedLoader;
        internal void StageFleetTest()
        {
            active="loader";loader.load=.17f;moved=42;fuel["loader"]=.73f;Climate("loader").heat=2;
            if(SNOW)SetSnowTool("wide_plow");
        }
        internal bool CheckFleetSaved(string mode)
        {
            var saved=Save.Read(SCN);var c=saved?.core;if(c==null||parkedLoader==null)return false;
            bool ok=HasVolvoLoader==(c.loaderModel==VolvoLoaderId)&&parkedLoader.volvo!=HasVolvoLoader&&active==c.active&&
                Vector2.Distance(new Vector2(loader.x,loader.z),new Vector2(c.lx,c.lz))<.08f&&Mathf.Abs(loader.load-c.lload)<.001f&&Mathf.Abs(moved-c.moved)<.1f;
            ok &= Vector2.Distance(new Vector2(loader.x,loader.z),new Vector2(parkedLoader.x,parkedLoader.z))>5;
            if(mode=="fleet-continue")
            {
                var p=c.parkedLoader;
                ok &= p!=null&&HasVolvoLoader&&IgnitionOn("loader")&&IgnitionOn(ParkedLoaderKey)&&gearOf["loader"]==4&&gearOf[ParkedLoaderKey]==2&&
                    Mathf.Abs(Fuel(ParkedLoaderKey)-.73f)<.004f&&Climate(ParkedLoaderKey).heat==2&&parkedLoader.tool=="wide_plow"&&moved>=42&&
                    Vector2.Distance(new Vector2(parkedLoader.x,parkedLoader.z),new Vector2(p.x,p.z))<.08f&&CheckSavedShed();
            }
            else ok &= !c.hasLoaderFleet&&CheckLegacyShed(saved);
            Debug.Log($"TEST {mode}: selected Volvo {HasVolvoLoader}, active {active}, parking ({parkedLoader.x:F1},{parkedLoader.z:F1}), progress {moved:F2}, checks {ok}");
            return ok;
        }
        void StoreLoaderFleet(SaveCore c)
        {
            c.hasLoaderFleet=true;
            c.loaderRunning=runningEngines.Contains("loader");
            c.loaderSignal=signals.TryGetValue("loader",out var signal)?signal.mode:0;
            c.loaderHeld=CaptureHeld(loader);
            c.parkedLoader=CaptureParking(parkedLoader,ParkedLoaderKey);
            c.parkedLoaderModel=parkedLoader==null?null:LoaderModel(parkedLoader);
            c.falkenParking=CaptureParking(falkenSlot,FalkenParkingKey);
            c.falkenParkingModel=falkenSlot==null?null:LoaderModel(falkenSlot);
            c.loaderSpin=loader.spin;c.loaderRpm=loader.engineRpm;c.loaderPitch=loader.pitch;c.loaderRollF=loader.rollF;c.loaderRollR=loader.rollR;
            c.loaderBucketFloat=loader.bucketFloat;c.loaderPlowFloat=plowFloat;c.loaderBlowerFloat=loaderBlowerFloat;
        }
        ParkedLoaderSave CaptureParking(Loader l,string key)
        {
            if(l==null)return null;
            var r=l.rig;
            var saved=new ParkedLoaderSave{x=l.x,y=l.y,z=l.z,front=l.tF,rear=l.tR,phi=l.phi,arm=l.a,bucket=l.b,
                pitch=l.pitch,rollF=l.rollF,rollR=l.rollR,spin=l.spin,rpm=l.engineRpm,load=l.load,mix=l.mix,
                tool=l.tool,toolKey=r.toolKey,salt=r.salt,chute=r.chuteAngle,buffer=r.blowerBuffer,angle=r.angle,
                blade=(float[])r.blade.snow.Clone(),direction=r.blade.direction,carry=r.dry.Grid?.CaptureCarry()??r.dry.SavedCarry,
                running=runningEngines.Contains(key),bucketFloat=l.bucketFloat,plowFloat=r.blade.floating,blowerFloat=r.blowerFloat};
            foreach(var p in parts)if(p.loaderOwner==l){if(p.snowMachine==3)saved.buffer+=p.vol;else if(p.snowMachine==2)saved.load+=p.vol;}
            if(PIT)
            {
                saved.held=CaptureHeld(l);
                saved.tools=new List<ToolSave>();
                foreach(var kv in r.tools)if(kv.Value.parked is Vector3 p)saved.tools.Add(new ToolSave{key=kv.Key,x=p.x,z=p.y,yaw=p.z});
            }
            saved.signal=signals.TryGetValue(key,out var parkedSignal)?parkedSignal.mode:0;
            return saved;
        }
        ItemSave CaptureHeld(Loader machine)
        {
            var item=machine.rig.held;if(item==null)return null;
            var pos=item.t.localPosition;var size=item.t.localScale;
            return new ItemSave{kind=item.kind,x=pos.x,y=pos.y,z=pos.z,sx=size.x,sy=size.y,sz=size.z,yaw=item.t.localEulerAngles.y*Mathf.Deg2Rad};
        }
        void RestoreHeld(Loader machine,ItemSave saved)
        {
            if(!PIT||saved==null||string.IsNullOrEmpty(saved.kind)||machine.tool!="forks")return;
            var item=saved.kind=="bag"?addBag(machine.x,machine.z):addBoulder(machine.x,machine.z,saved.sy);
            item.t.SetParent(machine.bucket,false);item.t.localPosition=new Vector3(saved.x,saved.y,saved.z);
            item.t.localScale=new Vector3(saved.sx,saved.sy,saved.sz);item.t.localRotation=U.Ry(saved.yaw);
            item.state="held";machine.rig.held=item;
        }
        void RestoreLoaderFleet(SaveCore c)
        {
            if(!c.hasLoaderFleet)return;
            if(c.loaderRunning)runningEngines.Add("loader");
            void SignalsAndLights(string key,int mode)
            {
                if(signals.TryGetValue(key,out var signal))signal.mode=mode;
                if(!machineLights.TryGetValue(key,out var rig))return;
                rig.work=System.Array.IndexOf(c.workLightsOff??System.Array.Empty<string>(),key)<0;
                rig.beacon=System.Array.IndexOf(c.beaconsOff??System.Array.Empty<string>(),key)<0;
                rig.refresh=true;
            }
            SignalsAndLights("loader",c.loaderSignal);
            if(c.parkedLoader!=null)SignalsAndLights(ParkedLoaderKey,c.parkedLoader.signal);
            if(c.falkenParking!=null)SignalsAndLights(FalkenParkingKey,c.falkenParking.signal);
            RestoreHeld(loader,c.loaderHeld);
            loader.spin=c.loaderSpin;loader.engineRpm=c.loaderRpm;loader.pitch=c.loaderPitch;loader.rollF=c.loaderRollF;loader.rollR=c.loaderRollR;
            loader.bucketFloat=c.loaderBucketFloat;plowFloat=c.loaderPlowFloat;loaderBlowerFloat=c.loaderBlowerFloat;
            RestoreParking(parkedLoader,c.parkedLoader,ParkedLoaderKey);
            RestoreParking(falkenSlot,c.falkenParking,FalkenParkingKey);
            if(SNOW)PosePlowSelection();
            PoseLoader();
        }
        void RestoreParking(Loader l,ParkedLoaderSave s,string key)
        {
            if(l==null||s==null)return;
            if(s.running)runningEngines.Add(key);
            var selected=loader;loader=l;
            try
            {
                l.x=s.x;l.y=s.y;l.z=s.z;l.tF=l.yaw=s.front;l.tR=s.rear;l.phi=s.phi;l.a=s.arm;l.b=s.bucket;
                l.pitch=s.pitch;l.rollF=s.rollF;l.rollR=s.rollR;l.spin=s.spin;l.engineRpm=s.rpm;
                l.load=s.load;if(s.mix?.Length==l.mix.Length)l.mix=s.mix;
                if(SNOW)
                {
                    SetSnowTool(s.tool??"bucket");bucketSalt=s.salt;loaderChuteAngle=s.chute;loaderBlowerBuffer=s.buffer;plowAng=s.angle;
                    if(s.blade?.Length==bladeSnow.Length)System.Array.Copy(s.blade,bladeSnow,bladeSnow.Length);
                    bladeDirection=s.direction;l.rig.dry.SavedCarry=s.carry;
                    plowFloat=s.plowFloat;loaderBlowerFloat=s.blowerFloat;
                }
                if(PIT)
                {
                    if(s.toolKey!=null&&s.toolKey!=toolKey&&tools.ContainsKey(s.toolKey))couple(s.toolKey);
                    if(s.tools!=null)foreach(var t in s.tools)if(tools.ContainsKey(t.key)&&t.key!=toolKey)parkTool(t.key,t.x,t.z,t.yaw);
                }
                l.bucketFloat=s.bucketFloat;PoseLoader();RestoreHeld(l,s.held);
            }
            finally{loader=selected;}
        }
    }

    [System.Serializable] public sealed class ParkedLoaderSave
    {
        public float x,y,z,front,rear,phi,arm,bucket,pitch,rollF,rollR,spin,rpm,load,salt,chute,buffer,angle;
        public bool running,bucketFloat,plowFloat,blowerFloat;
        public float[] mix,blade;
        public int direction,signal;
        public ItemSave held;
        public string tool,toolKey;
        public List<ToolSave> tools;
        public DrySnow.SnowGridSimulation.Carry carry;
    }
}
