using System.Collections.Generic;
using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        internal IEnumerable<string> MouseParityConfigurations()
        {
            yield return "loader/bucket";
            if(PIT) yield return "loader/forks";
            if(SNOW){yield return "loader/plow";yield return "loader/wide_plow";yield return "loader/blower";yield return "salt";yield return "blower";}
            else yield return "exc";
            if(RURAL) yield return "lorry";
            if(FOREST){yield return "harv";yield return "fwd";}
            if(VILLAGE){yield return "walk";yield return "ice";}
        }
        internal void StageMouseParity(string mode)
        {
            resurfacing=mode=="ice"; walking=mode=="walk";
            active=RinkService?"loader":mode.Split('/')[0];
            if(SNOW && mode.StartsWith("loader/")) SetSnowTool(mode.Split('/')[1]);
            if(PIT && mode=="loader/forks") toolAction();
        }
        internal void StageWinterCab(string cab)
        {
            active=cab;camMode="cab";lookPitch=0;lookYaw=0;
            if(!IgnitionOn(active)) ToggleIgnition();
            UpdateCamera(0);
        }
        void AimAtMountedSwitches()
        {
            lookYaw=lookPitch=0;UpdateCamera(0);
            var key=cabKeys[active][8].key;
            var delta=key.position-cam.transform.position;
            lookYaw=wrap(Mathf.Atan2(delta.x,delta.z)-Me().yaw);
            lookPitch=Mathf.Atan2(delta.y,new Vector2(delta.x,delta.z).magnitude)+(active=="loader"?.22f:.30f);
            UpdateCamera(0);
        }
        internal bool CheckMountedSwitches()
        {
            AimAtMountedSwitches();
            var keys=cabKeys[active];
            bool ok=keys.Count>=10;
            var c=Climate(active);c.heat=c.fan=0;c.wiper=false;
            for(int i=4;i<10;i++)
            {
                var key=keys[i].key;
                var p=cam.WorldToScreenPoint(key.position);
                bool click=p.z>0 && p.x>0 && p.x<Screen.width && p.y>0 && p.y<Screen.height && ClickCabPoint(p);
                bool state=i switch {4=>signals[active].mode==-1,5=>signals[active].mode==2,6=>signals[active].mode==1,7=>c.wiper,8=>c.heat==1,_=>c.fan==1};
                ok &= click && state;
                Debug.Log($"TEST mounted {active} switch {i-4}: picked {click} actuated {state} at {p}");
            }
            return ok;
        }
        internal void StageFrost()
        {
            lookYaw=lookPitch=0;UpdateCamera(0);
            var c=Climate(active);c.temperature=-10;c.frost=.91f;c.snow=0;c.outsideSweep=0;c.heat=c.fan=0;
            UpdateClimate(0);
        }
        internal bool CheckDefrost()
        {
            string machine=active;var c=Climate(machine);
            var glass=machine=="loader"?loaderGlass:snowGlass;
            var root=machine=="loader"?loader.g:machine=="salt"?saltTruck.g:blower.g;
            int panes=0;foreach(var e in glass) if(e.renderer.transform.IsChildOf(root)) panes++;
            for(int i=0;i<3;i++){ClimateAction(1);ClimateAction(2);}
            float before=c.frost;
            for(int i=0;i<250;i++) UpdateClimate(.5f);
            Debug.Log($"TEST defrost {machine}: {panes} panes, {before:F2} to {c.frost:F2}, heat {c.heat}, fan {c.fan}");
            return panes>0 && c.frost<.01f && c.heat==3 && c.fan==3;
        }
        internal void StageSaltSignals()
        {
            active="salt";if(!IgnitionOn(active)) ToggleIgnition();
            saltTruck.x=105;saltTruck.z=127;saltTruck.yaw=Mathf.PI/2;saltTruck.v=0;
            for(int i=0;i<70;i++) updateSaltTruck(default,.02f,true);
            ApplyTime(0);
            camMode="chase";
            signals[active].mode=2;
        }
        internal void FrameSaltSignals(bool rear)
        {
            time=0;TickSignals();
            var g=saltTruck.g;
            var center=g.TransformPoint(new Vector3(0,1.22f,rear?-3.5f:4.52f));
            var pos=g.TransformPoint(new Vector3(rear?2.2f:2.45f,2.25f,rear?-7.7f:8.7f));
            cam.transform.SetPositionAndRotation(pos,Quaternion.LookRotation(center-pos));
        }
    }
}
