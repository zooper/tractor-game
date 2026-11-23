using System.Collections.Generic;
using UnityEngine;

namespace Backlot
{
    public partial class Game
    {
        readonly HashSet<string> runningEngines = new();
        // Legacy automated driving scenarios assume a running engine. The ignition scenario uses the real defaults.
        readonly bool testEngines = Boot.Arg("-autotest") is string test && test != "ignition" && test != "mouse-parity" && !test.StartsWith("fleet-") && test!="all-cab-ignition" && !test.StartsWith("falken-");
        internal bool IgnitionOn(string vehicle) => testEngines || runningEngines.Contains(vehicle);
        internal void ToggleIgnition()
        {
            string key=OccupiedIgnition;
            if(!runningEngines.Contains(key) && key!=IceIgnitionKey && fuelDepleted) {Toast("Tanken är tom");return;}
            if(runningEngines.Add(key)) { Toast("Motorn startad",1.2f); return; }
            runningEngines.Remove(key);
            if(key==IceIgnitionKey){resurfacerSpeed=0;Toast("Motorn avstängd",1.2f);return;}
            if(machineLights.TryGetValue(active,out var rig)) { rig.beacon=rig.work=false; rig.refresh=true; }
            if(active=="loader") { loader.v=0; loader.engineRpm=0; }
            if(active=="exc") exc.v=0;
            if(active=="salt") { saltTruck.v=0; saltTruck.on=false; }
            if(active=="blower") { blower.v=0; blower.on=false; }
            if(active=="lorry") { lorry.v=0; lorry.spread=false; }
            if(FMc!=null) FMc.v=0;
            UpdateMachineLights();
            Toast("Motorn avstängd",1.2f);
        }
    }
}
