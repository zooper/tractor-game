using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        internal void StageBankRemoval()
        {
            loader.x=-150; loader.z=10.1f; loader.tF=loader.tR=loader.yaw=Mathf.PI/2+.05f;
            loader.phi=loader.v=loader.pitch=loader.rollF=loader.rollR=0;
            loader.y=snowTyreSupport(loader.x,loader.z); loader.a=-.63f;
            plowAng=-.48f; SetSnowTool("plow"); PoseLoader(); gearOf["loader"]=2;
        }
        internal float BankDepth()
        {
            float sum=0; int n=0;
            for(int i=0;i<=N;i++) if(wx(i)>-145 && wx(i)<-140)
                for(int j=0;j<=N;j++) if(Mathf.Abs(wz(j)-(10.2f-(wx(i)+150)*.05f))<.85f) {sum+=h[idx(i,j)]-gnd[idx(i,j)];n++;}
            return sum/Mathf.Max(1,n);
        }
        internal void StageBackDrag(string tool,bool lowered)
        {
            for(int i=0;i<=N;i++) if(Mathf.Abs(wx(i)-119)<15)
                for(int j=0;j<=N;j++) if(Mathf.Abs(wz(j)-139.25f)<6 && kind[idx(i,j)]<7)
                {
                    int k=idx(i,j); h[k]=gnd[k]+(wx(i)>113 && wx(i)<117 && Mathf.Abs(wz(j)-139.25f)<1.05f?.29f:0);
                    dirtyCell(k);
                }
            loader.x=119; loader.z=139.25f; loader.tF=loader.tR=loader.yaw=-Mathf.PI/2;
            loader.phi=loader.v=loader.pitch=loader.rollF=loader.rollR=loader.load=0;
            loader.y=snowTyreSupport(loader.x,loader.z); loader.a=lowered?-.65f:.65f; loader.b=0; plowAng=0;
            SetSnowTool(tool); PoseLoader(); gearOf["loader"]=1;
        }
        internal (float strip,float mass) BackDragSample()
        {
            float strip=0,mass=0;int n=0;
            for(int i=0;i<=N;i++) if(Mathf.Abs(wx(i)-119)<14)
                for(int j=0;j<=N;j++) if(Mathf.Abs(wz(j)-139.25f)<5 && kind[idx(i,j)]<7)
                {
                    float depth=h[idx(i,j)]-gnd[idx(i,j)];mass+=depth*A;
                    if(wx(i)>113 && wx(i)<116 && Mathf.Abs(wz(j)-139.25f)<.85f) {strip+=depth;n++;}
                }
            return(strip/Mathf.Max(1,n),mass);
        }
        internal bool CheckTownLightsAndControls()
        {
            bool RenderLit(Material mat)=>mat.GetColor("_Emission").maxColorComponent>.1f;
            active="loader";
            time=0; SetSignal(-1); TickSignals();
            bool left=RenderLit(signals[active].left) && !RenderLit(signals[active].right);
            SetSignal(1); TickSignals();
            bool right=RenderLit(signals[active].right) && !RenderLit(signals[active].left);
            SetSignal(2); TickSignals();
            bool both=RenderLit(signals[active].left) && RenderLit(signals[active].right);
            time=.4f;TickSignals(); both &= !RenderLit(signals[active].left) && !RenderLit(signals[active].right);
            SetSignal(2); time=.8f; TickSignals();
            bool off=!RenderLit(signals[active].left) && !RenderLit(signals[active].right);
            bool hardware=loader.joystick;
            lastInp=new Inp{up=1,curl=1};
            if(SNOW){SetSnowTool("plow");PoseLoader();hardware &= loader.plowLever && Quaternion.Angle(loader.plowLever.localRotation,Quaternion.identity)>10;}
            if(SNOW) SetSnowTool("bucket");
            PoseLoader();hardware &= Quaternion.Angle(loader.joystick.localRotation,Quaternion.identity)>10;
            lastInp=default;PoseLoader();hardware &= Quaternion.Angle(loader.joystick.localRotation,Quaternion.identity)<.01f;
            bool lamps=true;
            if(SNOW)
            {
                ApplyTime(2);lightRefresh=0;TickTownLighting();
                int activeWindows=litWindows.FindAll(r=>r.enabled).Count;
                var nearest=streetHeads[0]; loader.x=nearest.x+3;loader.z=nearest.z;
                lightRefresh=0;TickTownLighting(); int activeStreet=streetLights.FindAll(l=>l.enabled).Count;
                ApplyTime(0);lightRefresh=0;TickTownLighting();
                lamps=activeWindows>0 && activeWindows<litWindows.Count && activeStreet>0 && !litWindows.Exists(r=>r.enabled) && !streetLights.Exists(l=>l.enabled);
                Debug.Log($"TEST town lighting: {activeWindows}/{litWindows.Count} night windows; {activeStreet} nearby pools; all off in daylight {lamps}");
            }
            Debug.Log($"TEST controls: left {left}, right {right}, hazards and phase {both}, off {off}, hydraulic return {hardware}");
            return left && right && both && off && hardware && lamps;
        }
        internal bool CheckEconomy()
        {
            if(!fuelPump || string.IsNullOrEmpty(Boot.Arg("-save-dir",""))) return false;
            var original=Profile.Load();
            try
            {
                Profile.Write(new ProfileData { wallet=100 });
                const string key="loader";
                fuel[key]=.5f;
                float price=FuelPrice(key);
                bool denied=!BuyFuel(key) && Fuel(key)==.5f && Profile.Wallet==100;
                Profile.Write(new ProfileData { wallet=2000 });
                bool filled=BuyFuel(key) && Fuel(key)==1 && Profile.Wallet==2000-price && !BuyFuel(key);
                var snapshot=MakeCore();fuel[key]=0;RestoreFuel(snapshot);
                bool restored=Fuel(key)==1;
                bool bought=!VILLAGE || (BuyWideSaltRotor() && !BuyWideSaltRotor() && Profile.Owns(WideSaltRotor) && Profile.Wallet==2000-price-WideSaltPrice);
                Debug.Log($"TEST economy: pump {fuelPump.position}, fuel price {price:F0} kr, insufficient funds denied {denied}, filled {filled}, restored {restored}, shop {bought}");
                return denied && filled && restored && bought;
            }
            finally { Profile.Write(original); }
        }
        internal bool CheckLocalServices()
        {
            bool ok=true;
            // Stage the cleared rink, rather than waiting for a scripted clearing route.
            foreach(var k in rinkSamples) h[k]=gnd[k];
            float quality=IceQuality;
            UpdateIce(1);
            ok &= RinkSnow==0 && IceQuality<quality && skaters[0].gameObject.activeSelf;
            loader.x=79;loader.z=84;loader.v=0;PoseLoader();
            var goal=goals[1];var old=goal.position;
            RinkEnterExit(); ok &= walking;
            pedestrian=old+new Vector3(-1.02f,0,0);walkYaw=Mathf.PI/2;
            for(int i=0;i<20;i++) TickRinkService(new Inp{fwd=1},.02f);
            ok &= goal.position.x>old.x+.20f;
            pedestrian=RinkResurfacer.position; RinkEnterExit(); ok &= resurfacing;
            var park=RinkResurfacer.position; var angle=RinkResurfacer.rotation;
            for(int i=0;i<150;i++) TickRinkService(new Inp{fwd=1},.02f);
            float outOfShed=Vector3.Dot(RinkResurfacer.position-park,angle*Vector3.forward);
            ok &=outOfShed>3;
            for(int i=0;i<230;i++) TickRinkService(new Inp{back=1},.02f);
            float returned=(RinkResurfacer.position-park).magnitude;
            ok &= returned<2.4f;
            RinkResurfacer.SetPositionAndRotation(new Vector3(73,sampleAt(gnd,73,79)+.035f,79),Quaternion.Euler(0,90,0));
            iceWater=true;
            int fresh=0; for(int i=0;i<100;i++) TickRinkService(new Inp{fwd=1},.02f);
            foreach(float q in ice) if(q>.995f) fresh++;
            ok &= fresh>0 && fresh<ice.Length/3;
            Debug.Log($"TEST rink: clear {RinkSnow:P0} · goals shifted {goal.position.x-old.x:F2} m · shed out {outOfShed:F2} m, returned within {returned:F2} m · {fresh} fresh cells");
            resurfacing=false; walking=false;
            saltTruck.load=4.9f;
            float supply=2.2f; float sent=RefillSalt(ref supply);
            bool refill=Mathf.Abs(sent-1.1f)<.001f && Mathf.Abs(supply-1.1f)<.001f && saltTruck.load==6 && RefillSalt(ref supply)==0;
            supply=0; saltTruck.load=2; refill &= RefillSalt(ref supply)==0;
            var snapshot=MakeCore(); saltTruck.load=0;RestoreSaltService(snapshot);
            ok &= refill && saltTruck.load==2;
            Debug.Log($"TEST salt: partial transfer {sent:F2}, full and empty cases {refill}, restored {saltTruck.load:F2}");
            var s=saltTruck;
            s.x=116;s.z=129.75f;s.yaw=-Mathf.PI/2;s.v=1.25f;s.on=true;
            bladeMounted=true; PlaceServiceBlade();
            float oldLoad=s.load, oldMove=moved;
            for(int i=0;i<45;i++){updateSaltTruck(new Inp{fwd=1},.02f,true);WorkSaltBlade(.02f);}
            bool concurrent=s.load<oldLoad && moved>oldMove;
            bladeMounted=false;PlaceServiceBlade();oldLoad=s.load;oldMove=moved;
            for(int i=0;i<45;i++){updateSaltTruck(new Inp{fwd=1},.02f,true);WorkSaltBlade(.02f);}
            bool detached=s.load<oldLoad && moved==oldMove;
            Debug.Log($"TEST salt truck: mounted plow and spread {concurrent}, detached spread only {detached}");
            ok &= concurrent && detached;
            // Exercise the real service action at the scoop and hopper targets.
            active="loader";SetSnowTool("bucket");loader.load=bucketSalt=loader.v=0;PoseLoader();
            var tip=loader.bucket.TransformPoint(new Vector3(0,-.55f,1));
            loader.x+=saltBayPoint.x-tip.x;loader.z+=saltBayPoint.y-tip.z;PoseLoader();
            float stockBefore=saltStock;SaltServiceAction();
            float picked=bucketSalt;bool cargo=picked>0 && Mathf.Abs(stockBefore-saltStock-picked)<.001f;
            CycleSnowTool();cargo &= loader.tool=="bucket";
            var hopper=s.g.TransformPoint(new Vector3(0,2.55f,-1.25f));
            tip=loader.bucket.TransformPoint(new Vector3(0,-.55f,1));
            loader.x+=hopper.x-tip.x;loader.z+=hopper.z-tip.z;loader.y+=hopper.y-tip.y;PoseLoader();
            s.load=SALT_CAP-.5f;SaltServiceAction();
            cargo &= Mathf.Abs(s.load-SALT_CAP)<.001f && Mathf.Abs(bucketSalt-picked+.5f)<.001f;
            Debug.Log($"TEST salt service action: picked {picked:F2}, delivered 0.50, remaining {bucketSalt:F2}, holds tool {cargo}");
            ok &= cargo;
            var cab=Climate("loader");var other=Climate("salt");other.temperature=-12; other.frost=.65f;
            shift.n=2; shift.clock=241; shift.snowRate=.012f;
            UpdateClimate(4); float snow=cab.snow;ClimateAction(0);UpdateClimate(3);
            bool climateOk=loaderWiper && cab.snow<snow && cab.wiper && other.frost>.65f;
            ClimateAction(1); ClimateAction(2); climateOk &= cab.heat==1 && cab.fan==1 && MakeCore().climate.Length>=2;
            Debug.Log($"TEST climate: snow {snow:F2} to {cab.snow:F2}, heat {cab.heat}, fan {cab.fan}, separate salt frost {other.frost:F2}, ok {climateOk}");
            ok &= climateOk;
            OpenTablet(); bool ui=Hud.I.HasPanel(TabletPanel); TabletWeather();ui &= Hud.I.HasPanel(TabletPanel);Hud.I.Default();ui &= Hud.I.HasPanel(TabletPanel);Hud.I.ClosePanel(TabletPanel);
            ok &= ui && drivewayCells.Count>1;
            if(drivewayCells.Count>1)
            {
                var profile=Profile.Load();
                try
                {
                    drivewayJob=1;
                    foreach(var k in drivewayCells) h[k]=gnd[k];
                    int pending=drivewayCells[^1]; h[pending]=gnd[pending]+.27f;
                    UpdateDrivewayJob(1); bool withheld=drivewayJob==1 && Mathf.Abs(Profile.Wallet-profile.wallet)<.01f;
                    h[pending]=gnd[pending]; UpdateDrivewayJob(1);
                    float paid=Profile.Wallet-profile.wallet;
                    var save=MakeCore(); drivewayJob=save.drivewayJob;UpdateDrivewayJob(1);
                    ok &= withheld && drivewayJob==2 && Mathf.Abs(paid-550)<.01f && Mathf.Abs(Profile.Wallet-profile.wallet-paid)<.01f;
                    Debug.Log($"TEST driveway: {drivewayCells.Count} cells, withheld for partial {withheld}, paid once {paid:F0} kr");
                }
                finally { Profile.Write(profile); }
            }
            ToggleCabRadio();
            var source=cabRadio;
            var original=source.clip;
            var samples=new float[512]; var next=new float[512];
            original.GetData(samples,48000);
            TuneCabRadio();
            var alternate=source.clip; alternate.GetData(next,48000);
            bool distinct=false;
            for(int i=0;i<samples.Length;i++) if(Mathf.Abs(samples[i]-next[i])>.01f) {distinct=true;break;}
            TuneCabRadio();
            bool radio=radioStation==2 && source==cabRadio && source.clip!=alternate && source.clip!=original && distinct;
            ToggleCabRadio();
            Debug.Log($"TEST radio: three clips, distinct PCM and one player: {radio}");
            ok &= radio;
            return ok;
        }
    }
}
