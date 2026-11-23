using UnityEngine;
using static Backlot.U;

namespace Backlot
{
    public partial class Game
    {
        const string IceIgnitionKey="resurfacer";
        string OccupiedIgnition=>resurfacing?IceIgnitionKey:active;
        string OccupiedSwitchBank=>resurfacing?IceIgnitionKey:active;
        void MountCabIgnition(string key,Transform root,Vector3 position)
        {
            if(!root)return;
            if(!cabKeys.TryGetValue(key,out var keys))cabKeys[key]=keys=new();
            var station=Node("Tändningslås",root,position.x,position.y,position.z);
            station.localRotation=Quaternion.LookRotation(new Vector3(0,.48f,-1));
            var model=Models.Instance("ignition_lock");
            if(!model){Destroy(station.gameObject);return;}
            model.SetParent(station,false);
            model.localPosition=new Vector3(0,-.020f,0);
            var rotor=FindDeep(model,"ignition_rotor");
            if(!rotor){Destroy(station.gameObject);return;}
            var barrel=Node("ignition_click",station,0,-.020f,.024f);
            var rest=rotor.localRotation;
            bool ShowKeyPosition()
            {
                // Parked loader banks keep the shared logical key while occupied.
                bool on=IgnitionOn(key);
                rotor.localRotation=rest*Quaternion.AngleAxis(on?-48:34,Vector3.forward);
                return on;
            }
            ShowKeyPosition();
            keys.Add((barrel,null,ToggleIgnition,ShowKeyPosition));
        }
        internal Quaternion IgnitionKeyRotation()
        {
            if(!cabKeys.TryGetValue(OccupiedSwitchBank,out var bank))return Quaternion.identity;
            foreach(var entry in bank)if(entry.key.name=="ignition_click")
            {
                var rotor=FindDeep(entry.key.parent,"ignition_rotor");
                if(rotor)return rotor.localRotation;
            }
            return Quaternion.identity;
        }
        internal Vector3 IgnitionScreenPoint()
        {
            if(!cabKeys.TryGetValue(OccupiedSwitchBank,out var bank))return Vector3.zero;
            foreach(var entry in bank)if(entry.key.name=="ignition_click")return cam.WorldToScreenPoint(entry.key.position);
            return Vector3.zero;
        }
        internal void StageIgnitionSeat(string key)
        {
            walking=false;resurfacing=key==IceIgnitionKey;
            if(!resurfacing)
            {
                if(key==VolvoLoaderId||key=="loader")
                {
                    SelectLoaderModel(key);
                    active="loader";
                }
                else active=key;
            }
            camMode="cab";lookYaw=lookPitch=lookKey=0;
            UpdateCamera(0);
        }
        internal bool SeatedEngineOn=>IgnitionOn(OccupiedIgnition);
    }
}
