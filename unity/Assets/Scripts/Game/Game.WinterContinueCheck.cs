using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        internal bool CheckWinterContinue(string stage)
        {
            if(!VILLAGE || string.IsNullOrEmpty(Boot.Arg("-save-dir")))return false;
            if(stage=="winter-continue-write")
            {
                Hud.I.Default();active="loader";
                shift.n=2;shift.clock=255;shift.started=true;shift.snowRate=.008f;
                CycleClockSpeed();ResetCoworkerRound();
                for(int i=0;i<160;i++)UpdateCoworker(.05f);
                Climate("loader").temperature=4.25f;Climate("loader").heat=2;Climate("loader").fan=1;
                Climate("salt").temperature=-7.5f;
                walking=false;resurfacing=true;iceWater=true;
                RinkResurfacer.position=new Vector3(85,.23f,76);RinkResurfacer.rotation=Quaternion.Euler(0,270,0);
                ice[150]=1;goals[0].position+=Vector3.right*.85f;
                drivewayJob=1;fuel["loader"]=.74f;
                Save.Write(this);
                var copy=Save.Read(SCN);
                return copy!=null && copy.core.coworkerDistance>12 && copy.core.coworkerServiced.Length>0 && copy.core.rinkOccupancy==2;
            }
            if(stage=="winter-continue-read")
            {
                var data=Save.Read(SCN)?.core;
                bool ok=data!=null && shift.started && !shift.over && shift.n==2 && shift.clock>=255 && shift.clock<259 &&
                    Mathf.Abs(shift.snowRate-.008f)<.0001f && ActiveSnowfall && ClockSpeed==2 && resurfacing && iceWater && resurfacerDriver.gameObject.activeSelf &&
                    Vector3.Distance(RinkResurfacer.position,new Vector3(85,.23f,76))<.04f && ice[150]>.99f && goals[0].position.x>69 &&
                    coworkerDistance>=data.coworkerDistance && coworkerDistance<data.coworkerDistance+10 && coworkerWork>=data.coworkerWork-.001f && servicedCoworkerCells.Count>=data.coworkerServiced.Length &&
                    Climate("loader").heat==2 && Climate("loader").fan==1 && Climate("salt").temperature<-7 && drivewayJob==1 && Mathf.Abs(Fuel("loader")-.74f)<.001f;
                float x=RinkResurfacer.position.x;
                for(int i=0;i<50;i++)TickRinkService(new Inp{fwd=1},.02f);
                ok &= RinkResurfacer.position.x<x-1;
                Debug.Log($"TEST Continue: pass {shift.n}, clock {shift.clock:F2}, rate {ClockSpeed}, AI {coworkerDistance:F2} m, rink {RinkResurfacer.position}, climate {Climate("loader").heat}/{Climate("loader").fan}, checks {ok}");
                if(ok)
                {
                    // Seed a nonzero completed area so a second payout would be detectable.
                    foreach(int k in roadCells)h[k]=gnd[k];
                    TestClearedReset();float before=Profile.Wallet;
                    endShift();ok=Profile.Wallet>before;
                    System.IO.File.WriteAllText(System.IO.Path.Combine(Boot.Arg("-save-dir"),"wallet-after-shift"),Profile.Wallet.ToString("R",System.Globalization.CultureInfo.InvariantCulture));
                }
                return ok;
            }
            updateShift(0);
            float wallet=float.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(Boot.Arg("-save-dir"),"wallet-after-shift")),System.Globalization.CultureInfo.InvariantCulture);
            bool summary=shift.over && shift.earned>0 && Hud.I.HasPanel("summary") && Profile.Wallet==wallet;
            if(summary)Hud.I.Default();
            Debug.Log($"TEST Continue result: restored summary {summary}, next pass {shift.n}, balance {Profile.Wallet:F0}");
            return summary && !shift.started && !shift.over && shift.n==3 && Profile.Wallet==wallet;
        }
    }
}
