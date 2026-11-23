using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        internal double TestWorldSeconds=>WorldClock*60;
        internal void StageLiteralClock()
        {
            if(SNOW){shift.started=true;shift.over=false;shift.snowRate=0;}
            if(PIT){pit.choose=false;pit.spawnT=10000;}
        }
        internal bool CheckClockJumps()
        {
            double work=WorkClock;float distance=coworkerDistance,volume=moved,wallet=Profile.Wallet;
            var snow=SNOW?(float[])h.Clone():null;
            int coverage=servicedCoworkerCells.Count;
            clockOffset=239.5-WorkClock;
            bool ok=true;
            foreach(int expected in new[]{240,720,1080,1320,1680,2160})
            {
                CycleLightView();
                ok &= System.Math.Abs(WorldClock-expected)<1e-7&&WorkClock==work;
                if(SNOW&&streetLights.Count>0)
                    ok &= expected%1440==720?streetLights.TrueForAll(l=>!l.enabled):TownDarkness()>.9f;
                Debug.Log($"TEST preset: {WorldClock:F3} min / {ClockLabel()}, sunlight {sun.intensity:F3}, darkness {TownDarkness():F2}");
            }
            // Run the mission branch without advancing elapsed time: the presentation jump
            // must not even trigger an overdue summary on the next simulation update.
            if(SNOW)updateShift(0);if(PIT)updateDay(0);
            if(snow!=null)for(int k=0;k<h.Length;k++)ok &= h[k]==snow[k];
            ok &= coworkerDistance==distance&&servicedCoworkerCells.Count==coverage&&moved==volume&&Profile.Wallet==wallet&&(!SNOW||!shift.over)&&(!PIT||!pit.summaryShown);
            Save.Write(this);
            return ok&&Save.Read(SCN)?.core.hasWorldClock==true;
        }
        internal bool CheckSavedWorldClock()
        {
            var saved=Save.Read(SCN)?.core;if(saved==null)return false;
            double expected=(saved.hasWorldClock?saved.preciseWorkMinutes+saved.worldClockOffset:SNOW?saved.snowShiftClock:saved.pit.clock)*60;
            double measured=TestWorldSeconds;
            Debug.Log($"TEST clock Continue: expected {expected:F3}s, measured {measured:F3}s, rate {ClockSpeed}, new format {saved.hasWorldClock}");
            return measured>=expected-.10&&measured<expected+20&&ClockSpeed==(saved.savedClockRate==0?1:saved.savedClockRate);
        }
        internal bool CheckClockDaylight(System.Action<string> capture)
        {
            bool ok=ClockSpeed==1 && Mathf.Approximately(Time.timeScale,1);
            if(SNOW){shift.started=true;shift.snowRate=0;shift.clock=240;}
            else {pit.choose=false;pit.clock=420;pit.spawnT=10000;}
            RestoreClockView(timeIdx);
            void Frame(string label)
            {
                Vector3 p=SNOW?new Vector3(107,19,108):new Vector3(-15,15,22);
                Vector3 target=SNOW?new Vector3(77,1,75):new Vector3(8,0,-6);
                cam.transform.SetPositionAndRotation(p,Quaternion.LookRotation(target-p));
                capture?.Invoke(label);
            }
            Frame("00_initial");
            float lastLight=sun.intensity;
            float originalSpeed=0;
            foreach(int rate in new[]{1,2,5,10})
            {
                if(rate!=1){PressMouseControl(UnityEngine.InputSystem.Key.F9);DispatchMouseParity();}
                ok &= rate==ClockSpeed && Mathf.Approximately(Time.timeScale,1);
                var from=SimulationClock;var rot=sunT.rotation;var ambient=RenderSettings.ambientSkyColor;
                int seconds=rate==1?1440:rate==2?720:rate==5?300:240;
                for(int i=0;i<seconds*10;i++)
                {
                    if(SNOW) updateShift(.1f);else updateDay(.1f);
                    UpdateClockLighting();
                }
                float advance=SimulationClock-from;
                ok &= Mathf.Abs(advance-seconds*rate/60f)<.06f && Quaternion.Angle(rot,sunT.rotation)>2f;
                float delta=(RenderSettings.ambientSkyColor-ambient).maxColorComponent;
                ok &= sun.intensity>lastLight && delta>.003f;
                lastLight=sun.intensity;
                // Same throttle input, physical dt and machine state at all rates.
                active="loader";
                loader.x=SNOW?117:-15;loader.z=SNOW?139.25f:29;
                loader.y=supportAt(loader.x,loader.z);loader.v=loader.phi=loader.load=0;
                loader.tF=loader.tR=loader.yaw=SNOW?-Mathf.PI/2:0;
                for(int i=0;i<25;i++) updateLoader(new Inp{fwd=1},.02f);
                if(rate==1)originalSpeed=loader.v;
                ok &= originalSpeed>.25f && Mathf.Abs(originalSpeed-loader.v)<.01f;
                Debug.Log($"TEST clock: {rate}x, advanced {advance:F2} min to {SimulationClock:F2}, sun {sun.intensity:F3}, azimuth {sunT.eulerAngles.y:F1}, ambient gain {delta:F4}, loader {loader.v:F3} m/s");
                Frame($"{rate:D2}x_clock");
            }
            if(SNOW)
            {
                var before=sun.intensity;
                for(int i=0;i<7200;i++){updateShift(.1f);UpdateClockLighting();}
                ok &= sun.intensity>before && shift.clock>410;
                Frame("11_dawn");
            }
            return ok;
        }
    }
}
